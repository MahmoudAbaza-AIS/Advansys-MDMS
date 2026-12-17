using System.Globalization;
using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Domain.Time;
using Advansys.Mdms.Domain.Vee;
using Advansys.Mdms.Landing;

namespace Advansys.Mdms.Application.Features.Ingestion;

/// <summary>Outcome of processing one landing message.</summary>
public sealed record BatchOutcome(long BatchId, string Outcome, string LandingStatus, int Channels, int Exceptions);

/// <summary>The active rule set (cached by the caller).</summary>
public sealed record ActiveRules(int Version, IReadOnlyList<VeeRule> Rules);

/// <summary>
/// Turns one claimed landing message (hes.read_batch + rows) into IMD, measurement days, interval/register values,
/// change history, exceptions and the interface log. Runs inside the caller's transaction (one per message).
/// Decisions: NEW/LATE (first time), DUPLICATE (same message ID and content; nothing stored), CORRECTION (same ID,
/// new content: new version), REPROCESS (the same landing row sent back by a user). Manual edits are kept when a
/// message is resent (KEPT_EDIT).
/// </summary>
public sealed class IngestionProcessor(LocalCalendar calendar, string worker)
{
    /// <summary>Loads the active rule set.</summary>
    public static async Task<ActiveRules> LoadActiveRulesAsync(DbSession s, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        var version = await s.ScalarAsync<int?>("SELECT version_no FROM mdm.vee_rule_set WHERE status = 'ACTIVE'", null, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException("No ACTIVE VEE rule set.");
        return new ActiveRules(version, await LoadRulesAsync(s, version, ct).ConfigureAwait(false));
    }

    /// <summary>Loads the rules of a rule-set version.</summary>
    public static async Task<IReadOnlyList<VeeRule>> LoadRulesAsync(DbSession s, int version, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        var rows = await s.QueryAsync<RuleRow>(
            "SELECT r.rule_code, r.sequence_no, r.service_type, r.channel_kind, r.severity, r.is_enabled, r.stops_chain, r.params FROM mdm.vee_rule r JOIN mdm.vee_rule_set s ON s.id = r.rule_set_id WHERE s.version_no = @v ORDER BY r.sequence_no",
            new { v = version }, ct).ConfigureAwait(false);
        return rows.Select(r => VeeRule.FromJson(r.RuleCode, r.SequenceNo, r.ServiceType, r.ChannelKind, r.Severity, r.IsEnabled, r.StopsChain, r.Params)).ToList();
    }

    /// <summary>Processes one landing message.</summary>
    public async Task<BatchOutcome> ProcessAsync(DbSession s, long batchId, DateOnly readDate, ActiveRules rules, DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(rules);
        var b = await s.QuerySingleOrDefaultAsync<BatchRow>(
            "SELECT id, batch_ref, source_system, meter_no, read_date, is_late, is_resend, corr_id FROM hes.read_batch WHERE id = @id AND read_date = @d",
            new { id = batchId, d = readDate }, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Landing message {batchId} not found.");
        var intervals = await s.QueryAsync<IntervalRow>(
            "SELECT channel_code, uom_code, seq_no, interval_start_utc, interval_minutes, value FROM hes.interval_read WHERE batch_id = @id AND read_date = @d ORDER BY channel_code, seq_no",
            new { id = batchId, d = readDate }, ct).ConfigureAwait(false);
        var registers = await s.QueryAsync<RegisterRow>(
            "SELECT channel_code, uom_code, read_at_utc, value FROM hes.register_read WHERE batch_id = @id AND read_date = @d ORDER BY channel_code",
            new { id = batchId, d = readDate }, ct).ConfigureAwait(false);
        var hash = LandingContract.PayloadHash(
            intervals.Select(i => new LandingInterval(i.ChannelCode, i.UomCode, i.SeqNo, i.Value)),
            registers.Select(r => new LandingRegister(r.ChannelCode, r.UomCode, r.Value)));
        var channelCodes = intervals.Select(i => i.ChannelCode).Concat(registers.Select(r => r.ChannelCode)).Distinct(StringComparer.Ordinal).ToList();
        var iface = channelCodes.Any(c => c.StartsWith("W_", StringComparison.Ordinal)) ? "IF-02" : "IF-01";

        // 1. Message-level decision
        var seen = await s.QuerySingleOrDefaultAsync<InboundRow>("SELECT batch_ref, hes_batch_id, read_date, payload_hash, outcome FROM mdm.inbound_message WHERE batch_ref = @r", new { r = b.BatchRef }, ct).ConfigureAwait(false);
        string outcome;
        if (seen is null)
        {
            outcome = b.IsLate ? "LATE" : "NEW";
            await s.ExecuteAsync(
                "INSERT INTO mdm.inbound_message (batch_ref, first_seen_utc, hes_batch_id, read_date, payload_hash, outcome) VALUES (@r, @now, @id, @d, @h, @o)",
                new { r = b.BatchRef, now, id = b.Id, d = b.ReadDate, h = hash, o = outcome }, ct).ConfigureAwait(false);
        }
        else if (seen.HesBatchId == b.Id && seen.ReadDate == b.ReadDate)
        {
            outcome = "REPROCESS";
        }
        else if (string.Equals(seen.PayloadHash, hash, StringComparison.Ordinal))
        {
            await this.LogAsync(s, iface, b, "DUPLICATE", "read_batch", null, "Same message ID and content as landing row " + seen.HesBatchId.ToString(CultureInfo.InvariantCulture), now, ct).ConfigureAwait(false);
            foreach (var code in channelCodes)
            {
                await InsertImdAsync(s, b, code, null, null, UomOf(code, intervals, registers), KindOf(code, registers), "DUPLICATE", "Duplicate message", hash, now, null, null, (short)0, ct).ConfigureAwait(false);
            }

            await MarkAsync(s, b, "DUPLICATE", null, now, ct).ConfigureAwait(false);
            return new BatchOutcome(b.Id, "DUPLICATE", "DUPLICATE", 0, 0);
        }
        else
        {
            outcome = "CORRECTION";
            await s.ExecuteAsync(
                "UPDATE mdm.inbound_message SET hes_batch_id = @id, read_date = @d, payload_hash = @h, outcome = @o WHERE batch_ref = @r",
                new { r = b.BatchRef, id = b.Id, d = b.ReadDate, h = hash, o = outcome }, ct).ConfigureAwait(false);
        }

        // 2. Master data for the meter and day
        var (dayStart, dayEnd) = calendar.DayBoundsUtc(b.ReadDate);
        var device = await s.QuerySingleOrDefaultAsync<DeviceRow>("SELECT id, service_type FROM mdm.device WHERE meter_no = @m", new { m = b.MeterNo }, ct).ConfigureAwait(false);
        var mcs = device is null ? [] : await s.QueryAsync<McRow>(
            "SELECT id, channel_code, uom_code, channel_kind, interval_minutes, dial_max FROM mdm.measuring_component WHERE device_id = @d AND is_active = @t",
            new { d = device.Id, t = true }, ct).ConfigureAwait(false);
        var install = device is null ? null : await s.QuerySingleOrDefaultAsync<InstallRow>(
            "SELECT id, service_point_id FROM mdm.install_event WHERE device_id = @d AND effective_from_utc < @e AND (effective_to_utc IS NULL OR effective_to_utc > @st)",
            new { d = device.Id, e = dayEnd, st = dayStart }, ct).ConfigureAwait(false);
        var serviceType = device?.ServiceType ?? (iface == "IF-02" ? "W" : "E");

        var exceptions = 0;
        var anyHeld = false;
        var anyRejected = false;
        var intervalTotals = new Dictionary<string, decimal?>(StringComparer.Ordinal);
        var ctx = new DayContext(b, device, install, now, rules.Version, hash);
        var duplicateContent = 0;

        // 3. Interval channels first (register SUM needs their totals)
        foreach (var group in intervals.GroupBy(i => i.ChannelCode, StringComparer.Ordinal))
        {
            var mc = mcs.FirstOrDefault(m => m.ChannelCode == group.Key);
            var channelHash = LandingContract.PayloadHash(group.Select(i => new LandingInterval(i.ChannelCode, i.UomCode, i.SeqNo, i.Value)), []);
            if (await DuplicateContentAsync(s, ctx with { Hash = channelHash }, outcome, group.Key, mc, group.First().UomCode, "I", ct).ConfigureAwait(false))
            {
                duplicateContent++;
                continue;
            }

            var minutes = mc?.IntervalMinutes ?? group.First().IntervalMinutes;
            var expected = calendar.IntervalCount(b.ReadDate, minutes);
            var history = mc is null ? ChannelHistory.None : await HistoryAsync(s, mc.Id, b.ReadDate, calendar, minutes, expected, ct).ConfigureAwait(false);
            var input = new IntervalDayInput(
                serviceType, device is not null, mc is not null, install is not null, mc?.UomCode ?? string.Empty, group.First().UomCode, expected,
                group.Select(i => new ReceivedInterval(i.SeqNo, i.Value)).ToList(), history);
            var result = VeeEngine.ValidateInterval(rules.Rules, input);
            intervalTotals[group.Key] = result.Outcome == DayOutcome.Rejected ? null : result.Total;
            exceptions += await this.StoreIntervalDayAsync(s, ctx with { Hash = channelHash }, group.Key, group.First().UomCode, mc, minutes, dayStart, result, ct).ConfigureAwait(false);
            anyHeld |= result.Outcome == DayOutcome.Pending;
            anyRejected |= result.Outcome == DayOutcome.Rejected;
        }

        // 4. Register channels
        foreach (var r in registers)
        {
            var mc = mcs.FirstOrDefault(m => m.ChannelCode == r.ChannelCode);
            var registerHash = LandingContract.PayloadHash([], [new LandingRegister(r.ChannelCode, r.UomCode, r.Value)]);
            if (await DuplicateContentAsync(s, ctx with { Hash = registerHash }, outcome, r.ChannelCode, mc, r.UomCode, "S", ct).ConfigureAwait(false))
            {
                duplicateContent++;
                continue;
            }

            decimal? prev = null;
            if (mc is not null)
            {
                prev = await s.ScalarAsync<decimal?>(
                    s.Dialect.Page("SELECT value FROM mdm.register_value WHERE mc_id = @mc AND read_date < @d AND value IS NOT NULL AND quality <> 'R' ORDER BY read_date DESC", "o", "n"),
                    new { mc = mc.Id, d = b.ReadDate, o = 0, n = 1 }, ct).ConfigureAwait(false);
            }

            var linked = r.ChannelCode.EndsWith("_REG", StringComparison.Ordinal) ? r.ChannelCode[..^4] : null;
            var input = new RegisterDayInput(
                serviceType, device is not null, mc is not null, install is not null, mc?.UomCode ?? string.Empty, r.UomCode, r.Value, prev, mc?.DialMax,
                linked is not null && intervalTotals.TryGetValue(linked, out var sum) ? sum : null);
            var result = VeeEngine.ValidateRegister(rules.Rules, input);
            exceptions += await this.StoreRegisterDayAsync(s, ctx with { Hash = registerHash }, r, mc, result, ct).ConfigureAwait(false);
            anyHeld |= result.Outcome == DayOutcome.Pending;
            anyRejected |= result.Outcome == DayOutcome.Rejected;
        }

        if (channelCodes.Count == 0)
        {
            anyRejected = true;
            exceptions += await this.RaiseAsync(s, ctx, null, null, null, new VeeFinding("CNT", "ERROR", true, "Message has no readings", null), ct).ConfigureAwait(false);
        }

        // Every channel equal to the current measurements: "Duplicate content" (prototype), no new version anywhere.
        var allDuplicate = channelCodes.Count > 0 && duplicateContent == channelCodes.Count;
        if (allDuplicate)
        {
            outcome = "DUPLICATE_CONTENT";
        }

        var ifOutcome = anyRejected ? "REJECTED" : anyHeld ? "HELD" : allDuplicate ? "DUPLICATE" : "ACCEPTED";
        await this.LogAsync(s, iface, b, ifOutcome, "read_batch", b.MeterNo, $"{outcome}; {channelCodes.Count} channel(s); {duplicateContent} duplicate content; {exceptions} exception(s)", now, ct).ConfigureAwait(false);
        await MarkAsync(s, b, "PROCESSED", null, now, ct).ConfigureAwait(false);
        return new BatchOutcome(b.Id, outcome, "PROCESSED", channelCodes.Count, exceptions);
    }

    /// <summary>
    /// A channel-day whose content equals the current measurement's content (another message ID) is recorded as a DUPLICATE IMD
    /// and creates no new version (prototype "Duplicate content"). Reprocessing the same landing row always re-runs VEE.
    /// </summary>
    private static async Task<bool> DuplicateContentAsync(DbSession s, DayContext c, string outcome, string channel, McRow? mc, string uom, string kind, CancellationToken ct)
    {
        if (mc is null || outcome == "REPROCESS")
        {
            return false;
        }

        var current = await s.QuerySingleOrDefaultAsync<CurrentImdRow>(
            kind == "S"
                ? "SELECT i.id, i.payload_hash FROM mdm.register_value md JOIN mdm.imd i ON i.id = md.imd_id AND i.read_date = md.read_date WHERE md.mc_id = @mc AND md.read_date = @d"
                : "SELECT i.id, i.payload_hash FROM mdm.measurement_day md JOIN mdm.imd i ON i.id = md.imd_id AND i.read_date = md.read_date WHERE md.mc_id = @mc AND md.read_date = @d",
            new { mc = mc.Id, d = c.Batch.ReadDate }, ct).ConfigureAwait(false);
        if (current is null || !string.Equals(current.PayloadHash, c.Hash, StringComparison.Ordinal))
        {
            return false;
        }

        await InsertImdAsync(s, c.Batch, channel, c.Device?.Id, mc.Id, uom, kind, "DUPLICATE", $"Same content as the current measurement (IMD {current.Id.ToString(CultureInfo.InvariantCulture)}); no new version", c.Hash, c.Now, c.RuleVersion, null, (short)0, ct).ConfigureAwait(false);
        return true;
    }

    /// <summary>Marks a landing row as failed (after rollback) or releases it for retry.</summary>
    public static async Task FailAsync(DbSession s, long batchId, DateOnly readDate, string error, int maxAttempts, DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        await s.ExecuteAsync(
            "UPDATE hes.read_batch SET status = CASE WHEN attempt_count >= @max THEN 'ERROR' ELSE 'NEW' END, error_text = @e, processed_at_utc = @now, picked_by = NULL WHERE id = @id AND read_date = @d",
            new { max = maxAttempts, e = error.Length > 1000 ? error[..1000] : error, now, id = batchId, d = readDate }, ct).ConfigureAwait(false);
    }

    private static async Task MarkAsync(DbSession s, BatchRow b, string status, string? error, DateTime now, CancellationToken ct)
        => await s.ExecuteAsync(
            "UPDATE hes.read_batch SET status = @st, error_text = @e, processed_at_utc = @now WHERE id = @id AND read_date = @d",
            new { st = status, e = error, now, id = b.Id, d = b.ReadDate }, ct).ConfigureAwait(false);

    /// <summary>
    /// History for statistical VEE rules over the 7 previous local days: average interval and daily total from FINAL days,
    /// plus the typical value per interval position (reference for SPK and for HIST/PROFILE estimation). Positions are counted
    /// from the start of each local day; positions without data take the average interval.
    /// </summary>
    internal static async Task<ChannelHistory> HistoryAsync(DbSession s, long mcId, DateOnly date, LocalCalendar calendar, int minutes, int expectedCount, CancellationToken ct)
    {
        var rows = await s.QueryAsync<HistRow>(
            "SELECT total_value, interval_count, missing_count FROM mdm.measurement_day WHERE mc_id = @mc AND read_date >= @f AND read_date < @d AND status = 'FINAL' AND total_value IS NOT NULL",
            new { mc = mcId, f = date.AddDays(-7), d = date }, ct).ConfigureAwait(false);
        if (rows.Count == 0)
        {
            return ChannelHistory.None;
        }

        var count = rows.Sum(r => r.IntervalCount - r.MissingCount);
        var total = rows.Sum(r => r.TotalValue ?? 0m);
        var average = count > 0 ? total / count : (decimal?)null;
        if (minutes <= 0 || expectedCount <= 0)
        {
            return new ChannelHistory(average, total / rows.Count, null);
        }

        var (from, _) = calendar.DayBoundsUtc(date.AddDays(-7));
        var (to, _) = calendar.DayBoundsUtc(date);
        var values = await s.QueryAsync<HistValueRow>(
            "SELECT interval_start_utc, value FROM mdm.interval_value WHERE mc_id = @mc AND interval_start_utc >= @f AND interval_start_utc < @t AND quality IN ('V', 'E', 'D') AND value IS NOT NULL",
            new { mc = mcId, f = from, t = to }, ct).ConfigureAwait(false);
        if (values.Count == 0)
        {
            return new ChannelHistory(average, total / rows.Count, null);
        }

        var sums = new decimal[expectedCount];
        var counts = new int[expectedCount];
        var starts = Enumerable.Range(1, 7).Select(k => calendar.DayBoundsUtc(date.AddDays(-k)).Item1).OrderBy(x => x).ToArray();
        foreach (var v in values)
        {
            var dayStart = starts.LastOrDefault(st => st <= v.IntervalStartUtc);
            var pos = (int)((v.IntervalStartUtc - dayStart).TotalMinutes / minutes);
            if (pos >= 0 && pos < expectedCount)
            {
                sums[pos] += v.Value!.Value;
                counts[pos]++;
            }
        }

        var profile = Enumerable.Range(0, expectedCount).Select(i => counts[i] > 0 ? sums[i] / counts[i] : average ?? 0m).ToList();
        return new ChannelHistory(average, total / rows.Count, profile);
    }

    private static string UomOf(string code, IReadOnlyList<IntervalRow> i, IReadOnlyList<RegisterRow> r)
        => i.FirstOrDefault(x => x.ChannelCode == code)?.UomCode ?? r.FirstOrDefault(x => x.ChannelCode == code)?.UomCode ?? string.Empty;

    private static string KindOf(string code, IReadOnlyList<RegisterRow> r) => r.Any(x => x.ChannelCode == code) ? "S" : "I";

    private async Task<int> StoreIntervalDayAsync(DbSession s, DayContext c, string channel, string uom, McRow? mc, int minutes, DateTime dayStart, IntervalDayResult result, CancellationToken ct)
    {
        var imdStatus = result.Outcome switch { DayOutcome.Final => "VALID", DayOutcome.Pending => "HELD", _ => "FAILED" };
        if (mc is null || result.Outcome == DayOutcome.Rejected)
        {
            var imdId = await InsertImdAsync(s, c.Batch, channel, c.Device?.Id, mc?.Id, uom, "I", imdStatus, (result.Findings.Count > 0 ? result.Findings[0].Message : null), c.Hash, c.Now, c.RuleVersion, null, (short)0, ct).ConfigureAwait(false);
            return await this.RaiseAllAsync(s, c, mc, imdId, null, result.Findings, ct).ConfigureAwait(false);
        }

        var existing = await s.QuerySingleOrDefaultAsync<DayRow>(
            "SELECT id, version_no, status FROM mdm.measurement_day WHERE mc_id = @mc AND read_date = @d", new { mc = mc.Id, d = c.Batch.ReadDate }, ct).ConfigureAwait(false);
        var version = (short)((existing?.VersionNo ?? 0) + 1);
        var imd = await InsertImdAsync(s, c.Batch, channel, c.Device!.Id, mc.Id, uom, "I", imdStatus, null, c.Hash, c.Now, c.RuleVersion, version, (short)(existing is null ? 0 : 1), ct).ConfigureAwait(false);
        var starts = Enumerable.Range(0, result.Intervals.Count).Select(i => dayStart.AddMinutes(i * minutes)).ToList();
        var changes = new List<object?[]>();
        var edited = 0;
        var finalValues = result.Intervals.Select(i => (i.Value, i.Quality)).ToArray();

        if (existing is null)
        {
            await s.BulkLoadAsync(
                new BulkTable("mdm.interval_value", [new("mc_id", BulkColumnType.Int64), new("interval_start_utc", BulkColumnType.TimestampUtc), new("value", BulkColumnType.Decimal), new("quality", BulkColumnType.Text)]),
                result.Intervals.Select((iv, i) => new object?[] { mc.Id, starts[i], iv.Value, iv.Quality }),
                ct).ConfigureAwait(false);
        }
        else
        {
            var old = (await s.QueryAsync<StoredInterval>(
                "SELECT interval_start_utc, value, quality FROM mdm.interval_value WHERE mc_id = @mc AND interval_start_utc >= @f AND interval_start_utc < @t",
                new { mc = mc.Id, f = dayStart, t = dayStart.AddMinutes(result.Intervals.Count * minutes) }, ct).ConfigureAwait(false))
                .ToDictionary(o => o.IntervalStartUtc);
            for (var i = 0; i < result.Intervals.Count; i++)
            {
                var iv = result.Intervals[i];
                if (!old.TryGetValue(starts[i], out var o))
                {
                    await s.ExecuteAsync("INSERT INTO mdm.interval_value (mc_id, interval_start_utc, value, quality) VALUES (@mc, @t, @v, @q)", new { mc = mc.Id, t = starts[i], v = iv.Value, q = iv.Quality }, ct).ConfigureAwait(false);
                    continue;
                }

                if (o.Quality == Quality.Edited)
                {
                    // A manual edit wins over resent data.
                    finalValues[i] = (o.Value, Quality.Edited);
                    edited++;
                    if (o.Value != iv.Value)
                    {
                        changes.Add(Change(mc.Id, starts[i], c.Batch.ReadDate, version, "KEPT_EDIT", iv.Value, o.Value, iv.Quality, Quality.Edited, null, "Manual edit kept over resent data", c));
                    }

                    continue;
                }

                if (o.Value != iv.Value || o.Quality != iv.Quality)
                {
                    await s.ExecuteAsync("UPDATE mdm.interval_value SET value = @v, quality = @q WHERE mc_id = @mc AND interval_start_utc = @t", new { v = iv.Value, q = iv.Quality, mc = mc.Id, t = starts[i] }, ct).ConfigureAwait(false);
                    if (iv.Quality != Quality.Estimated)
                    {
                        changes.Add(Change(mc.Id, starts[i], c.Batch.ReadDate, version, "CORRECTION", o.Value, iv.Value, o.Quality, iv.Quality, null, "Resent or reprocessed data", c));
                    }
                }
            }
        }

        foreach (var iv in result.Intervals.Where(x => x.Quality == Quality.Estimated))
        {
            changes.Add(Change(mc.Id, starts[iv.Seq - 1], c.Batch.ReadDate, version, "ESTIMATE", iv.OriginalValue, iv.Value, iv.OriginalValue is null ? null : Quality.Rejected, Quality.Estimated, iv.Method, "VEE estimation", c));
        }

        if (changes.Count > 0)
        {
            await s.BulkLoadAsync(ChangeTable, changes, ct).ConfigureAwait(false);
        }

        var usable = finalValues.Where(v => v.Value is not null && v.Quality is not (Quality.Rejected or Quality.Pending)).ToList();
        decimal? total = usable.Count > 0 ? usable.Sum(v => v.Value!.Value) : null;
        var status = result.Outcome == DayOutcome.Pending ? "PENDING" : "FINAL";
        var args = new Dictionary<string, object?>
        {
            ["mc"] = TypedNull.Of(mc.Id), ["d"] = TypedNull.Of(c.Batch.ReadDate), ["st"] = TypedNull.Of(status), ["v"] = TypedNull.Of(version), ["imd"] = TypedNull.Of(imd), ["tot"] = TypedNull.Of(total), ["n"] = TypedNull.Of((short)finalValues.Length),
            ["miss"] = TypedNull.Of((short)finalValues.Count(v => v.Value is null || v.Quality is Quality.Pending or Quality.Rejected)), ["est"] = TypedNull.Of((short)finalValues.Count(v => v.Quality == Quality.Estimated)),
            ["ed"] = TypedNull.Of((short)edited), ["rej"] = TypedNull.Of((short)finalValues.Count(v => v.Quality == Quality.Rejected)), ["em"] = TypedNull.Of(result.EstimationMethod), ["rs"] = TypedNull.Of(c.RuleVersion),
            ["fin"] = TypedNull.Of<DateTime?>(status == "FINAL" ? c.Now : null), ["now"] = TypedNull.Of(c.Now), ["by"] = TypedNull.Of(worker),
        };
        long dayId;
        if (existing is null)
        {
            dayId = await s.InsertReturningIdAsync(
                "INSERT INTO mdm.measurement_day (mc_id, read_date, channel_kind, status, version_no, imd_id, total_value, interval_count, missing_count, estimated_count, edited_count, rejected_count, est_method, rule_set_version, finalized_at_utc, updated_at_utc, updated_by) " +
                "VALUES (@mc, @d, 'I', @st, @v, @imd, @tot, @n, @miss, @est, @ed, @rej, @em, @rs, @fin, @now, @by)",
                "id", args, ct).ConfigureAwait(false);
        }
        else
        {
            dayId = existing.Id;
            await s.ExecuteAsync(
                "UPDATE mdm.measurement_day SET status = @st, version_no = @v, imd_id = @imd, total_value = @tot, interval_count = @n, missing_count = @miss, estimated_count = @est, edited_count = @ed, rejected_count = @rej, est_method = @em, rule_set_version = @rs, finalized_at_utc = @fin, updated_at_utc = @now, updated_by = @by " +
                "WHERE mc_id = @mc AND read_date = @d",
                args, ct).ConfigureAwait(false);
        }

        await this.CloseResolvedAsync(s, c, mc.Id, result.Findings.Select(f => f.RuleCode), ct).ConfigureAwait(false);
        return await this.RaiseAllAsync(s, c, mc, imd, dayId, result.Findings, ct).ConfigureAwait(false);
    }

    private async Task<int> StoreRegisterDayAsync(DbSession s, DayContext c, RegisterRow r, McRow? mc, RegisterDayResult result, CancellationToken ct)
    {
        var imdStatus = result.Outcome switch { DayOutcome.Final => "VALID", DayOutcome.Pending => "HELD", _ => "FAILED" };
        if (mc is null || result.Outcome == DayOutcome.Rejected)
        {
            var imdId = await InsertImdAsync(s, c.Batch, r.ChannelCode, c.Device?.Id, mc?.Id, r.UomCode, "S", imdStatus, (result.Findings.Count > 0 ? result.Findings[0].Message : null), c.Hash, c.Now, c.RuleVersion, null, (short)0, ct).ConfigureAwait(false);
            return await this.RaiseAllAsync(s, c, mc, imdId, null, result.Findings, ct).ConfigureAwait(false);
        }

        var existing = await s.QuerySingleOrDefaultAsync<RegRow>("SELECT value, quality, version_no, original_value FROM mdm.register_value WHERE mc_id = @mc AND read_date = @d", new { mc = mc.Id, d = c.Batch.ReadDate }, ct).ConfigureAwait(false);
        var version = (short)((existing?.VersionNo ?? 0) + 1);
        var imd = await InsertImdAsync(s, c.Batch, r.ChannelCode, c.Device!.Id, mc.Id, r.UomCode, "S", imdStatus, null, c.Hash, c.Now, c.RuleVersion, version, (short)(existing is null ? 0 : 1), ct).ConfigureAwait(false);
        var value = result.Value;
        var quality = result.Quality;
        if (existing is { Quality: Quality.Edited })
        {
            value = existing.Value;
            quality = Quality.Edited;
        }

        if (existing is null)
        {
            await s.ExecuteAsync(
                "INSERT INTO mdm.register_value (mc_id, read_date, read_at_utc, value, quality, version_no, imd_id, is_rollover, original_value) VALUES (@mc, @d, @at, @v, @q, @ver, @imd, @ro, @orig)",
                new { mc = mc.Id, d = c.Batch.ReadDate, at = r.ReadAtUtc, v = value, q = quality, ver = version, imd, ro = result.IsRollover, orig = r.Value }, ct).ConfigureAwait(false);
        }
        else
        {
            await s.ExecuteAsync(
                "UPDATE mdm.register_value SET read_at_utc = @at, value = @v, quality = @q, version_no = @ver, imd_id = @imd, is_rollover = @ro WHERE mc_id = @mc AND read_date = @d",
                new { mc = mc.Id, d = c.Batch.ReadDate, at = r.ReadAtUtc, v = value, q = quality, ver = version, imd, ro = result.IsRollover }, ct).ConfigureAwait(false);
        }

        var status = result.Outcome == DayOutcome.Pending ? "PENDING" : "FINAL";
        var day = await s.QuerySingleOrDefaultAsync<DayRow>("SELECT id, version_no, status FROM mdm.measurement_day WHERE mc_id = @mc AND read_date = @d", new { mc = mc.Id, d = c.Batch.ReadDate }, ct).ConfigureAwait(false);
        var args = new { mc = mc.Id, d = c.Batch.ReadDate, st = status, v = version, imd, tot = result.Advance, ro = result.IsRollover, rs = c.RuleVersion, fin = status == "FINAL" ? c.Now : (DateTime?)null, now = c.Now, by = worker, rej = (short)(quality == Quality.Rejected ? 1 : 0), miss = (short)(value is null ? 1 : 0) };
        long dayId;
        if (day is null)
        {
            dayId = await s.InsertReturningIdAsync(
                "INSERT INTO mdm.measurement_day (mc_id, read_date, channel_kind, status, version_no, imd_id, total_value, interval_count, missing_count, rejected_count, is_rollover, rule_set_version, finalized_at_utc, updated_at_utc, updated_by) " +
                "VALUES (@mc, @d, 'S', @st, @v, @imd, @tot, 1, @miss, @rej, @ro, @rs, @fin, @now, @by)",
                "id", args, ct).ConfigureAwait(false);
        }
        else
        {
            dayId = day.Id;
            await s.ExecuteAsync(
                "UPDATE mdm.measurement_day SET status = @st, version_no = @v, imd_id = @imd, total_value = @tot, missing_count = @miss, rejected_count = @rej, is_rollover = @ro, rule_set_version = @rs, finalized_at_utc = @fin, updated_at_utc = @now, updated_by = @by WHERE mc_id = @mc AND read_date = @d",
                args, ct).ConfigureAwait(false);
        }

        await this.CloseResolvedAsync(s, c, mc.Id, result.Findings.Select(f => f.RuleCode), ct).ConfigureAwait(false);
        return await this.RaiseAllAsync(s, c, mc, imd, dayId, result.Findings, ct).ConfigureAwait(false);
    }

    private static async Task<long> InsertImdAsync(DbSession s, BatchRow b, string channel, long? deviceId, long? mcId, string uom, string kind, string status, string? error, string hash, DateTime now, int? ruleVersion, short? measurementVersion, short reprocess, CancellationToken ct)
        => await s.InsertReturningIdAsync(
            "INSERT INTO mdm.imd (hes_batch_id, read_date, batch_ref, corr_id, source_system, meter_no, channel_code, device_id, mc_id, uom_code, channel_kind, status, error_text, payload_hash, received_at_utc, processed_at_utc, rule_set_version, measurement_version, reprocess_count) " +
            "VALUES (@b, @d, @ref, @corr, @src, @m, @ch, @dev, @mc, @uom, @k, @st, @err, @h, @now, @now, @rs, @mv, @rp)",
            "id",
            new { b = b.Id, d = b.ReadDate, @ref = b.BatchRef, corr = b.CorrId, src = b.SourceSystem, m = b.MeterNo, ch = Trunc(channel, 16), dev = deviceId, mc = mcId, uom = Trunc(uom, 10), k = kind, st = status, err = error, h = hash, now, rs = ruleVersion, mv = measurementVersion, rp = reprocess },
            ct).ConfigureAwait(false);

    private async Task<int> RaiseAllAsync(DbSession s, DayContext c, McRow? mc, long? imdId, long? dayId, IReadOnlyList<VeeFinding> findings, CancellationToken ct)
    {
        var n = 0;
        foreach (var f in findings)
        {
            n += await this.RaiseAsync(s, c, mc, imdId, dayId, f, ct).ConfigureAwait(false);
        }

        return n;
    }

    private async Task<int> RaiseAsync(DbSession s, DayContext c, McRow? mc, long? imdId, long? dayId, VeeFinding f, CancellationToken ct)
    {
        // One open exception per meter/channel/day/rule: refresh it instead of duplicating.
        var open = await s.ScalarAsync<long?>(
            "SELECT id FROM mdm.vee_exception WHERE meter_no = @m AND read_date = @d AND rule_code = @r AND ((@mc IS NULL AND mc_id IS NULL) OR mc_id = @mc) AND status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS')",
            new { m = c.Batch.MeterNo, d = c.Batch.ReadDate, r = f.RuleCode, mc = mc?.Id }, ct).ConfigureAwait(false);
        if (open is { } id)
        {
            await s.ExecuteAsync(
                "UPDATE mdm.vee_exception SET detail = @det, imd_id = @imd, measurement_day_id = @day, is_blocking = @blk, updated_at_utc = @now, updated_by = @by, row_version = row_version + 1 WHERE id = @id",
                new { det = f.Detail, imd = imdId, day = dayId, blk = f.Blocking, now = c.Now, by = worker, id }, ct).ConfigureAwait(false);
            return 0;
        }

        var excId = await s.InsertReturningIdAsync(
            "INSERT INTO mdm.vee_exception (exception_no, rule_code, severity, status, is_blocking, device_id, meter_no, mc_id, service_point_id, read_date, imd_id, measurement_day_id, message, detail, rule_set_version, corr_id, created_at_utc, created_by) " +
            "VALUES (@no, @r, @sev, 'OPEN', @blk, @dev, @m, @mc, @sp, @d, @imd, @day, @msg, @det, @rs, @corr, @now, @by)",
            "id",
            new
            {
                no = Numbers.New("EXC", c.Now), r = f.RuleCode, sev = f.Severity, blk = f.Blocking, dev = c.Device?.Id, m = c.Batch.MeterNo, mc = mc?.Id, sp = c.Install?.ServicePointId, d = c.Batch.ReadDate,
                imd = imdId, day = dayId, msg = f.Message, det = f.Detail, rs = c.RuleVersion, corr = c.Batch.CorrId, now = c.Now, by = worker,
            },
            ct).ConfigureAwait(false);
        await s.ExecuteAsync(
            "INSERT INTO mdm.exception_history (exception_id, action, to_status, note, username, at_utc) VALUES (@id, 'CREATE', 'OPEN', @note, @by, @now)",
            new { id = excId, note = f.Message, by = worker, now = c.Now }, ct).ConfigureAwait(false);
        return 1;
    }

    private async Task CloseResolvedAsync(DbSession s, DayContext c, long mcId, IEnumerable<string> stillFiring, CancellationToken ct)
    {
        var firing = stillFiring.ToHashSet(StringComparer.Ordinal);
        var open = await s.QueryAsync<OpenExc>(
            "SELECT id, rule_code, status FROM mdm.vee_exception WHERE read_date = @d AND (mc_id = @mc OR (mc_id IS NULL AND meter_no = @m)) AND status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS')",
            new { d = c.Batch.ReadDate, mc = mcId, m = c.Batch.MeterNo }, ct).ConfigureAwait(false);
        foreach (var e in open.Where(e => !firing.Contains(e.RuleCode)))
        {
            await s.ExecuteAsync(
                "UPDATE mdm.vee_exception SET status = 'RESOLVED', resolution_code = 'REPROCESSED', resolution_note = @note, resolved_at_utc = @now, is_blocking = @f, updated_at_utc = @now, updated_by = @by, row_version = row_version + 1 WHERE id = @id",
                new { note = "No longer raised after reprocessing", now = c.Now, f = false, by = worker, id = e.Id }, ct).ConfigureAwait(false);
            await s.ExecuteAsync(
                "INSERT INTO mdm.exception_history (exception_id, action, from_status, to_status, note, username, at_utc) VALUES (@id, 'AUTO_RESOLVE', @from, 'RESOLVED', @note, @by, @now)",
                new { id = e.Id, from = e.Status, note = "No longer raised after reprocessing", by = worker, now = c.Now }, ct).ConfigureAwait(false);
        }
    }

    private Task<int> LogAsync(DbSession s, string iface, BatchRow b, string outcome, string entityType, string? entityRef, string? text, DateTime now, CancellationToken ct)
        => s.ExecuteAsync(
            "INSERT INTO mdm.interface_message (interface_code, message_ref, corr_id, direction, outcome, entity_type, entity_ref, error_text, actor, created_at_utc) VALUES (@i, @ref, @corr, 'I', @o, @et, @er, @t, @a, @now)",
            new { i = iface, @ref = b.BatchRef, corr = b.CorrId, o = outcome, et = entityType, er = entityRef, t = text, a = worker, now }, ct);

    private object?[] Change(long mcId, DateTime start, DateOnly date, short version, string type, decimal? oldV, decimal? newV, string? oldQ, string? newQ, string? method, string reason, DayContext c)
        => [mcId, start, date, version, type, oldV, newV, oldQ, newQ, method, reason, worker, c.Now, c.Batch.CorrId];

    private static readonly BulkTable ChangeTable = new(
        "mdm.interval_change",
        [
            new("mc_id", BulkColumnType.Int64), new("interval_start_utc", BulkColumnType.TimestampUtc), new("read_date", BulkColumnType.Date), new("version_no", BulkColumnType.Int16),
            new("change_type", BulkColumnType.Text), new("old_value", BulkColumnType.Decimal), new("new_value", BulkColumnType.Decimal), new("old_quality", BulkColumnType.Text),
            new("new_quality", BulkColumnType.Text), new("est_method", BulkColumnType.Text), new("reason", BulkColumnType.Text), new("changed_by", BulkColumnType.Text),
            new("changed_at_utc", BulkColumnType.TimestampUtc), new("corr_id", BulkColumnType.Text),
        ]);

    private static string Trunc(string v, int n) => v.Length > n ? v[..n] : v;

    private sealed record DayContext(BatchRow Batch, DeviceRow? Device, InstallRow? Install, DateTime Now, int RuleVersion, string Hash);

    private sealed record BatchRow(long Id, string BatchRef, string SourceSystem, string MeterNo, DateOnly ReadDate, bool IsLate, bool IsResend, string CorrId);

    private sealed record IntervalRow(string ChannelCode, string UomCode, short SeqNo, DateTime IntervalStartUtc, short IntervalMinutes, decimal? Value);

    private sealed record RegisterRow(string ChannelCode, string UomCode, DateTime ReadAtUtc, decimal? Value);

    private sealed record InboundRow(string BatchRef, long HesBatchId, DateOnly ReadDate, string? PayloadHash, string Outcome);

    private sealed record DeviceRow(long Id, string ServiceType);

    private sealed record McRow(long Id, string ChannelCode, string UomCode, string ChannelKind, short? IntervalMinutes, decimal? DialMax);

    private sealed record InstallRow(long Id, long ServicePointId);

    private sealed record HistRow(decimal? TotalValue, short IntervalCount, short MissingCount);

    private sealed record HistValueRow(DateTime IntervalStartUtc, decimal? Value);

    private sealed record CurrentImdRow(long Id, string? PayloadHash);

    private sealed record DayRow(long Id, short VersionNo, string Status);

    private sealed record StoredInterval(DateTime IntervalStartUtc, decimal? Value, string Quality);

    private sealed record RegRow(decimal? Value, string Quality, short VersionNo, decimal? OriginalValue);

    private sealed record OpenExc(long Id, string RuleCode, string Status);

    private sealed record RuleRow(string RuleCode, short SequenceNo, string ServiceType, string ChannelKind, string Severity, bool IsEnabled, bool StopsChain, string? Params);
}

using System.Globalization;
using System.Text.Json;
using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Features.Ingestion;
using Advansys.Mdms.Domain.Time;
using Advansys.Mdms.Domain.Usage;

namespace Advansys.Mdms.Application.Features.Usage;

/// <summary>Result of delivering one outbox row.</summary>
public sealed record DeliveryResult(bool Success, bool Permanent, string? AckRef, string? Error);

/// <summary>Posts determinants to the billing system (contract Q-06; mock in test).</summary>
public interface IBillingClient
{
    /// <summary>Delivers one payload with its idempotency key.</summary>
    Task<DeliveryResult> DeliverAsync(string idempotencyKey, string payloadJson, string? correlationId, CancellationToken cancellationToken);
}

/// <summary>Usage calculation (worker) and billing delivery (worker).</summary>
public sealed class UsageProcessor(LocalCalendar calendar)
{
    /// <summary>Claim spec for usage requests.</summary>
    public static ClaimSpec RequestClaim { get; } = new("mdm.usage_request", ["id"], "status = 'NEW'", "requested_at_utc, id", "PICKED", ["id"]);

    /// <summary>Claim spec for due outbox rows.</summary>
    public static ClaimSpec OutboxClaim { get; } = new("mdm.billing_outbox", ["id"], "status = 'PENDING' AND (next_attempt_utc IS NULL OR next_attempt_utc <= @due)", "created_at_utc, id", "SENDING", ["id"]);

    /// <summary>Executes one usage request: calculates every selected service point. Returns (transactions, held).</summary>
    public async Task<(int Txns, int Held)> ProcessRequestAsync(DbSession s, long requestId, bool allowEstimated, DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        var r = await s.QuerySingleOrDefaultAsync<RequestRow>(
            "SELECT id, request_no, service_point_id, service_type, period_start, period_end, auto_queue, requested_by, corr_id FROM mdm.usage_request WHERE id = @id", new { id = requestId }, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Usage request {requestId} not found.");
        var (from, _) = calendar.DayBoundsUtc(r.PeriodStart);
        var (_, to) = calendar.DayBoundsUtc(r.PeriodEnd);
        IReadOnlyList<long> sps = r.ServicePointId is { } one
            ? [one]
            : await s.QueryAsync<long>(
                "SELECT DISTINCT ie.service_point_id FROM mdm.install_event ie JOIN mdm.service_point sp ON sp.id = ie.service_point_id WHERE (@st IS NULL OR sp.service_type = @st) AND ie.effective_from_utc < @to AND (ie.effective_to_utc IS NULL OR ie.effective_to_utc > @from) ORDER BY ie.service_point_id",
                new { st = r.ServiceType, from, to }, ct).ConfigureAwait(false);
        int txns = 0, held = 0;
        foreach (var sp in sps)
        {
            var status = await this.CalculateAsync(s, sp, r, allowEstimated, now, ct).ConfigureAwait(false);
            if (status is null)
            {
                continue;
            }

            txns++;
            held += status == "HELD" ? 1 : 0;
        }

        await s.ExecuteAsync("UPDATE mdm.usage_request SET status = 'DONE', finished_at_utc = @now, txn_count = @t, held_count = @h WHERE id = @id", new { now, t = txns, h = held, id = requestId }, ct).ConfigureAwait(false);
        return (txns, held);
    }

    /// <summary>Delivers one claimed outbox row.</summary>
    public static async Task<string> DeliverAsync(DbSession s, IBillingClient client, long outboxId, int maxAttempts, DateTime now, string worker, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(client);
        var o = await s.QuerySingleOrDefaultAsync<OutboxRow>("SELECT id, usage_txn_id, idempotency_key, payload, attempt_count, corr_id FROM mdm.billing_outbox WHERE id = @id", new { id = outboxId }, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Outbox {outboxId} not found.");
        DeliveryResult result;
        try
        {
            result = await client.DeliverAsync(o.IdempotencyKey, o.Payload, o.CorrId, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            result = new DeliveryResult(false, false, null, ex.GetType().Name + ": " + ex.Message);
        }

        string status;
        if (result.Success)
        {
            status = "ACKED";
            await s.ExecuteAsync("UPDATE mdm.billing_outbox SET status = 'ACKED', ack_ref = @a, sent_at_utc = @now, acked_at_utc = @now, last_error = NULL, picked_by = NULL WHERE id = @id", new { a = result.AckRef, now, id = o.Id }, ct).ConfigureAwait(false);
            await s.ExecuteAsync("UPDATE mdm.usage_txn SET status = 'DELIVERED' WHERE id = @id AND status = 'QUEUED'", new { id = o.UsageTxnId }, ct).ConfigureAwait(false);
        }
        else if (result.Permanent || o.AttemptCount >= maxAttempts)
        {
            status = "DEAD";
            await s.ExecuteAsync("UPDATE mdm.billing_outbox SET status = 'DEAD', last_error = @e, sent_at_utc = @now, picked_by = NULL WHERE id = @id", new { e = Trunc(result.Error), now, id = o.Id }, ct).ConfigureAwait(false);
            await s.ExecuteAsync("UPDATE mdm.usage_txn SET status = 'FAILED' WHERE id = @id AND status = 'QUEUED'", new { id = o.UsageTxnId }, ct).ConfigureAwait(false);
        }
        else
        {
            status = "PENDING";
            var delay = TimeSpan.FromSeconds(Math.Min(300, 5 * Math.Pow(2, Math.Max(0, o.AttemptCount - 1))));
            await s.ExecuteAsync("UPDATE mdm.billing_outbox SET status = 'PENDING', last_error = @e, sent_at_utc = @now, next_attempt_utc = @next, picked_by = NULL WHERE id = @id", new { e = Trunc(result.Error), now, next = now.Add(delay), id = o.Id }, ct).ConfigureAwait(false);
        }

        await HesProcessors.Log(s, "IF-04", o.IdempotencyKey, o.CorrId, status == "ACKED" ? "DELIVERED" : status == "DEAD" ? "DEAD" : "FAILED", "billing_outbox", o.Id.ToString(CultureInfo.InvariantCulture), result.Error ?? result.AckRef, worker, now, ct).ConfigureAwait(false);
        return status;
    }

    /// <summary>Calculates one service point; returns the new status, or null when nothing changed since the last version.</summary>
    private async Task<string?> CalculateAsync(DbSession s, long spId, RequestRow r, bool allowEstimated, DateTime now, CancellationToken ct)
    {
        var sp = await s.QuerySingleOrDefaultAsync<SpRow>("SELECT id, sp_no, service_type, account_id FROM mdm.service_point WHERE id = @id", new { id = spId }, ct).ConfigureAwait(false);
        if (sp is null)
        {
            return null;
        }

        var (from, _) = calendar.DayBoundsUtc(r.PeriodStart);
        var (_, to) = calendar.DayBoundsUtc(r.PeriodEnd);
        var installs = await s.QueryAsync<InstallRow>(
            "SELECT device_id, effective_from_utc, effective_to_utc FROM mdm.install_event WHERE service_point_id = @sp AND effective_from_utc < @to AND (effective_to_utc IS NULL OR effective_to_utc > @from) ORDER BY effective_from_utc",
            new { sp = spId, from, to }, ct).ConfigureAwait(false);
        var primaryCode = sp.ServiceType == "E" ? "E_AI" : "W_VOL";
        var days = new List<UsageDay>();
        var primary = new List<UsageInterval>();
        var reactive = new List<UsageInterval>();
        var devices = new List<(long Device, DateOnly From, DateOnly To)>();
        foreach (var i in installs)
        {
            var f = i.EffectiveFromUtc > from ? i.EffectiveFromUtc : from;
            var t = i.EffectiveToUtc is { } e && e < to ? e : to;
            devices.Add((i.DeviceId, calendar.LocalDateOf(f), calendar.LocalDateOf(t.AddTicks(-1))));
            var mcs = await s.QueryAsync<McRow>("SELECT id, channel_code, interval_minutes FROM mdm.measuring_component WHERE device_id = @d AND channel_code IN (@codes)", new { d = i.DeviceId, codes = new[] { primaryCode, "E_RI" } }, ct).ConfigureAwait(false);
            foreach (var mc in mcs)
            {
                var values = await s.QueryAsync<ValueRow>(
                    "SELECT interval_start_utc, value, quality FROM mdm.interval_value WHERE mc_id = @mc AND interval_start_utc >= @f AND interval_start_utc < @t ORDER BY interval_start_utc",
                    new { mc = mc.Id, f, t }, ct).ConfigureAwait(false);
                var target = mc.ChannelCode == primaryCode ? primary : reactive;
                target.AddRange(values.Select(v => new UsageInterval(v.IntervalStartUtc, mc.IntervalMinutes ?? 15, v.Value, v.Quality)));
                if (mc.ChannelCode == primaryCode)
                {
                    var hdr = await s.QueryAsync<DayRow>(
                        "SELECT read_date, status, missing_count, estimated_count, edited_count FROM mdm.measurement_day WHERE mc_id = @mc AND read_date >= @df AND read_date <= @dt",
                        new { mc = mc.Id, df = calendar.LocalDateOf(f), dt = calendar.LocalDateOf(t.AddTicks(-1)) }, ct).ConfigureAwait(false);
                    days.AddRange(hdr.Select(d => new UsageDay(d.ReadDate, d.Status, d.MissingCount, d.EstimatedCount, d.EditedCount)));
                }
            }
        }

        var tou = sp.ServiceType == "E"
            ? await s.QueryAsync<TouPeriod>(
                "SELECT p.period_code AS code, p.start_minute, p.end_minute, p.day_mask FROM mdm.tou_period p JOIN mdm.tou_schedule t ON t.id = p.tou_schedule_id WHERE t.service_type = 'E' AND t.is_active = @a AND t.id = (SELECT MIN(id) FROM mdm.tou_schedule WHERE service_type = 'E' AND is_active = @a)",
                new { a = true }, ct).ConfigureAwait(false)
            : [];
        var result = UsageCalculator.Calculate(new UsageInput(sp.ServiceType, r.PeriodStart, r.PeriodEnd, allowEstimated, days, primary, reactive, tou, installs.Count > 0), calendar);
        var status = result.Eligible ? "CALCULATED" : "HELD";
        var signature = JsonSerializer.Serialize(new { status, d = result.Determinants.Select(d => new { d.Code, d.TouPeriod, Quantity = Norm(d.Quantity) }) });

        // Versioning: identical to the latest version => nothing new (no duplicate billing effect).
        var latest = await s.QuerySingleOrDefaultAsync<TxnRow>(
            s.Dialect.Page("SELECT id, version_no, status FROM mdm.usage_txn WHERE service_point_id = @sp AND period_start = @ps AND period_end = @pe ORDER BY version_no DESC", "o", "n"),
            new { sp = spId, ps = r.PeriodStart, pe = r.PeriodEnd, o = 0, n = 1 }, ct).ConfigureAwait(false);
        if (latest is not null)
        {
            var prev = await s.QueryAsync<DetRow>("SELECT determinant_code, tou_period_code, quantity FROM mdm.usage_determinant WHERE usage_txn_id = @id ORDER BY sort_no", new { id = latest.Id }, ct).ConfigureAwait(false);
            var prevStatus = latest.Status is "HELD" ? "HELD" : "CALCULATED";
            var prevSig = JsonSerializer.Serialize(new { status = prevStatus, d = prev.Select(d => new { Code = d.DeterminantCode, TouPeriod = d.TouPeriodCode, Quantity = Norm(d.Quantity) }) });
            if (prevSig == signature && latest.Status != "SUPERSEDED")
            {
                return null;
            }
        }

        var version = (short)((latest?.VersionNo ?? 0) + 1);
        var key = $"{sp.SpNo}|{r.PeriodStart:yyyy-MM-dd}|{r.PeriodEnd:yyyy-MM-dd}|v{version}";
        var txnNo = Numbers.New("USG", now);
        var txnId = await s.InsertReturningIdAsync(
            "INSERT INTO mdm.usage_txn (txn_no, service_point_id, account_id, service_type, period_start, period_end, status, idempotency_key, version_no, allow_estimated, estimated_count, edited_count, missing_count, issue_count, calculated_at_utc, calculated_by, corr_id) " +
            "VALUES (@no, @sp, @acc, @st, @ps, @pe, @status, @key, @v, @ae, @est, @ed, @miss, @iss, @now, @by, @corr)",
            "id",
            new { no = txnNo, sp = spId, acc = sp.AccountId, st = sp.ServiceType, ps = r.PeriodStart, pe = r.PeriodEnd, status, key, v = version, ae = allowEstimated, est = result.EstimatedCount, ed = result.EditedCount, miss = result.MissingCount, iss = result.Issues.Count, now, by = r.RequestedBy, corr = r.CorrId },
            ct).ConfigureAwait(false);
        if (latest is not null)
        {
            await s.ExecuteAsync("UPDATE mdm.usage_txn SET status = 'SUPERSEDED', superseded_by_id = @n WHERE id = @id AND status IN ('CALCULATED', 'HELD', 'QUEUED', 'FAILED')", new { n = txnId, id = latest.Id }, ct).ConfigureAwait(false);
            await s.ExecuteAsync("UPDATE mdm.billing_outbox SET status = 'CANCELLED' WHERE usage_txn_id = @id AND status = 'PENDING'", new { id = latest.Id }, ct).ConfigureAwait(false);
        }

        foreach (var d in result.Determinants)
        {
            await s.ExecuteAsync("INSERT INTO mdm.usage_determinant (usage_txn_id, determinant_code, uom_code, quantity, tou_period_code, sort_no) VALUES (@t, @c, @u, @q, @p, @s)", new { t = txnId, c = d.Code, u = d.Uom, q = d.Quantity, p = d.TouPeriod, s = (short)d.Sort }, ct).ConfigureAwait(false);
        }

        foreach (var i in result.Issues)
        {
            await s.ExecuteAsync("INSERT INTO mdm.usage_issue (usage_txn_id, issue_date, issue_code, message) VALUES (@t, @d, @c, @m)", new { t = txnId, d = i.Date, c = i.Code, m = i.Message }, ct).ConfigureAwait(false);
        }

        foreach (var (device, df, dt) in devices)
        {
            await s.ExecuteAsync("INSERT INTO mdm.usage_txn_device (usage_txn_id, device_id, from_date, to_date) VALUES (@t, @d, @f, @to)", new { t = txnId, d = device, f = df, to = dt }, ct).ConfigureAwait(false);
        }

        if (status == "CALCULATED" && r.AutoQueue)
        {
            if (await QueueAsync(s, txnId, now, ct).ConfigureAwait(false) is { } blockedBy)
            {
                await s.ExecuteAsync("UPDATE mdm.usage_txn SET status = 'BLOCKED' WHERE id = @id", new { id = txnId }, ct).ConfigureAwait(false);
                await s.ExecuteAsync(
                    "INSERT INTO mdm.usage_issue (usage_txn_id, issue_code, message) VALUES (@t, 'DELIVERED', @m)",
                    new { t = txnId, m = $"Same period already delivered as {blockedBy} (billing.redeliver_corrections = false)" }, ct).ConfigureAwait(false);
                status = "BLOCKED";
            }
            else
            {
                status = "QUEUED";
            }
        }

        return status;
    }

    /// <summary>
    /// Queues a CALCULATED transaction to the outbox with its payload. Returns null when queued, or the number of the
    /// already delivered transaction of the same service point and period when redelivery is blocked
    /// (<c>billing.redeliver_corrections</c> = false, prototype idempotency rule, PROPOSED Q-06). Nothing is changed when blocked.
    /// </summary>
    public static async Task<string?> QueueAsync(DbSession s, long txnId, DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        var t = await s.QuerySingleOrDefaultAsync<PayloadHead>(
            "SELECT u.id, u.txn_no, u.idempotency_key, u.version_no, u.service_type, u.period_start, u.period_end, u.status, u.corr_id, sp.sp_no, sp.tariff_code, a.account_no " +
            "FROM mdm.usage_txn u JOIN mdm.service_point sp ON sp.id = u.service_point_id LEFT JOIN mdm.account a ON a.id = u.account_id WHERE u.id = @id",
            new { id = txnId }, ct).ConfigureAwait(false) ?? throw AppException.NotFound("Usage transaction");
        if (t.Status != "CALCULATED")
        {
            throw AppException.Conflict("not_eligible", $"Only CALCULATED usage can be queued (status {t.Status}).");
        }

        var redeliver = await s.ScalarAsync<string?>("SELECT setting_value FROM mdm.app_setting WHERE setting_key = @k", new { k = "billing.redeliver_corrections" }, ct).ConfigureAwait(false);
        if (!string.Equals(redeliver, "true", StringComparison.OrdinalIgnoreCase))
        {
            var delivered = await s.ScalarAsync<string?>(
                s.Dialect.Page("SELECT o.txn_no FROM mdm.usage_txn o JOIN mdm.usage_txn u ON u.service_point_id = o.service_point_id AND u.period_start = o.period_start AND u.period_end = o.period_end WHERE u.id = @id AND o.id <> @id AND o.status = 'DELIVERED' ORDER BY o.version_no", "x", "n"),
                new { id = txnId, x = 0, n = 1 }, ct).ConfigureAwait(false);
            if (delivered is not null)
            {
                return delivered;
            }
        }

        var payload = Sql.Json(await BuildPayloadAsync(s, t, ct).ConfigureAwait(false));
        await s.ExecuteAsync(
            "INSERT INTO mdm.billing_outbox (usage_txn_id, idempotency_key, payload, status, attempt_count, next_attempt_utc, corr_id, created_at_utc) VALUES (@t, @k, @p, 'PENDING', 0, @now, @corr, @now)",
            new { t = txnId, k = t.IdempotencyKey, p = payload, now, corr = t.CorrId }, ct).ConfigureAwait(false);
        await s.ExecuteAsync("UPDATE mdm.usage_txn SET status = 'QUEUED' WHERE id = @id", new { id = txnId }, ct).ConfigureAwait(false);
        return null;
    }

    /// <summary>
    /// Returns the billing payload of a usage transaction: the payload stored in the outbox when the transaction was
    /// queued, otherwise the payload built exactly as the worker builds it when queueing. Contract PROPOSED (Q-06).
    /// Returns (json, stored).
    /// </summary>
    public static async Task<(string Json, bool Stored)> PayloadAsync(DbSession s, long txnId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        var t = await s.QuerySingleOrDefaultAsync<PayloadHead>(
            "SELECT u.id, u.txn_no, u.idempotency_key, u.version_no, u.service_type, u.period_start, u.period_end, u.status, u.corr_id, sp.sp_no, sp.tariff_code, a.account_no " +
            "FROM mdm.usage_txn u JOIN mdm.service_point sp ON sp.id = u.service_point_id LEFT JOIN mdm.account a ON a.id = u.account_id WHERE u.id = @id",
            new { id = txnId }, ct).ConfigureAwait(false) ?? throw AppException.NotFound("Usage transaction");
        var stored = await s.QueryAsync<string>(
            s.Dialect.Page("SELECT payload FROM mdm.billing_outbox WHERE usage_txn_id = @id ORDER BY id DESC", "o", "n"),
            new { id = txnId, o = 0, n = 1 }, ct).ConfigureAwait(false);
        if (stored.Count > 0)
        {
            return (stored[0], true);
        }

        return (Sql.Json(await BuildPayloadAsync(s, t, ct).ConfigureAwait(false)).Json, false);
    }

    private static async Task<object> BuildPayloadAsync(DbSession s, PayloadHead t, CancellationToken ct)
    {
        var dets = await s.QueryAsync<DetFull>("SELECT determinant_code, uom_code, quantity, tou_period_code FROM mdm.usage_determinant WHERE usage_txn_id = @id ORDER BY sort_no", new { id = t.Id }, ct).ConfigureAwait(false);
        return new
        {
            contract = "advansys-mdms-determinants/0.1 (PROPOSED, Q-06)",
            t.IdempotencyKey,
            t.TxnNo,
            version = t.VersionNo,
            servicePoint = t.SpNo,
            account = t.AccountNo,
            tariff = t.TariffCode,
            serviceType = t.ServiceType,
            periodStart = t.PeriodStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            periodEnd = t.PeriodEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            determinants = dets.Select(d => new { code = d.DeterminantCode, uom = d.UomCode, quantity = d.Quantity, touPeriod = d.TouPeriodCode }),
        };
    }

    private static string? Norm(decimal? q) => q?.ToString("0.######", CultureInfo.InvariantCulture);

    private static string? Trunc(string? v) => v is { Length: > 1000 } ? v[..1000] : v;

    private sealed record RequestRow(long Id, string RequestNo, long? ServicePointId, string? ServiceType, DateOnly PeriodStart, DateOnly PeriodEnd, bool AutoQueue, string RequestedBy, string? CorrId);

    private sealed record SpRow(long Id, string SpNo, string ServiceType, long? AccountId);

    private sealed record InstallRow(long DeviceId, DateTime EffectiveFromUtc, DateTime? EffectiveToUtc);

    private sealed record McRow(long Id, string ChannelCode, short? IntervalMinutes);

    private sealed record ValueRow(DateTime IntervalStartUtc, decimal? Value, string Quality);

    private sealed record DayRow(DateOnly ReadDate, string Status, short MissingCount, short EstimatedCount, short EditedCount);

    private sealed record TxnRow(long Id, short VersionNo, string Status);

    private sealed record DetRow(string DeterminantCode, string? TouPeriodCode, decimal? Quantity);

    private sealed record DetFull(string DeterminantCode, string? UomCode, decimal? Quantity, string? TouPeriodCode);

    private sealed record OutboxRow(long Id, long UsageTxnId, string IdempotencyKey, string Payload, short AttemptCount, string? CorrId);

    private sealed record PayloadHead(long Id, string TxnNo, string IdempotencyKey, short VersionNo, string ServiceType, DateOnly PeriodStart, DateOnly PeriodEnd, string Status, string? CorrId, string SpNo, string TariffCode, string? AccountNo);
}

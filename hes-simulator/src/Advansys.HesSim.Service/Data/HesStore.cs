using System.Collections.Concurrent;
using Advansys.Data;
using Advansys.HesSim.Generation;

namespace Advansys.HesSim.Data;

/// <summary>Counts of rows written by one call.</summary>
/// <param name="Batches">Rows in hes.read_batch.</param>
/// <param name="Intervals">Rows in hes.interval_read.</param>
/// <param name="Registers">Rows in hes.register_read.</param>
/// <param name="Events">Rows in hes.device_event.</param>
public sealed record WriteCounts(long Batches, long Intervals, long Registers, long Events);

/// <summary>A command row of hes.command_request.</summary>
public sealed record CommandRow(long Id, string CommandRef, string MeterNo, string CommandType, DateTime RequestedAtUtc, DateTime? ExpiresAtUtc, string Status, string? ResultCode, string? ResultText, string? ResultBatchRef, DateTime? ExecutedAtUtc, string? CorrId);

/// <summary>A meter row of hes.meter.</summary>
public sealed record HesMeterRow(string MeterNo, string ServiceType, string Model, string RelayState, string CommStatus, bool Commissioned);

/// <summary>
/// Writes the <c>hes</c> landing schema through <see cref="SqlDb"/> (login in role hes_writer). Values go in with
/// the provider's bulk path (binary COPY on PostgreSQL); one call is one transaction.
/// </summary>
public sealed class HesStore
{
    private static readonly BulkTable ReadBatch = new("hes.read_batch",
    [
        new("batch_ref", BulkColumnType.Text),
        new("source_system", BulkColumnType.Text),
        new("meter_no", BulkColumnType.Text),
        new("read_date", BulkColumnType.Date),
        new("sent_at_utc", BulkColumnType.TimestampUtc),
        new("channel_count", BulkColumnType.Int16),
        new("payload_hash", BulkColumnType.Text),
        new("is_late", BulkColumnType.Boolean),
        new("is_resend", BulkColumnType.Boolean),
        new("corr_id", BulkColumnType.Text),
    ]);

    private static readonly BulkTable IntervalRead = new("hes.interval_read",
    [
        new("batch_id", BulkColumnType.Int64),
        new("read_date", BulkColumnType.Date),
        new("channel_code", BulkColumnType.Text),
        new("uom_code", BulkColumnType.Text),
        new("seq_no", BulkColumnType.Int16),
        new("interval_start_utc", BulkColumnType.TimestampUtc),
        new("interval_minutes", BulkColumnType.Int16),
        new("value", BulkColumnType.Decimal),
        new("status_flags", BulkColumnType.Int32),
    ]);

    private static readonly BulkTable RegisterRead = new("hes.register_read",
    [
        new("batch_id", BulkColumnType.Int64),
        new("read_date", BulkColumnType.Date),
        new("channel_code", BulkColumnType.Text),
        new("uom_code", BulkColumnType.Text),
        new("read_at_utc", BulkColumnType.TimestampUtc),
        new("value", BulkColumnType.Decimal),
        new("status_flags", BulkColumnType.Int32),
    ]);

    private static readonly BulkTable DeviceEvent = new("hes.device_event",
    [
        new("event_ref", BulkColumnType.Text),
        new("meter_no", BulkColumnType.Text),
        new("event_code", BulkColumnType.Text),
        new("severity", BulkColumnType.Text),
        new("occurred_at_utc", BulkColumnType.TimestampUtc),
        new("details", BulkColumnType.Text),
        new("corr_id", BulkColumnType.Text),
    ]);

    private static readonly BulkTable Meter = new("hes.meter",
    [
        new("meter_no", BulkColumnType.Text),
        new("serial_no", BulkColumnType.Text),
        new("service_type", BulkColumnType.Text),
        new("manufacturer", BulkColumnType.Text),
        new("model", BulkColumnType.Text),
        new("firmware", BulkColumnType.Text),
        new("comm_address", BulkColumnType.Text),
        new("relay_state", BulkColumnType.Text),
    ]);

    private readonly ConcurrentDictionary<int, bool> ensuredDays = new();

    /// <summary>Initializes a new instance of the <see cref="HesStore"/> class.</summary>
    public HesStore(SqlDb db) => this.Db = db ?? throw new ArgumentNullException(nameof(db));

    /// <summary>Gets the database.</summary>
    public SqlDb Db { get; }

    /// <summary>Checks that the database is reachable.</summary>
    public async Task<bool> PingAsync(CancellationToken ct = default)
    {
        await using var s = await this.Db.OpenAsync(ct);
        return await s.ScalarAsync<int>("SELECT 1", null, ct) == 1;
    }

    /// <summary>Makes sure landing partitions exist for every local date in the range (hes.ensure_partitions).</summary>
    public async Task EnsurePartitionsAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        bool all = true;
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            all &= this.ensuredDays.ContainsKey(d.DayNumber);
        }

        if (all)
        {
            return;
        }

        await using var s = await this.Db.OpenAsync(ct);
        if (s.Dialect.Kind == DbProviderKind.SqlServer)
        {
            // SQL Server: one procedure maintains the partition functions of both schemas (granted to hes_writer).
            await s.ExecuteAsync("EXEC mdm.usp_ensure_partitions @p_from, @p_to", new { p_from = from, p_to = to }, ct);
        }
        else
        {
            await s.ScalarAsync<int>("SELECT hes.ensure_partitions(@p_from, @p_to)", new { p_from = from, p_to = to }, ct);
        }
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            this.ensuredDays[d.DayNumber] = true;
        }
    }

    /// <summary>Writes messages and events in one transaction.</summary>
    public async Task<WriteCounts> WriteAsync(IReadOnlyList<LandingMessage> messages, IReadOnlyList<DeviceEventRow> events, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(events);
        if (messages.Count > 0)
        {
            await this.EnsurePartitionsAsync(messages.Min(m => m.ReadDate), messages.Max(m => m.ReadDate), ct);
        }

        await using var s = await this.Db.OpenAsync(ct);
        await s.BeginAsync(cancellationToken: ct);
        try
        {
            long batches = 0, intervals = 0, registers = 0, evs = 0;
            if (messages.Count > 0)
            {
                batches = await s.BulkLoadAsync(ReadBatch, messages.Select(m => new object?[]
                {
                    m.BatchRef, m.SourceSystem, m.MeterNo, m.ReadDate, m.SentAtUtc, m.ChannelCount, m.PayloadHash(), m.IsLate, m.IsResend, m.CorrId,
                }), ct);

                // Generated ids are read back by correlation ID (unique per delivered message), narrowed by the meter/date index.
                var ids = await s.QueryAsync<BatchId>(
                    "SELECT id, corr_id FROM hes.read_batch WHERE meter_no IN (@meters) AND read_date IN (@dates) AND corr_id IN (@corrs)",
                    new Dictionary<string, object?>
                    {
                        ["meters"] = messages.Select(m => m.MeterNo).Distinct().ToList(),
                        ["dates"] = messages.Select(m => m.ReadDate).Distinct().ToList(),
                        ["corrs"] = messages.Select(m => m.CorrId).ToList(),
                    },
                    ct);
                var map = ids.ToDictionary(x => x.CorrId, x => x.Id, StringComparer.Ordinal);
                if (map.Count != messages.Count)
                {
                    throw new InvalidOperationException($"Read back {map.Count} batch ids for {messages.Count} messages.");
                }

                intervals = await s.BulkLoadAsync(IntervalRead, messages.SelectMany(m => m.Intervals.Select(i => new object?[]
                {
                    map[m.CorrId], m.ReadDate, i.Channel, i.Uom, i.SeqNo, i.StartUtc, i.Minutes, i.Value, i.StatusFlags,
                })), ct);
                registers = await s.BulkLoadAsync(RegisterRead, messages.SelectMany(m => m.Registers.Select(r => new object?[]
                {
                    map[m.CorrId], m.ReadDate, r.Channel, r.Uom, r.ReadAtUtc, r.Value, r.StatusFlags,
                })), ct);
            }

            if (events.Count > 0)
            {
                evs = await s.BulkLoadAsync(DeviceEvent, events.Select(e => new object?[]
                {
                    e.EventRef, e.MeterNo, e.EventCode, e.Severity, e.OccurredAtUtc, e.Details, e.CorrId,
                }), ct);
            }

            await s.CommitAsync(ct);
            return new WriteCounts(batches, intervals, registers, evs);
        }
        catch
        {
            await s.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>Lists the meters known in hes.meter.</summary>
    public async Task<IReadOnlyList<HesMeterRow>> ListMetersAsync(CancellationToken ct = default)
    {
        await using var s = await this.Db.OpenAsync(ct);
        return await s.QueryAsync<HesMeterRow>("SELECT m.meter_no, m.service_type, m.model, m.relay_state, m.comm_status, CASE WHEN EXISTS (SELECT 1 FROM hes.commissioning c WHERE c.meter_no = m.meter_no) THEN 1 ELSE 0 END AS commissioned FROM hes.meter m ORDER BY m.meter_no", null, ct);
    }

    /// <summary>Inserts the meters that hes.meter does not have yet. Returns the number inserted.</summary>
    public async Task<long> InsertMissingMetersAsync(IEnumerable<SimMeter> meters, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(meters);
        var existing = (await this.ListMetersAsync(ct)).Select(m => m.MeterNo).ToHashSet(StringComparer.Ordinal);
        var missing = meters.Where(m => !existing.Contains(m.MeterNo)).ToList();
        if (missing.Count == 0)
        {
            return 0;
        }

        await using var s = await this.Db.OpenAsync(ct);
        await s.BeginAsync(cancellationToken: ct);
        long n = await s.BulkLoadAsync(Meter, missing.Select(MeterRow), ct);
        await s.CommitAsync(ct);
        return n;
    }

    /// <summary>Writes commissioning notices and the new meters in one transaction.</summary>
    public async Task WriteCommissioningAsync(IReadOnlyList<CommissioningRow> rows, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0)
        {
            return;
        }

        await using var s = await this.Db.OpenAsync(ct);
        await s.BeginAsync(cancellationToken: ct);
        try
        {
            foreach (var r in rows)
            {
                await s.ExecuteAsync(
                    """
                    INSERT INTO hes.commissioning (meter_no, serial_no, service_type, device_config_code, manufacturer, model, firmware, comm_address, commissioned_at_utc, corr_id)
                    VALUES (@meter_no, @serial_no, @service_type, @config, @manufacturer, @model, @firmware, @comm_address, @at, @corr_id)
                    """,
                    new
                    {
                        meter_no = r.Meter.MeterNo,
                        serial_no = r.Meter.SerialNo,
                        service_type = r.Meter.ServiceType.ToString(),
                        config = r.Meter.ConfigCode,
                        manufacturer = r.Meter.Manufacturer,
                        model = r.Meter.Model,
                        firmware = r.Meter.Firmware,
                        comm_address = r.Meter.CommAddress,
                        at = r.CommissionedAtUtc,
                        corr_id = r.CorrId,
                    },
                    ct);
            }

            await s.BulkLoadAsync(Meter, rows.Select(r => MeterRow(r.Meter)), ct);
            await s.CommitAsync(ct);
        }
        catch
        {
            await s.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>Returns the meter numbers that already have a standard simulator message for the date.</summary>
    public async Task<HashSet<string>> MetersWithStandardMessageAsync(DateOnly date, CancellationToken ct = default)
    {
        await using var s = await this.Db.OpenAsync(ct);
        var rows = await s.QueryAsync<string>(
            "SELECT DISTINCT meter_no FROM hes.read_batch WHERE read_date = @d AND source_system = 'HES_SIM' AND batch_ref LIKE 'HS-%'",
            new { d = date },
            ct);
        return rows.ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Records the start of a simulator run in hes.sim_run.</summary>
    public async Task<long> StartRunAsync(string runType, string? scenario, int meterCount, int seed, double defectPercent, string? defectTypes, string startedBy, CancellationToken ct = default)
    {
        await using var s = await this.Db.OpenAsync(ct);
        return await s.InsertReturningIdAsync(
            "INSERT INTO hes.sim_run (run_type, scenario, meter_count, seed, defect_pct, defect_types, started_by) VALUES (@run_type, @scenario, @meter_count, @seed, @defect_pct, @defect_types, @started_by)",
            "id",
            new
            {
                run_type = runType,
                scenario,
                meter_count = meterCount,
                seed,
                defect_pct = Math.Round((decimal)defectPercent, 2),
                defect_types = defectTypes is { Length: > 300 } ? defectTypes[..300] : defectTypes,
                started_by = startedBy,
            },
            ct);
    }

    /// <summary>Updates the message count of a run and, when finished, its stop time.</summary>
    public async Task UpdateRunAsync(long runId, long messagesSent, DateTime? stoppedAtUtc, CancellationToken ct = default)
    {
        await using var s = await this.Db.OpenAsync(ct);
        await s.ExecuteAsync(
            "UPDATE hes.sim_run SET messages_sent = @n, stopped_at_utc = COALESCE(@stopped, stopped_at_utc) WHERE id = @id",
            new { n = messagesSent, stopped = stoppedAtUtc, id = runId },
            ct);
    }

    /// <summary>Marks NEW commands whose expiry has passed as EXPIRED. Returns the number of rows.</summary>
    public async Task<int> ExpireCommandsAsync(DateTime nowUtc, CancellationToken ct = default)
    {
        await using var s = await this.Db.OpenAsync(ct);
        return await s.ExecuteAsync(
            "UPDATE hes.command_request SET status = 'EXPIRED', executed_at_utc = @now, result_code = 'EXPIRED', result_text = 'Expired before the head-end executed it.' WHERE status = 'NEW' AND expires_at_utc IS NOT NULL AND expires_at_utc < @now",
            new { now = nowUtc },
            ct);
    }

    /// <summary>Releases commands this instance claimed but did not finish (after a restart).</summary>
    public async Task<int> ReleaseOwnClaimsAsync(string worker, CancellationToken ct = default)
    {
        await using var s = await this.Db.OpenAsync(ct);
        return await s.ExecuteAsync("UPDATE hes.command_request SET status = 'NEW', picked_by = NULL, picked_at_utc = NULL WHERE status = 'PICKED' AND picked_by = @w", new { w = worker }, ct);
    }

    /// <summary>Lists NEW commands, oldest first.</summary>
    public async Task<IReadOnlyList<CommandRow>> NewCommandsAsync(int limit, CancellationToken ct = default)
    {
        await using var s = await this.Db.OpenAsync(ct);
        var sql = s.Dialect.Page(SelectCommands + " WHERE status = 'NEW' ORDER BY requested_at_utc, id", "off", "lim");
        return await s.QueryAsync<CommandRow>(sql, new { off = 0, lim = limit }, ct);
    }

    /// <summary>Claims one NEW command (optimistic: only one claimer can move it to PICKED).</summary>
    public async Task<bool> ClaimCommandAsync(long id, string worker, DateTime nowUtc, CancellationToken ct = default)
    {
        await using var s = await this.Db.OpenAsync(ct);
        return await s.ExecuteAsync(
            "UPDATE hes.command_request SET status = 'PICKED', picked_by = @w, picked_at_utc = @now WHERE id = @id AND status = 'NEW'",
            new { w = worker, now = nowUtc, id },
            ct) == 1;
    }

    /// <summary>Writes the result of a command.</summary>
    public async Task CompleteCommandAsync(long id, string status, string resultCode, string resultText, string? resultBatchRef, DateTime nowUtc, CancellationToken ct = default)
    {
        await using var s = await this.Db.OpenAsync(ct);
        await s.ExecuteAsync(
            "UPDATE hes.command_request SET status = @status, executed_at_utc = @now, result_code = @code, result_text = @text, result_batch_ref = @batch WHERE id = @id",
            new { status, now = nowUtc, code = resultCode, text = resultText.Length > 1000 ? resultText[..1000] : resultText, batch = resultBatchRef, id },
            ct);
    }

    /// <summary>Lists the most recent commands.</summary>
    public async Task<IReadOnlyList<CommandRow>> RecentCommandsAsync(int limit, CancellationToken ct = default)
    {
        await using var s = await this.Db.OpenAsync(ct);
        var sql = s.Dialect.Page(SelectCommands + " ORDER BY requested_at_utc DESC, id DESC", "off", "lim");
        return await s.QueryAsync<CommandRow>(sql, new { off = 0, lim = limit }, ct);
    }

    /// <summary>Sets relay state and last contact of a meter.</summary>
    public async Task SetRelayAsync(string meterNo, string relayState, DateTime nowUtc, CancellationToken ct = default)
    {
        await using var s = await this.Db.OpenAsync(ct);
        await s.ExecuteAsync("UPDATE hes.meter SET relay_state = @state, last_contact_utc = @now WHERE meter_no = @m", new { state = relayState, now = nowUtc, m = meterNo }, ct);
    }

    /// <summary>Sets last contact of a meter.</summary>
    public async Task TouchMeterAsync(string meterNo, DateTime nowUtc, CancellationToken ct = default)
    {
        await using var s = await this.Db.OpenAsync(ct);
        await s.ExecuteAsync("UPDATE hes.meter SET last_contact_utc = @now WHERE meter_no = @m", new { now = nowUtc, m = meterNo }, ct);
    }

    /// <summary>Counts rows of the landing tables (for the status page and evidence).</summary>
    public async Task<IReadOnlyDictionary<string, long>> CountsAsync(CancellationToken ct = default)
    {
        await using var s = await this.Db.OpenAsync(ct);
        var result = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var t in new[] { "meter", "read_batch", "interval_read", "register_read", "device_event", "commissioning", "command_request", "sim_run" })
        {
            result[t] = await s.ScalarAsync<long>($"SELECT count(*) FROM hes.{t}", null, ct);
        }

        return result;
    }

    private const string SelectCommands = "SELECT id, command_ref, meter_no, command_type, requested_at_utc, expires_at_utc, status, result_code, result_text, result_batch_ref, executed_at_utc, corr_id FROM hes.command_request";

    private static object?[] MeterRow(SimMeter m) =>
    [
        m.MeterNo, m.SerialNo, m.ServiceType.ToString(), m.Manufacturer, m.Model, m.Firmware, m.CommAddress, m.IsElectricity ? "CONNECTED" : "NONE",
    ];

    private sealed record BatchId(long Id, string CorrId);
}

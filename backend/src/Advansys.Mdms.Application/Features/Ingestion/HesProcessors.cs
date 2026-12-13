using System.Globalization;
using Advansys.Data;
using Advansys.Mdms.Application.Features.MasterData;

namespace Advansys.Mdms.Application.Features.Ingestion;

/// <summary>Takes device events, commissioning notices and command results over from the hes landing area.</summary>
public sealed class HesProcessors(string worker)
{
    /// <summary>Claim spec for landing device events.</summary>
    public static ClaimSpec EventClaim { get; } = new("hes.device_event", ["id"], "status = 'NEW'", "received_at_utc, id", "PICKED", ["id"]);

    /// <summary>Claim spec for commissioning notices.</summary>
    public static ClaimSpec CommissioningClaim { get; } = new("hes.commissioning", ["id"], "status = 'NEW'", "received_at_utc, id", "PICKED", ["id"]);

    /// <summary>Copies one landing event to mdm.device_event (idempotent on event_ref).</summary>
    public async Task<string> ProcessEventAsync(DbSession s, long id, DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        var e = await s.QuerySingleOrDefaultAsync<EventRow>(
            "SELECT id, event_ref, meter_no, event_code, severity, occurred_at_utc, details, corr_id FROM hes.device_event WHERE id = @id", new { id }, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Event {id} not found.");
        var exists = await s.ScalarAsync<long?>("SELECT id FROM mdm.device_event WHERE event_ref = @r", new { r = e.EventRef }, ct).ConfigureAwait(false);
        string status;
        if (exists is not null)
        {
            status = "DUPLICATE";
        }
        else
        {
            var deviceId = await s.ScalarAsync<long?>("SELECT id FROM mdm.device WHERE meter_no = @m", new { m = e.MeterNo }, ct).ConfigureAwait(false);
            await s.ExecuteAsync(
                "INSERT INTO mdm.device_event (device_id, meter_no, hes_event_id, event_ref, event_code, severity, occurred_at_utc, received_at_utc, details, status, corr_id) VALUES (@dev, @m, @h, @r, @c, @sev, @occ, @now, @det, 'NEW', @corr)",
                new { dev = deviceId, m = e.MeterNo, h = e.Id, r = e.EventRef, c = e.EventCode, sev = e.Severity, occ = e.OccurredAtUtc, now, det = e.Details, corr = e.CorrId }, ct).ConfigureAwait(false);
            status = "PROCESSED";
        }

        await s.ExecuteAsync("UPDATE hes.device_event SET status = @st, processed_at_utc = @now WHERE id = @id", new { st = status, now, id }, ct).ConfigureAwait(false);
        await Log(s, e.MeterNo.StartsWith('W') ? "IF-02" : "IF-01", e.EventRef, e.CorrId, status == "DUPLICATE" ? "DUPLICATE" : "ACCEPTED", "device_event", e.MeterNo, $"{e.EventCode} {e.Severity}", worker, now, ct).ConfigureAwait(false);
        return status;
    }

    /// <summary>Creates a commissioned meter in stock (source HES) with its measuring components.</summary>
    public async Task<string> ProcessCommissioningAsync(DbSession s, long id, DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        var c = await s.QuerySingleOrDefaultAsync<CommissionRow>(
            "SELECT id, meter_no, serial_no, service_type, device_config_code, manufacturer, model, firmware, corr_id FROM hes.commissioning WHERE id = @id", new { id }, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Commissioning {id} not found.");
        var config = c.DeviceConfigCode ?? (c.ServiceType == "W" ? "WATER" : "ELEC-1P");
        var existing = await s.ScalarAsync<long?>("SELECT id FROM mdm.device WHERE meter_no = @m", new { m = c.MeterNo }, ct).ConfigureAwait(false);
        string status;
        string outcome;
        string? error = null;
        if (existing is not null)
        {
            status = "DUPLICATE";
            outcome = "DUPLICATE";
        }
        else
        {
            var input = new DeviceInput(c.MeterNo, c.SerialNo, config, c.Manufacturer, c.Model, c.Firmware);
            var errors = MasterDataStore.Validate(input).ToList();
            var serialTaken = await s.ScalarAsync<long?>("SELECT id FROM mdm.device WHERE serial_no = @sn", new { sn = c.SerialNo }, ct).ConfigureAwait(false);
            var configKnown = await s.ScalarAsync<long?>("SELECT id FROM mdm.device_config WHERE code = @c", new { c = config }, ct).ConfigureAwait(false);
            if (errors.Count > 0 || serialTaken is not null || configKnown is null)
            {
                status = "REJECTED";
                outcome = "REJECTED";
                error = errors.Count > 0 ? string.Join("; ", errors.Select(x => x.Message)) : serialTaken is not null ? "Serial number belongs to another meter." : $"Unknown configuration {config}.";
            }
            else
            {
                await MasterDataStore.UpsertAsync(s, input, "HES", worker, now, ct).ConfigureAwait(false);
                status = "PROCESSED";
                outcome = "ACCEPTED";
            }
        }

        await s.ExecuteAsync("UPDATE hes.commissioning SET status = @st, error_text = @e, processed_at_utc = @now WHERE id = @id", new { st = status, e = error, now, id }, ct).ConfigureAwait(false);
        await Log(s, c.ServiceType == "W" ? "IF-02" : "IF-01", c.MeterNo, c.CorrId, outcome, "device", c.MeterNo, error ?? "commissioned", worker, now, ct).ConfigureAwait(false);
        return status;
    }

    /// <summary>Writes approved commands to hes.command_request, collects results and expires stale commands. Returns rows changed.</summary>
    public async Task<int> SyncCommandsAsync(DbSession s, DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        var changed = 0;

        // Expire commands waiting for approval or dispatch beyond their expiry.
        changed += await s.ExecuteAsync(
            "UPDATE mdm.remote_command SET status = 'EXPIRED', completed_at_utc = @now, result_code = 'EXPIRED', result_text = 'Expired before execution', row_version = row_version + 1 WHERE status IN ('PENDING_APPROVAL', 'APPROVED') AND expires_at_utc <= @now",
            new { now }, ct).ConfigureAwait(false);

        // Dispatch approved commands.
        var approved = await s.QueryAsync<CommandRow>(
            "SELECT id, command_no, meter_no, command_type, expires_at_utc, corr_id FROM mdm.remote_command WHERE status = 'APPROVED'", null, ct).ConfigureAwait(false);
        foreach (var c in approved)
        {
            var exists = await s.ScalarAsync<long?>("SELECT id FROM hes.command_request WHERE command_ref = @r", new { r = c.CommandNo }, ct).ConfigureAwait(false);
            if (exists is null)
            {
                await s.ExecuteAsync(
                    "INSERT INTO hes.command_request (command_ref, mdm_command_id, meter_no, command_type, requested_at_utc, expires_at_utc, status, corr_id) VALUES (@r, @id, @m, @t, @now, @exp, 'NEW', @corr)",
                    new { r = c.CommandNo, id = c.Id, m = c.MeterNo, t = c.CommandType, now, exp = c.ExpiresAtUtc, corr = c.CorrId }, ct).ConfigureAwait(false);
            }

            await s.ExecuteAsync("UPDATE mdm.remote_command SET status = 'DISPATCHED', dispatched_at_utc = @now, row_version = row_version + 1 WHERE id = @id", new { now, id = c.Id }, ct).ConfigureAwait(false);
            await Log(s, c.MeterNo.StartsWith('W') ? "IF-02" : "IF-01", c.CommandNo, c.CorrId, "SENT", "remote_command", c.MeterNo, c.CommandType, worker, now, ct).ConfigureAwait(false);
            changed++;
        }

        // Collect results.
        var results = await s.QueryAsync<ResultRow>(
            "SELECT id, mdm_command_id, command_ref, meter_no, status, result_code, result_text, executed_at_utc, corr_id FROM hes.command_request WHERE status IN ('EXECUTED', 'FAILED', 'EXPIRED') AND result_taken = @f",
            new { f = false }, ct).ConfigureAwait(false);
        foreach (var r in results)
        {
            await s.ExecuteAsync(
                "UPDATE mdm.remote_command SET status = @st, completed_at_utc = @at, result_code = @rc, result_text = @rt, row_version = row_version + 1 WHERE id = @id AND status = 'DISPATCHED'",
                new { st = r.Status, at = r.ExecutedAtUtc ?? now, rc = r.ResultCode, rt = r.ResultText, id = r.MdmCommandId }, ct).ConfigureAwait(false);
            await s.ExecuteAsync("UPDATE hes.command_request SET result_taken = @t WHERE id = @id", new { t = true, id = r.Id }, ct).ConfigureAwait(false);
            await Log(s, r.MeterNo.StartsWith('W') ? "IF-02" : "IF-01", r.CommandRef, r.CorrId, r.Status == "EXECUTED" ? "DELIVERED" : "FAILED", "remote_command", r.MeterNo, $"{r.ResultCode} {r.ResultText}", worker, now, ct).ConfigureAwait(false);
            changed++;
        }

        return changed;
    }

    /// <summary>Releases claims older than the stale limit so another worker can take them (crash recovery).</summary>
    public static async Task<int> ReleaseStaleClaimsAsync(DbSession s, DateTime now, int staleMinutes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        var cutoff = now.AddMinutes(-staleMinutes);
        var n = 0;
        foreach (var table in new[] { "hes.read_batch", "hes.device_event", "hes.commissioning" })
        {
            n += await s.ExecuteAsync($"UPDATE {table} SET status = 'NEW', picked_by = NULL WHERE status = 'PICKED' AND picked_at_utc < @c", new { c = cutoff }, ct).ConfigureAwait(false);
        }

        n += await s.ExecuteAsync("UPDATE mdm.billing_outbox SET status = 'PENDING', picked_by = NULL WHERE status = 'SENDING' AND picked_at_utc < @c", new { c = cutoff }, ct).ConfigureAwait(false);
        n += await s.ExecuteAsync("UPDATE mdm.usage_request SET status = 'NEW', picked_by = NULL WHERE status = 'PICKED' AND picked_at_utc < @c", new { c = cutoff }, ct).ConfigureAwait(false);
        return n;
    }

    internal static Task<int> Log(DbSession s, string iface, string? reference, string? corr, string outcome, string entityType, string? entityRef, string? text, string actor, DateTime now, CancellationToken ct)
        => s.ExecuteAsync(
            "INSERT INTO mdm.interface_message (interface_code, message_ref, corr_id, direction, outcome, entity_type, entity_ref, error_text, actor, created_at_utc) VALUES (@i, @ref, @corr, @dir, @o, @et, @er, @t, @a, @now)",
            new { i = iface, @ref = reference, corr, dir = outcome is "SENT" or "DELIVERED" or "FAILED" or "DEAD" ? "O" : "I", o = outcome, et = entityType, er = entityRef, t = text is { Length: > 1000 } ? text[..1000] : text, a = actor, now },
            ct);

    private sealed record EventRow(long Id, string EventRef, string MeterNo, string EventCode, string Severity, DateTime OccurredAtUtc, string? Details, string? CorrId);

    private sealed record CommissionRow(long Id, string MeterNo, string SerialNo, string ServiceType, string? DeviceConfigCode, string Manufacturer, string Model, string? Firmware, string? CorrId);

    private sealed record CommandRow(long Id, string CommandNo, string MeterNo, string CommandType, DateTime ExpiresAtUtc, string? CorrId);

    private sealed record ResultRow(long Id, long MdmCommandId, string CommandRef, string MeterNo, string Status, string? ResultCode, string? ResultText, DateTime? ExecutedAtUtc, string? CorrId);

    /// <summary>Formats a long for messages.</summary>
    internal static string Str(long v) => v.ToString(CultureInfo.InvariantCulture);
}

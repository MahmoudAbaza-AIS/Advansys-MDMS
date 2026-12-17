using System.Globalization;
using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Features.Ingestion;
using Advansys.Mdms.Application.Messaging;
using Advansys.Mdms.Domain.Time;
using Advansys.Mdms.Domain.Vee;

namespace Advansys.Mdms.Application.Features.Measurements;

#pragma warning disable CS1591

// ---------- Ingestion monitor ----------
public sealed record ImdDto(long Id, long HesBatchId, DateOnly ReadDate, string BatchRef, string? CorrId, string SourceSystem, string MeterNo, string ChannelCode, long? McId, string UomCode, string Status, string? ErrorText, DateTime ReceivedAtUtc, DateTime? ProcessedAtUtc, int? RuleSetVersion, short? MeasurementVersion, short ReprocessCount);

[RequiresPermission(Perm.IngView)]
public sealed record ListImd : PageQuery, IQuery<Paged<ImdDto>>
{
    public string? Status { get; init; }

    public string? MeterNo { get; init; }

    public string? CorrId { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }
}

public sealed record LandingDto(long Id, DateOnly ReadDate, string BatchRef, string MeterNo, string SourceSystem, string Status, short AttemptCount, bool IsLate, bool IsResend, string CorrId, DateTime ReceivedAtUtc, DateTime? ProcessedAtUtc, string? ErrorText);

[RequiresPermission(Perm.IngView)]
public sealed record ListLanding : PageQuery, IQuery<Paged<LandingDto>>
{
    public string? Status { get; init; }

    public string? MeterNo { get; init; }
}

/// <summary>Processing backlog. <c>ImdInError</c> = messages with an open DEV, INST, UOM or CNT exception (prototype "IMD in error": needs reprocessing).</summary>
public sealed record BacklogDto(IReadOnlyList<StatusCount> Landing, IReadOnlyList<StatusCount> Events, IReadOnlyList<StatusCount> Commissioning, IReadOnlyList<StatusCount> Outbox, IReadOnlyList<StatusCount> UsageRequests, DateTime? OldestNewUtc, long ImdInError = 0);

public sealed record StatusCount(string Status, long Count);

[RequiresPermission(Perm.IngView)]
public sealed record GetBacklog : IQuery<BacklogDto>;

public sealed record LandingKey(long Id, DateOnly ReadDate);

public sealed record RawInterval(int Seq, decimal? Value);

/// <summary>Prototype IMD dialog: the record, its raw payload, the landing message, every processing of the same message and channel, and its exceptions.</summary>
public sealed record ImdDetail(ImdDto Imd, LandingDto? Landing, IReadOnlyList<RawInterval> Raw, decimal? RawRegister, IReadOnlyList<ImdDto> History, IReadOnlyList<DayExceptionDto> Exceptions);

[RequiresPermission(Perm.IngView)]
public sealed record GetImd(long Id, DateOnly ReadDate) : IQuery<ImdDetail>;

/// <summary>Today's inbound outcomes (local day) for IF-01 / IF-02 and the IMD in error (prototype live-feed counters).</summary>
public sealed record IngestionToday(IReadOnlyList<StatusCount> Outcomes, long ImdInError);

[RequiresPermission(Perm.IngView)]
public sealed record GetIngestionToday : IQuery<IngestionToday>;

/// <summary>Landing messages of a meter that still have an open DEV, INST, UOM or CNT exception (offered for reprocessing after an installation).</summary>
[RequiresPermission(Perm.IngView)]
public sealed record ListImdInError(string? MeterNo) : IQuery<IReadOnlyList<LandingKey>>;

[RequiresPermission(Perm.IngReprocess)]
public sealed record Reprocess(IReadOnlyList<LandingKey> Messages, string? Reason) : ICommand<int>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (this.Messages is null || this.Messages.Count == 0 || this.Messages.Count > 1000) { yield return new("messages", "invalid", "Select 1 to 1000 messages."); }
    }
}

// ---------- Measurements ----------
public sealed record MeasurementDayDto(long Id, long McId, string McCode, string MeterNo, string ChannelCode, string UomCode, string ChannelKind, DateOnly ReadDate, string Status, short VersionNo, decimal? TotalValue, short IntervalCount, short MissingCount, short EstimatedCount, short EditedCount, short RejectedCount, int? RuleSetVersion, bool IsRollover);

[RequiresPermission(Perm.MeasView)]
public sealed record SearchMeasurements : PageQuery, IQuery<Paged<MeasurementDayDto>>
{
    /// <summary>Gets E or W.</summary>
    public string? ServiceType { get; init; }

    /// <summary>Gets "primary" (E_AI / W_VOL), "register" (S channels), "all" (default) or a channel code.</summary>
    public string? Channel { get; init; }

    public string? MeterNo { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? Status { get; init; }
}

public sealed record IntervalDto(int Seq, DateTime StartUtc, DateTime StartLocal, decimal? Value, string Quality);

public sealed record ChangeDto(DateTime IntervalStartUtc, short VersionNo, string ChangeType, decimal? OldValue, decimal? NewValue, string? OldQuality, string? NewQuality, string? EstMethod, string? Reason, string ChangedBy, DateTime ChangedAtUtc);

public sealed record DayExceptionDto(long Id, string ExceptionNo, string RuleCode, string Severity, string Status, bool IsBlocking, string Message);

public sealed record RegisterDto(DateTime ReadAtUtc, decimal? Value, string Quality, short VersionNo, bool IsRollover, decimal? OriginalValue);

public sealed record MeasurementDetail(MeasurementDayDto Day, string TimeZone, int ExpectedIntervals, IReadOnlyList<IntervalDto> Intervals, RegisterDto? Register, IReadOnlyList<ChangeDto> History, IReadOnlyList<DayExceptionDto> Exceptions);

[RequiresPermission(Perm.MeasView)]
public sealed record GetMeasurement(long McId, DateOnly Date) : IQuery<MeasurementDetail>;

public sealed record DailyDto(DateOnly ReadDate, decimal? TotalValue, string Status, short MissingCount, short EstimatedCount, short EditedCount = 0, short RejectedCount = 0);

[RequiresPermission(Perm.MeasView)]
public sealed record GetDaily(long McId, DateOnly From, DateOnly To) : IQuery<IReadOnlyList<DailyDto>>;

public sealed record IntervalEdit(int Seq, decimal? Value);

/// <summary>Edits intervals of a day. <see cref="VersionNo"/> must equal the stored version (stale edits are refused).</summary>
[RequiresPermission(Perm.MeasEdit)]
public sealed record EditIntervals(long McId, DateOnly Date, short VersionNo, IReadOnlyList<IntervalEdit> Edits, string Reason) : ICommand<short>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (this.Edits is null || this.Edits.Count == 0) { yield return new("edits", "required", "At least one interval is required."); }
        if (string.IsNullOrWhiteSpace(this.Reason) || this.Reason.Length > 500) { yield return new("reason", "required", "A reason is required (max 500)."); }
        if (this.Edits?.Any(e => e.Value is < 0) == true) { yield return new("edits", "invalid", "Values cannot be negative."); }
    }
}

/// <summary>Estimates every missing, invalid or pending interval of a day. <see cref="Method"/> = INTERP, HIST or PROFILE (prototype method choice); null = automatic.</summary>
[RequiresPermission(Perm.MeasEdit)]
public sealed record EstimateIntervals(long McId, DateOnly Date, short VersionNo, string Reason, string? Method = null) : ICommand<short>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (string.IsNullOrWhiteSpace(this.Reason)) { yield return new("reason", "required", "A reason is required."); }
        if (this.Method is not null && Estimator.Normalize(this.Method) is null) { yield return new("method", "invalid", "Method must be INTERP, HIST or PROFILE."); }
    }
}

/// <summary>Accepts a held day as it is (prototype "Accept as is"): invalid flags on present values become V, the day is FINAL and its open exceptions are resolved. Refused while values are missing.</summary>
[RequiresPermission(Perm.MeasEdit)]
public sealed record AcceptDay(long McId, DateOnly Date, short VersionNo, string? Note) : ICommand<short>;

/// <summary>Rejects a day's data (prototype "Reject data"): every interval R, day REJECTED, open exceptions resolved. Not usable for billing.</summary>
[RequiresPermission(Perm.MeasEdit)]
public sealed record RejectDay(long McId, DateOnly Date, short VersionNo, string Reason) : ICommand<short>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (string.IsNullOrWhiteSpace(this.Reason) || this.Reason.Length > 500) { yield return new("reason", "required", "A reason is required (max 500)."); }
    }
}

#pragma warning restore CS1591

internal sealed class MeasurementHandlers(IUnitOfWork uow, ICurrentUser me, IAuditWriter audit, ISettings settings, TimeProvider clock) :
    IRequestHandler<ListImd, Paged<ImdDto>>,
    IRequestHandler<ListLanding, Paged<LandingDto>>,
    IRequestHandler<GetBacklog, BacklogDto>,
    IRequestHandler<Reprocess, int>,
    IRequestHandler<GetImd, ImdDetail>,
    IRequestHandler<GetIngestionToday, IngestionToday>,
    IRequestHandler<AcceptDay, short>,
    IRequestHandler<RejectDay, short>,
    IRequestHandler<ListImdInError, IReadOnlyList<LandingKey>>,
    IRequestHandler<SearchMeasurements, Paged<MeasurementDayDto>>,
    IRequestHandler<GetMeasurement, MeasurementDetail>,
    IRequestHandler<GetDaily, IReadOnlyList<DailyDto>>,
    IRequestHandler<EditIntervals, short>,
    IRequestHandler<EstimateIntervals, short>
{
    private const string DaySelect = "md.id, md.mc_id, mc.mc_code, dv.meter_no, mc.channel_code, mc.uom_code, md.channel_kind, md.read_date, md.status, md.version_no, md.total_value, md.interval_count, md.missing_count, md.estimated_count, md.edited_count, md.rejected_count, md.rule_set_version, md.is_rollover";
    private const string DayFrom = "FROM mdm.measurement_day md JOIN mdm.measuring_component mc ON mc.id = md.mc_id JOIN mdm.device dv ON dv.id = mc.device_id";

    public async Task<Paged<ImdDto>> Handle(ListImd request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var args = new Dictionary<string, object?> { ["st"] = TypedNull.Of(request.Status), ["m"] = TypedNull.Of(request.MeterNo), ["c"] = TypedNull.Of(request.CorrId), ["f"] = TypedNull.Of(request.From), ["t"] = TypedNull.Of(request.To), ["q"] = TypedNull.Of(request.Like) };
        return await Sql.PageAsync<ImdDto>(
            s,
            "id, hes_batch_id, read_date, batch_ref, corr_id, source_system, meter_no, channel_code, mc_id, uom_code, status, error_text, received_at_utc, processed_at_utc, rule_set_version, measurement_version, reprocess_count",
            "FROM mdm.imd WHERE (@st IS NULL OR status = @st) AND (@m IS NULL OR meter_no = @m) AND (@c IS NULL OR corr_id = @c) AND (@f IS NULL OR read_date >= @f) AND (@t IS NULL OR read_date <= @t) AND (@q IS NULL OR LOWER(batch_ref) LIKE @q OR LOWER(meter_no) LIKE @q)",
            "received_at_utc DESC, id DESC", args, request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Paged<LandingDto>> Handle(ListLanding request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var args = new Dictionary<string, object?> { ["st"] = TypedNull.Of(request.Status), ["m"] = TypedNull.Of(request.MeterNo), ["q"] = TypedNull.Of(request.Like) };
        return await Sql.PageAsync<LandingDto>(
            s,
            "id, read_date, batch_ref, meter_no, source_system, status, attempt_count, is_late, is_resend, corr_id, received_at_utc, processed_at_utc, error_text",
            "FROM hes.read_batch WHERE (@st IS NULL OR status = @st) AND (@m IS NULL OR meter_no = @m) AND (@q IS NULL OR LOWER(batch_ref) LIKE @q)",
            "received_at_utc DESC, id DESC", args, request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<BacklogDto> Handle(GetBacklog request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        Task<IReadOnlyList<StatusCount>> Count(string table) => s.QueryAsync<StatusCount>($"SELECT status, COUNT(*) AS count FROM {table} GROUP BY status ORDER BY status", null, cancellationToken);
        return new BacklogDto(
            await Count("hes.read_batch").ConfigureAwait(false),
            await Count("hes.device_event").ConfigureAwait(false),
            await Count("hes.commissioning").ConfigureAwait(false),
            await Count("mdm.billing_outbox").ConfigureAwait(false),
            await Count("mdm.usage_request").ConfigureAwait(false),
            await s.ScalarAsync<DateTime?>("SELECT MIN(received_at_utc) FROM hes.read_batch WHERE status = 'NEW'", null, cancellationToken).ConfigureAwait(false),
            await s.ScalarAsync<long>("SELECT COUNT(DISTINCT imd_id) FROM mdm.vee_exception WHERE rule_code IN ('DEV', 'INST', 'UOM', 'CNT') AND status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS')", null, cancellationToken).ConfigureAwait(false));
    }

    public async Task<IReadOnlyList<LandingKey>> Handle(ListImdInError request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QueryAsync<LandingKey>(
            "SELECT DISTINCT i.hes_batch_id AS id, i.read_date FROM mdm.vee_exception e JOIN mdm.imd i ON i.id = e.imd_id AND i.read_date = e.read_date " +
            s.Dialect.Page("WHERE (@m IS NULL OR e.meter_no = @m) AND e.rule_code IN ('DEV', 'INST', 'UOM', 'CNT') AND e.status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS') ORDER BY i.read_date, i.hes_batch_id", "o", "n"),
            new { m = TypedNull.Of(request.MeterNo), o = 0, n = 1000 }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ImdDetail> Handle(GetImd request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        const string cols = "id, hes_batch_id, read_date, batch_ref, corr_id, source_system, meter_no, channel_code, mc_id, uom_code, status, error_text, received_at_utc, processed_at_utc, rule_set_version, measurement_version, reprocess_count";
        var imd = await s.QuerySingleOrDefaultAsync<ImdDto>($"SELECT {cols} FROM mdm.imd WHERE id = @id AND read_date = @d", new { id = request.Id, d = request.ReadDate }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("IMD");
        var landing = await s.QuerySingleOrDefaultAsync<LandingDto>(
            "SELECT id, read_date, batch_ref, meter_no, source_system, status, attempt_count, is_late, is_resend, corr_id, received_at_utc, processed_at_utc, error_text FROM hes.read_batch WHERE id = @id AND read_date = @d",
            new { id = imd.HesBatchId, d = imd.ReadDate }, cancellationToken).ConfigureAwait(false);
        var raw = await s.QueryAsync<RawInterval>(
            "SELECT seq_no AS seq, value FROM hes.interval_read WHERE batch_id = @b AND read_date = @d AND channel_code = @ch ORDER BY seq_no",
            new { b = imd.HesBatchId, d = imd.ReadDate, ch = imd.ChannelCode }, cancellationToken).ConfigureAwait(false);
        var reg = raw.Count == 0
            ? await s.ScalarAsync<decimal?>("SELECT value FROM hes.register_read WHERE batch_id = @b AND read_date = @d AND channel_code = @ch", new { b = imd.HesBatchId, d = imd.ReadDate, ch = imd.ChannelCode }, cancellationToken).ConfigureAwait(false)
            : null;
        var history = await s.QueryAsync<ImdDto>(
            $"SELECT {cols} FROM mdm.imd WHERE read_date = @d AND meter_no = @m AND channel_code = @ch ORDER BY received_at_utc, id",
            new { d = imd.ReadDate, m = imd.MeterNo, ch = imd.ChannelCode }, cancellationToken).ConfigureAwait(false);
        var exceptions = await s.QueryAsync<DayExceptionDto>(
            "SELECT id, exception_no, rule_code, severity, status, is_blocking, message FROM mdm.vee_exception WHERE imd_id = @id AND read_date = @d ORDER BY id",
            new { id = imd.Id, d = imd.ReadDate }, cancellationToken).ConfigureAwait(false);
        return new ImdDetail(imd, landing, raw, reg, history, exceptions);
    }

    public async Task<IngestionToday> Handle(GetIngestionToday request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var cal = await this.CalendarAsync(cancellationToken).ConfigureAwait(false);
        var (start, _) = cal.DayBoundsUtc(cal.LocalDateOf(clock.GetUtcNow().UtcDateTime));
        var outcomes = await s.QueryAsync<StatusCount>(
            "SELECT outcome AS status, COUNT(*) AS count FROM mdm.interface_message WHERE interface_code IN ('IF-01', 'IF-02') AND direction = 'I' AND created_at_utc >= @s GROUP BY outcome ORDER BY outcome",
            new { s = start }, cancellationToken).ConfigureAwait(false);
        var inError = await s.ScalarAsync<long>(
            "SELECT COUNT(DISTINCT imd_id) FROM mdm.vee_exception WHERE rule_code IN ('DEV', 'INST', 'UOM', 'CNT') AND status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS')", null, cancellationToken).ConfigureAwait(false);
        return new IngestionToday(outcomes, inError);
    }

    public async Task<int> Handle(Reprocess request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var n = 0;
        foreach (var m in request.Messages)
        {
            n += await s.ExecuteAsync(
                "UPDATE hes.read_batch SET status = 'NEW', attempt_count = 0, picked_by = NULL, error_text = NULL WHERE id = @id AND read_date = @d AND status IN ('PROCESSED', 'ERROR', 'REJECTED')",
                new { id = m.Id, d = m.ReadDate }, cancellationToken).ConfigureAwait(false);
        }

        audit.Record("REPROCESS_REQUESTED", "read_batch", null, after: request);
        return n;
    }

    public async Task<Paged<MeasurementDayDto>> Handle(SearchMeasurements request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var channel = request.Channel switch
        {
            null or "" or "all" => string.Empty,
            "primary" => " AND mc.channel_code IN ('E_AI', 'W_VOL')",
            "register" => " AND mc.channel_kind = 'S'",
            _ => " AND mc.channel_code = @ch",
        };
        var args = new Dictionary<string, object?>
        {
            ["m"] = TypedNull.Of(request.MeterNo), ["f"] = TypedNull.Of(request.From), ["t"] = TypedNull.Of(request.To), ["st"] = TypedNull.Of(request.Status),
            ["q"] = TypedNull.Of(request.Like), ["svc"] = TypedNull.Of(request.ServiceType), ["ch"] = TypedNull.Of(request.Channel),
        };
        if (request.Status == "MISSING")
        {
            // Prototype "Missing": installed channel-days of the date for which nothing was received.
            var day = request.From ?? request.To ?? throw AppException.Invalid("from", "Choose a date to list missing data.");
            var cal = await this.CalendarAsync(cancellationToken).ConfigureAwait(false);
            var (start, end) = cal.DayBoundsUtc(day);
            args["d"] = TypedNull.Of(day);
            args["s0"] = TypedNull.Of(start);
            args["e0"] = TypedNull.Of(end);
            args["tr"] = TypedNull.Of(true);
            return await Sql.PageAsync<MeasurementDayDto>(
                s,
                "CAST(0 AS BIGINT) AS id, mc.id AS mc_id, mc.mc_code, dv.meter_no, mc.channel_code, mc.uom_code, mc.channel_kind, @d AS read_date, 'MISSING' AS status, CAST(0 AS SMALLINT) AS version_no, CAST(NULL AS DECIMAL(18,4)) AS total_value, " +
                "CAST(0 AS SMALLINT) AS interval_count, CAST(0 AS SMALLINT) AS missing_count, CAST(0 AS SMALLINT) AS estimated_count, CAST(0 AS SMALLINT) AS edited_count, CAST(0 AS SMALLINT) AS rejected_count, CAST(NULL AS INTEGER) AS rule_set_version, " + s.Dialect.BoolLiteral(false) + " AS is_rollover",
                "FROM mdm.install_event ie JOIN mdm.device dv ON dv.id = ie.device_id JOIN mdm.measuring_component mc ON mc.device_id = dv.id AND mc.is_active = @tr " +
                "WHERE ie.effective_from_utc < @e0 AND (ie.effective_to_utc IS NULL OR ie.effective_to_utc > @s0) AND NOT EXISTS (SELECT 1 FROM mdm.measurement_day md WHERE md.mc_id = mc.id AND md.read_date = @d) " +
                "AND (@m IS NULL OR dv.meter_no = @m) AND (@svc IS NULL OR dv.service_type = @svc) AND (@q IS NULL OR LOWER(mc.mc_code) LIKE @q)" + channel,
                "mc.mc_code", args, request, cancellationToken).ConfigureAwait(false);
        }

        return await Sql.PageAsync<MeasurementDayDto>(
            s, DaySelect,
            DayFrom + " WHERE (@m IS NULL OR dv.meter_no = @m) AND (@f IS NULL OR md.read_date >= @f) AND (@t IS NULL OR md.read_date <= @t) AND (@st IS NULL OR md.status = @st) AND (@q IS NULL OR LOWER(mc.mc_code) LIKE @q) AND (@svc IS NULL OR dv.service_type = @svc)" + channel,
            "md.read_date DESC, mc.mc_code", args, request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<MeasurementDetail> Handle(GetMeasurement request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var cal = await this.CalendarAsync(cancellationToken).ConfigureAwait(false);
        var day = await s.QuerySingleOrDefaultAsync<MeasurementDayDto>($"SELECT {DaySelect} {DayFrom} WHERE md.mc_id = @mc AND md.read_date = @d", new { mc = request.McId, d = request.Date }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Measurement day");
        var (from, to) = cal.DayBoundsUtc(request.Date);
        var minutes = await s.ScalarAsync<short?>("SELECT interval_minutes FROM mdm.measuring_component WHERE id = @id", new { id = request.McId }, cancellationToken).ConfigureAwait(false);
        var rows = await s.QueryAsync<ValueRow>("SELECT interval_start_utc, value, quality FROM mdm.interval_value WHERE mc_id = @mc AND interval_start_utc >= @f AND interval_start_utc < @t ORDER BY interval_start_utc", new { mc = request.McId, f = from, t = to }, cancellationToken).ConfigureAwait(false);
        var intervals = rows.Select(r => new IntervalDto(minutes is { } m ? (int)((r.IntervalStartUtc - from).TotalMinutes / m) + 1 : 0, r.IntervalStartUtc, TimeZoneInfo.ConvertTimeFromUtc(r.IntervalStartUtc, cal.Zone), r.Value, r.Quality)).ToList();
        var reg = await s.QuerySingleOrDefaultAsync<RegisterDto>("SELECT read_at_utc, value, quality, version_no, is_rollover, original_value FROM mdm.register_value WHERE mc_id = @mc AND read_date = @d", new { mc = request.McId, d = request.Date }, cancellationToken).ConfigureAwait(false);
        var history = await s.QueryAsync<ChangeDto>(
            "SELECT interval_start_utc, version_no, change_type, old_value, new_value, old_quality, new_quality, est_method, reason, changed_by, changed_at_utc FROM mdm.interval_change WHERE mc_id = @mc AND read_date = @d ORDER BY changed_at_utc, interval_start_utc",
            new { mc = request.McId, d = request.Date }, cancellationToken).ConfigureAwait(false);
        var exc = await s.QueryAsync<DayExceptionDto>("SELECT id, exception_no, rule_code, severity, status, is_blocking, message FROM mdm.vee_exception WHERE mc_id = @mc AND read_date = @d ORDER BY created_at_utc", new { mc = request.McId, d = request.Date }, cancellationToken).ConfigureAwait(false);
        return new MeasurementDetail(day, cal.Zone.Id, minutes is { } mm ? cal.IntervalCount(request.Date, mm) : 1, intervals, reg, history, exc);
    }

    public async Task<IReadOnlyList<DailyDto>> Handle(GetDaily request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QueryAsync<DailyDto>("SELECT read_date, total_value, status, missing_count, estimated_count, edited_count, rejected_count FROM mdm.measurement_day WHERE mc_id = @mc AND read_date >= @f AND read_date <= @t ORDER BY read_date", new { mc = request.McId, f = request.From, t = request.To }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<short> Handle(EditIntervals request, CancellationToken cancellationToken)
    {
        var edits = request.Edits.ToDictionary(e => e.Seq, e => e.Value);
        return await this.ChangeDayAsync(request.McId, request.Date, request.VersionNo, request.Reason, "EDIT", (values, quality, _) =>
        {
            foreach (var (seq, value) in edits)
            {
                if (seq < 1 || seq > values.Length)
                {
                    throw AppException.Invalid("edits", $"Interval {seq.ToString(CultureInfo.InvariantCulture)} is outside the day.");
                }

                values[seq - 1] = value;
                quality[seq - 1] = value is null ? Quality.Pending : Quality.Edited;
            }

            return null;
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<short> Handle(EstimateIntervals request, CancellationToken cancellationToken)
        => await this.ChangeDayAsync(request.McId, request.Date, request.VersionNo, request.Reason, "ESTIMATE", (values, quality, history) =>
        {
            var usable = values.Select((v, i) => v is not null && quality[i] is Quality.Valid or Quality.Edited or Quality.Estimated).ToArray();
            var chosen = Estimator.Normalize(request.Method);
            var (filled, method) = chosen is null ? Estimator.Fill(values, usable, history) : (Estimator.Fill(values, usable, history, chosen, 4), chosen);
            for (var i = 0; i < values.Length; i++)
            {
                if (!usable[i] && filled[i] is not null)
                {
                    values[i] = filled[i];
                    quality[i] = Quality.Estimated;
                }
            }

            return method;
        }, cancellationToken).ConfigureAwait(false);

    public async Task<short> Handle(AcceptDay request, CancellationToken cancellationToken)
        => await this.ChangeDayAsync(request.McId, request.Date, request.VersionNo, string.IsNullOrWhiteSpace(request.Note) ? "Accepted as is" : "Accepted as is: " + request.Note.Trim(), "ACCEPT", (values, quality, _) =>
        {
            var missing = values.Count(v => v is null);
            if (missing > 0)
            {
                throw AppException.Conflict("still_missing", $"Cannot accept: {missing} interval(s) have no value. Estimate or edit them first.");
            }

            for (var i = 0; i < values.Length; i++)
            {
                if (quality[i] is Quality.Rejected or Quality.Pending)
                {
                    quality[i] = Quality.Valid;
                }
            }

            return null;
        }, cancellationToken, forceStatus: "FINAL", allowNoChange: true, resolution: "ACCEPTED").ConfigureAwait(false);

    public async Task<short> Handle(RejectDay request, CancellationToken cancellationToken)
        => await this.ChangeDayAsync(request.McId, request.Date, request.VersionNo, "Rejected: " + request.Reason.Trim(), "REJECT", (_, quality, _) =>
        {
            Array.Fill(quality, Quality.Rejected);
            return null;
        }, cancellationToken, forceStatus: "REJECTED", allowNoChange: true, resolution: "REJECTED").ConfigureAwait(false);

    /// <summary>
    /// Applies a change to a stored interval day: new version, change history, refreshed totals; FINAL when nothing is missing and no blocking
    /// exception is open. <paramref name="forceStatus"/> (accept / reject) sets the status and resolves the day's open exceptions with <paramref name="resolution"/>.
    /// </summary>
    private async Task<short> ChangeDayAsync(long mcId, DateOnly date, short expectedVersion, string reason, string changeType, Func<decimal?[], string[], ChannelHistory, string?> apply, CancellationToken ct, string? forceStatus = null, bool allowNoChange = false, string? resolution = null)
    {
        var s = await uow.SessionAsync(ct).ConfigureAwait(false);
        var cal = await this.CalendarAsync(ct).ConfigureAwait(false);
        var now = clock.GetUtcNow().UtcDateTime;
        var day = await s.QuerySingleOrDefaultAsync<DayHead>("SELECT id, version_no, status, channel_kind FROM mdm.measurement_day WHERE mc_id = @mc AND read_date = @d", new { mc = mcId, d = date }, ct).ConfigureAwait(false)
            ?? throw AppException.NotFound("Measurement day");
        if (day.ChannelKind != "I")
        {
            throw AppException.Conflict("not_interval", "Only interval channels can be edited here.");
        }

        if (day.VersionNo != expectedVersion)
        {
            throw AppException.Concurrency();
        }

        var minutes = await s.ScalarAsync<short>("SELECT interval_minutes FROM mdm.measuring_component WHERE id = @id", new { id = mcId }, ct).ConfigureAwait(false);
        var (from, to) = cal.DayBoundsUtc(date);
        var n = cal.IntervalCount(date, minutes);
        var stored = (await s.QueryAsync<ValueRow>("SELECT interval_start_utc, value, quality FROM mdm.interval_value WHERE mc_id = @mc AND interval_start_utc >= @f AND interval_start_utc < @t", new { mc = mcId, f = from, t = to }, ct).ConfigureAwait(false))
            .ToDictionary(r => r.IntervalStartUtc);
        var values = new decimal?[n];
        var quality = new string[n];
        for (var i = 0; i < n; i++)
        {
            var at = from.AddMinutes(i * minutes);
            values[i] = stored.TryGetValue(at, out var r) ? r.Value : null;
            quality[i] = stored.TryGetValue(at, out var q) ? q.Quality : Quality.Pending;
        }

        var oldValues = (decimal?[])values.Clone();
        var oldQuality = (string[])quality.Clone();
        var history = await IngestionProcessor.HistoryAsync(s, mcId, date, cal, minutes, n, ct).ConfigureAwait(false);
        var method = apply(values, quality, history);
        var version = (short)(day.VersionNo + 1);
        var changed = 0;
        for (var i = 0; i < n; i++)
        {
            if (values[i] == oldValues[i] && quality[i] == oldQuality[i])
            {
                continue;
            }

            var at = from.AddMinutes(i * minutes);
            if (stored.ContainsKey(at))
            {
                await s.ExecuteAsync("UPDATE mdm.interval_value SET value = @v, quality = @q WHERE mc_id = @mc AND interval_start_utc = @t", new { v = values[i], q = quality[i], mc = mcId, t = at }, ct).ConfigureAwait(false);
            }
            else
            {
                await s.ExecuteAsync("INSERT INTO mdm.interval_value (mc_id, interval_start_utc, value, quality) VALUES (@mc, @t, @v, @q)", new { mc = mcId, t = at, v = values[i], q = quality[i] }, ct).ConfigureAwait(false);
            }

            await s.ExecuteAsync(
                "INSERT INTO mdm.interval_change (mc_id, interval_start_utc, read_date, version_no, change_type, old_value, new_value, old_quality, new_quality, est_method, reason, changed_by, changed_at_utc, corr_id) VALUES (@mc, @t, @d, @v, @ct, @ov, @nv, @oq, @nq, @em, @r, @by, @now, @corr)",
                new { mc = mcId, t = at, d = date, v = version, ct = changeType, ov = oldValues[i], nv = values[i], oq = oldQuality[i], nq = quality[i], em = method, r = reason, by = me.Username, now, corr = me.CorrelationId }, ct).ConfigureAwait(false);
            changed++;
        }

        if (changed == 0 && !allowNoChange)
        {
            throw AppException.Conflict("no_change", "Nothing to change.");
        }

        var missing = Enumerable.Range(0, n).Count(i => values[i] is null || quality[i] is Quality.Pending or Quality.Rejected);
        var blocking = await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.vee_exception WHERE mc_id = @mc AND read_date = @d AND is_blocking = @t AND status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS') AND rule_code <> 'MISS'", new { mc = mcId, d = date, t = true }, ct).ConfigureAwait(false);
        var status = forceStatus ?? (missing == 0 && blocking == 0 ? "FINAL" : "PENDING");
        var usable = Enumerable.Range(0, n).Where(i => values[i] is not null && quality[i] is not (Quality.Pending or Quality.Rejected)).ToList();
        var rows = await s.ExecuteAsync(
            "UPDATE mdm.measurement_day SET version_no = @v, status = @st, total_value = @tot, missing_count = @miss, estimated_count = @est, edited_count = @ed, rejected_count = @rej, est_method = COALESCE(@em, est_method), finalized_at_utc = @fin, updated_at_utc = @now, updated_by = @by WHERE mc_id = @mc AND read_date = @d AND version_no = @old",
            new
            {
                v = version, st = status, tot = usable.Count > 0 ? usable.Sum(i => values[i]!.Value) : (decimal?)null, miss = (short)missing, est = (short)quality.Count(q => q == Quality.Estimated), ed = (short)quality.Count(q => q == Quality.Edited),
                rej = (short)quality.Count(q => q == Quality.Rejected), em = method, fin = status == "FINAL" ? now : (DateTime?)null, now, by = me.Username, mc = mcId, d = date, old = day.VersionNo,
            },
            ct).ConfigureAwait(false);
        if (rows == 0)
        {
            throw AppException.Concurrency();
        }

        if (resolution is not null)
        {
            var open = await s.QueryAsync<OpenExceptionRow>(
                "SELECT id, status FROM mdm.vee_exception WHERE mc_id = @mc AND read_date = @d AND status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS')", new { mc = mcId, d = date }, ct).ConfigureAwait(false);
            foreach (var e in open)
            {
                await s.ExecuteAsync(
                    "UPDATE mdm.vee_exception SET status = 'RESOLVED', resolution_code = @rc, resolution_note = @note, resolved_at_utc = @now, is_blocking = @f, updated_at_utc = @now, updated_by = @by, row_version = row_version + 1 WHERE id = @id",
                    new { rc = resolution, note = reason, now, f = false, by = me.Username, id = e.Id }, ct).ConfigureAwait(false);
                await s.ExecuteAsync(
                    "INSERT INTO mdm.exception_history (exception_id, action, from_status, to_status, note, user_id, username, at_utc) VALUES (@id, @a, @from, 'RESOLVED', @note, @uid, @u, @now)",
                    new { id = e.Id, a = "RESOLVE:" + resolution, from = e.Status, note = reason, uid = me.UserId, u = me.Username, now }, ct).ConfigureAwait(false);
            }
        }

        var action = changeType switch { "EDIT" => "MEASUREMENT_EDITED", "ACCEPT" => "MEASUREMENT_ACCEPTED", "REJECT" => "MEASUREMENT_REJECTED", _ => "MEASUREMENT_ESTIMATED" };
        audit.Record(action, "measurement_day", day.Id.ToString(CultureInfo.InvariantCulture), new { version = day.VersionNo, day.Status }, new { version, status, changed, reason, mcId, date });
        return version;
    }

    internal static async Task<ChannelHistory> HistoryAsync(DbSession s, long mcId, DateOnly date, CancellationToken ct)
    {
        var rows = await s.QueryAsync<HistRow>(
            "SELECT total_value, interval_count, missing_count FROM mdm.measurement_day WHERE mc_id = @mc AND read_date >= @f AND read_date < @d AND status = 'FINAL' AND total_value IS NOT NULL",
            new { mc = mcId, f = date.AddDays(-7), d = date }, ct).ConfigureAwait(false);
        var count = rows.Sum(r => r.IntervalCount - r.MissingCount);
        return rows.Count == 0 || count == 0 ? ChannelHistory.None : new ChannelHistory(rows.Sum(r => r.TotalValue ?? 0) / count, rows.Sum(r => r.TotalValue ?? 0) / rows.Count, null);
    }

    private async Task<LocalCalendar> CalendarAsync(CancellationToken ct)
        => LocalCalendar.ForId(await settings.GetAsync("display.time_zone", LocalCalendar.DefaultTimeZoneId, ct).ConfigureAwait(false));

    private sealed record ValueRow(DateTime IntervalStartUtc, decimal? Value, string Quality);

    private sealed record DayHead(long Id, short VersionNo, string Status, string ChannelKind);

    private sealed record HistRow(decimal? TotalValue, short IntervalCount, short MissingCount);

    private sealed record OpenExceptionRow(long Id, string Status);
}

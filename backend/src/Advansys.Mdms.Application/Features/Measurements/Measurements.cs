using System.Globalization;
using Advansys.Data;
using Advansys.Mdms.Application.Common;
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

public sealed record BacklogDto(IReadOnlyList<StatusCount> Landing, IReadOnlyList<StatusCount> Events, IReadOnlyList<StatusCount> Commissioning, IReadOnlyList<StatusCount> Outbox, IReadOnlyList<StatusCount> UsageRequests, DateTime? OldestNewUtc);

public sealed record StatusCount(string Status, long Count);

[RequiresPermission(Perm.IngView)]
public sealed record GetBacklog : IQuery<BacklogDto>;

public sealed record LandingKey(long Id, DateOnly ReadDate);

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

public sealed record DailyDto(DateOnly ReadDate, decimal? TotalValue, string Status, short MissingCount, short EstimatedCount);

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

/// <summary>Estimates every missing, invalid or pending interval of a day (interpolation/profile/history).</summary>
[RequiresPermission(Perm.MeasEdit)]
public sealed record EstimateIntervals(long McId, DateOnly Date, short VersionNo, string Reason) : ICommand<short>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (string.IsNullOrWhiteSpace(this.Reason)) { yield return new("reason", "required", "A reason is required."); }
    }
}

#pragma warning restore CS1591

internal sealed class MeasurementHandlers(IUnitOfWork uow, ICurrentUser me, IAuditWriter audit, ISettings settings, TimeProvider clock) :
    IRequestHandler<ListImd, Paged<ImdDto>>,
    IRequestHandler<ListLanding, Paged<LandingDto>>,
    IRequestHandler<GetBacklog, BacklogDto>,
    IRequestHandler<Reprocess, int>,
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
            await s.ScalarAsync<DateTime?>("SELECT MIN(received_at_utc) FROM hes.read_batch WHERE status = 'NEW'", null, cancellationToken).ConfigureAwait(false));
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
        var args = new Dictionary<string, object?> { ["m"] = TypedNull.Of(request.MeterNo), ["f"] = TypedNull.Of(request.From), ["t"] = TypedNull.Of(request.To), ["st"] = TypedNull.Of(request.Status), ["q"] = TypedNull.Of(request.Like) };
        return await Sql.PageAsync<MeasurementDayDto>(
            s, DaySelect,
            DayFrom + " WHERE (@m IS NULL OR dv.meter_no = @m) AND (@f IS NULL OR md.read_date >= @f) AND (@t IS NULL OR md.read_date <= @t) AND (@st IS NULL OR md.status = @st) AND (@q IS NULL OR LOWER(mc.mc_code) LIKE @q)",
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
        return await s.QueryAsync<DailyDto>("SELECT read_date, total_value, status, missing_count, estimated_count FROM mdm.measurement_day WHERE mc_id = @mc AND read_date >= @f AND read_date <= @t ORDER BY read_date", new { mc = request.McId, f = request.From, t = request.To }, cancellationToken).ConfigureAwait(false);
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
            var (filled, method) = Estimator.Fill(values, usable, history);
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

    /// <summary>Applies a change to a stored interval day: new version, change history, refreshed totals; FINAL when nothing is missing and no blocking exception is open.</summary>
    private async Task<short> ChangeDayAsync(long mcId, DateOnly date, short expectedVersion, string reason, string changeType, Func<decimal?[], string[], ChannelHistory, string?> apply, CancellationToken ct)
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
        var history = await HistoryAsync(s, mcId, date, ct).ConfigureAwait(false);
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

        if (changed == 0)
        {
            throw AppException.Conflict("no_change", "Nothing to change.");
        }

        var missing = Enumerable.Range(0, n).Count(i => values[i] is null || quality[i] is Quality.Pending or Quality.Rejected);
        var blocking = await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.vee_exception WHERE mc_id = @mc AND read_date = @d AND is_blocking = @t AND status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS') AND rule_code <> 'MISS'", new { mc = mcId, d = date, t = true }, ct).ConfigureAwait(false);
        var status = missing == 0 && blocking == 0 ? "FINAL" : "PENDING";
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

        audit.Record(changeType == "EDIT" ? "MEASUREMENT_EDITED" : "MEASUREMENT_ESTIMATED", "measurement_day", day.Id.ToString(CultureInfo.InvariantCulture), new { version = day.VersionNo, day.Status }, new { version, status, changed, reason, mcId, date });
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
}

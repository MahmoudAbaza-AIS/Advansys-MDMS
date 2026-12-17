using System.Globalization;
using System.Text.Json;
using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Features.Ingestion;
using Advansys.Mdms.Application.Features.Measurements;
using Advansys.Mdms.Application.Messaging;
using Advansys.Mdms.Domain.Time;
using Advansys.Mdms.Domain.Vee;

namespace Advansys.Mdms.Application.Features.Vee;

#pragma warning disable CS1591

public sealed record RuleSetDto(long Id, int VersionNo, string Status, string? ChangeReason, string CreatedBy, DateTime CreatedAtUtc, DateTime? ActivatedAtUtc, string? ActivatedBy, int RowVersion);

public sealed record RuleDto(long Id, string RuleCode, string Name, string? Description, short SequenceNo, string ServiceType, string ChannelKind, string Severity, bool IsEnabled, bool IsLocked, bool StopsChain, string? Params);

[RequiresPermission(Perm.VeeView)]
public sealed record ListRuleSets : IQuery<IReadOnlyList<RuleSetDto>>;

[RequiresPermission(Perm.VeeView)]
public sealed record GetRules(long RuleSetId) : IQuery<IReadOnlyList<RuleDto>>;

[RequiresPermission(Perm.VeeConfig)]
public sealed record CreateRuleDraft(string Reason) : ICommand<long>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (string.IsNullOrWhiteSpace(this.Reason)) { yield return new("reason", "required", "Say why the rules change."); }
    }
}

public sealed record RuleUpdate(string RuleCode, short SequenceNo, string Severity, bool IsEnabled, bool StopsChain, string? Params);

[RequiresPermission(Perm.VeeConfig)]
public sealed record UpdateRules(long RuleSetId, int RowVersion, IReadOnlyList<RuleUpdate> Rules) : ICommand<int>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        foreach (var r in this.Rules ?? [])
        {
            if (r.Severity is not ("ERROR" or "WARNING")) { yield return new($"rules[{r.RuleCode}].severity", "invalid", "Severity must be ERROR or WARNING."); }
            string? error = null;
            string? method = null;
            try { VeeRule.ParseParameters(r.Params); VeeRule.ParseTextParameters(r.Params).TryGetValue("method", out method); }
            catch (Exception ex) when (ex is JsonException or FormatException) { error = ex.Message; }
            if (error is not null) { yield return new($"rules[{r.RuleCode}].params", "invalid_json", "Parameters must be a JSON object: " + error); }
            else if (method is not null && Estimator.Normalize(method) is null) { yield return new($"rules[{r.RuleCode}].params.method", "invalid", "Estimation method must be INTERP, HIST or PROFILE."); }
        }
    }
}

[RequiresPermission(Perm.VeeConfig)]
public sealed record ActivateRuleSet(long RuleSetId, int RowVersion) : ICommand<int>;

[RequiresPermission(Perm.VeeConfig)]
public sealed record DeleteRuleDraft(long RuleSetId) : ICommand<bool>;

public sealed record TrialStep(string RuleCode, string Severity, bool Blocking, string Message, string? Detail);

public sealed record TrialChannel(string ChannelCode, string Outcome, decimal? Total, int Estimated, int Rejected, int Missing, IReadOnlyList<TrialStep> Findings, IReadOnlyList<IntervalDto> Intervals, IReadOnlyList<VeeTraceStep>? Trace = null, string? EstimationMethod = null);

public sealed record TrialResult(int RuleSetVersion, string MeterNo, DateOnly Date, long? LandingId, IReadOnlyList<TrialChannel> Channels, bool Persisted);

/// <summary>Applies a rule set to a stored day as it was received (latest landing message). Nothing is saved.</summary>
[RequiresPermission(Perm.VeeView)]
public sealed record TestRules(long RuleSetId, string MeterNo, DateOnly Date, string? Scenario = null) : IQuery<TrialResult>
{
    /// <summary>Synthetic defect scenarios (prototype "test the rule set on a meter + scenario"); null = the landing message of that day.</summary>
    public static readonly IReadOnlyList<string> Scenarios = ["normal", "spike", "gap", "longgap", "negative", "zero", "uom", "count"];
}

// ---------- Exceptions ----------
public sealed record ExceptionDto(long Id, string ExceptionNo, string RuleCode, string Severity, string Status, bool IsBlocking, string MeterNo, long? McId, DateOnly ReadDate, string Message, string? Detail, string? AssignedTo, int? RuleSetVersion, string? ResolutionCode, DateTime CreatedAtUtc, DateTime? ResolvedAtUtc, int RowVersion, long? ImdId = null, string? ServiceType = null, string? SpNo = null, string? RuleName = null, string? RuleDescription = null, string? ResolutionNote = null);

public sealed record ExceptionHistoryDto(string Action, string? FromStatus, string? ToStatus, string? Note, string Username, DateTime AtUtc);

public sealed record ExceptionDetail(ExceptionDto Exception, IReadOnlyList<ExceptionHistoryDto> History);

[RequiresPermission(Perm.ExcView)]
public sealed record ListExceptions : PageQuery, IQuery<Paged<ExceptionDto>>
{
    public string? Status { get; init; }

    public string? Severity { get; init; }

    public string? RuleCode { get; init; }

    public string? MeterNo { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public bool? OpenOnly { get; init; }

    /// <summary>Gets E or W (service of the meter).</summary>
    public string? ServiceType { get; init; }

    /// <summary>Gets a user name, or "me" for the caller (prototype "Assigned to me").</summary>
    public string? AssignedTo { get; init; }
}

public sealed record ExceptionSummary(IReadOnlyList<StatusCount> ByStatus, IReadOnlyList<StatusCount> OpenByRule, long OpenBlocking);

[RequiresPermission(Perm.ExcView)]
public sealed record GetExceptionSummary : IQuery<ExceptionSummary>;

[RequiresPermission(Perm.ExcView)]
public sealed record GetExceptionDetail(long Id) : IQuery<ExceptionDetail>;

/// <summary>Works an exception. Actions: START, COMMENT, RESOLVE (with Resolution ESTIMATED/EDITED/ACCEPTED/NO_ACTION), WAIVE, CLOSE, REOPEN.</summary>
[RequiresPermission(Perm.ExcWork)]
public sealed record ExceptionAction(long Id, int RowVersion, string Action, string? Resolution, string? Note) : ICommand<string>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (this.Action is not ("START" or "COMMENT" or "RESOLVE" or "WAIVE" or "CLOSE" or "REOPEN")) { yield return new("action", "invalid", "Unknown action."); }
        if (this.Action == "RESOLVE" && this.Resolution is not ("ESTIMATED" or "EDITED" or "ACCEPTED" or "NO_ACTION" or "REJECTED" or "REPROCESSED" or "REJECTED_AT_SOURCE")) { yield return new("resolution", "invalid", "Choose a resolution."); }
        if (this.Action == "RESOLVE" && this.Resolution is "REJECTED" or "REJECTED_AT_SOURCE" && string.IsNullOrWhiteSpace(this.Note)) { yield return new("note", "required", "A reason is required."); }
        if (this.Action is "COMMENT" or "WAIVE" && string.IsNullOrWhiteSpace(this.Note)) { yield return new("note", "required", "A note is required."); }
    }
}

[RequiresPermission(Perm.ExcAssign)]
public sealed record AssignExceptions(IReadOnlyList<long> Ids, string Username) : ICommand<int>;

public sealed record AssigneeDto(string Username, string DisplayName);

/// <summary>Active users whose roles grant exc.work (assignment list of the exception queue).</summary>
[RequiresPermission(Perm.ExcView)]
public sealed record ListAssignees : IQuery<IReadOnlyList<AssigneeDto>>;

#pragma warning restore CS1591

internal sealed class VeeHandlers(IUnitOfWork uow, ICurrentUser me, IAuditWriter audit, ISettings settings, IMediator mediator, TimeProvider clock) :
    IRequestHandler<ListRuleSets, IReadOnlyList<RuleSetDto>>,
    IRequestHandler<GetRules, IReadOnlyList<RuleDto>>,
    IRequestHandler<CreateRuleDraft, long>,
    IRequestHandler<UpdateRules, int>,
    IRequestHandler<ActivateRuleSet, int>,
    IRequestHandler<DeleteRuleDraft, bool>,
    IRequestHandler<TestRules, TrialResult>,
    IRequestHandler<ListExceptions, Paged<ExceptionDto>>,
    IRequestHandler<GetExceptionSummary, ExceptionSummary>,
    IRequestHandler<GetExceptionDetail, ExceptionDetail>,
    IRequestHandler<ExceptionAction, string>,
    IRequestHandler<AssignExceptions, int>,
    IRequestHandler<ListAssignees, IReadOnlyList<AssigneeDto>>
{
    private const string RuleCols = "id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params";
    private const string ExcSelect = "e.id, e.exception_no, e.rule_code, e.severity, e.status, e.is_blocking, e.meter_no, e.mc_id, e.read_date, e.message, e.detail, u.username AS assigned_to, e.rule_set_version, e.resolution_code, e.created_at_utc, e.resolved_at_utc, e.row_version, " +
        "e.imd_id, dv.service_type, sp.sp_no, r.name AS rule_name, r.description AS rule_description, e.resolution_note";
    private const string ExcFrom = "FROM mdm.vee_exception e LEFT JOIN mdm.app_user u ON u.id = e.assigned_to_user_id LEFT JOIN mdm.device dv ON dv.id = e.device_id LEFT JOIN mdm.service_point sp ON sp.id = e.service_point_id " +
        "LEFT JOIN mdm.vee_rule_set rs ON rs.version_no = e.rule_set_version LEFT JOIN mdm.vee_rule r ON r.rule_set_id = rs.id AND r.rule_code = e.rule_code";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<RuleSetDto>> Handle(ListRuleSets request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QueryAsync<RuleSetDto>("SELECT id, version_no, status, change_reason, created_by, created_at_utc, activated_at_utc, activated_by, row_version FROM mdm.vee_rule_set ORDER BY version_no DESC", null, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<RuleDto>> Handle(GetRules request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QueryAsync<RuleDto>($"SELECT {RuleCols} FROM mdm.vee_rule WHERE rule_set_id = @id ORDER BY sequence_no", new { id = request.RuleSetId }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<long> Handle(CreateRuleDraft request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        if (await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.vee_rule_set WHERE status = 'DRAFT'", null, cancellationToken).ConfigureAwait(false) > 0)
        {
            throw AppException.Conflict("draft_exists", "A draft already exists. Finish or delete it first.");
        }

        var active = await s.QuerySingleOrDefaultAsync<RuleSetDto>("SELECT id, version_no, status, change_reason, created_by, created_at_utc, activated_at_utc, activated_by, row_version FROM mdm.vee_rule_set WHERE status = 'ACTIVE'", null, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.Conflict("no_active", "No active rule set to copy.");
        var version = await s.ScalarAsync<int>("SELECT MAX(version_no) FROM mdm.vee_rule_set", null, cancellationToken).ConfigureAwait(false) + 1;
        var id = await s.InsertReturningIdAsync("INSERT INTO mdm.vee_rule_set (version_no, status, change_reason, created_by, created_at_utc) VALUES (@v, 'DRAFT', @r, @by, @now)", "id", new { v = version, r = request.Reason, by = me.Username, now = this.Now }, cancellationToken).ConfigureAwait(false);
        await s.ExecuteAsync(
            "INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params) " +
            "SELECT @id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params FROM mdm.vee_rule WHERE rule_set_id = @a",
            new { id, a = active.Id }, cancellationToken).ConfigureAwait(false);
        audit.Record("VEE_DRAFT_CREATED", "vee_rule_set", id.ToString(CultureInfo.InvariantCulture), new { from = active.VersionNo }, new { version, request.Reason });
        return id;
    }

    public async Task<int> Handle(UpdateRules request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var set = await DraftAsync(s, request.RuleSetId, request.RowVersion, cancellationToken).ConfigureAwait(false);
        var current = await s.QueryAsync<RuleDto>($"SELECT {RuleCols} FROM mdm.vee_rule WHERE rule_set_id = @id", new { id = set.Id }, cancellationToken).ConfigureAwait(false);
        var n = 0;
        foreach (var u in request.Rules)
        {
            var c = current.FirstOrDefault(r => r.RuleCode == u.RuleCode) ?? throw AppException.Invalid("rules", $"Unknown rule {u.RuleCode}.");
            if (c.IsLocked && !u.IsEnabled)
            {
                throw AppException.Conflict("rule_locked", $"Rule {u.RuleCode} is locked and cannot be switched off.");
            }

            var json = string.IsNullOrWhiteSpace(u.Params) ? "{}" : JsonSerializer.Serialize(JsonDocument.Parse(u.Params).RootElement);
            n += await s.ExecuteAsync(
                "UPDATE mdm.vee_rule SET sequence_no = @seq, severity = @sev, is_enabled = @en, stops_chain = @stop, params = @p WHERE rule_set_id = @id AND rule_code = @code",
                new { seq = u.SequenceNo, sev = u.Severity, en = u.IsEnabled, stop = u.StopsChain, p = new SqlJson(json), id = set.Id, code = u.RuleCode }, cancellationToken).ConfigureAwait(false);
        }

        await s.ExecuteAsync("UPDATE mdm.vee_rule_set SET row_version = row_version + 1 WHERE id = @id", new { id = set.Id }, cancellationToken).ConfigureAwait(false);
        audit.Record("VEE_DRAFT_UPDATED", "vee_rule_set", set.Id.ToString(CultureInfo.InvariantCulture), current, request.Rules);
        return set.RowVersion + 1;
    }

    public async Task<int> Handle(ActivateRuleSet request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var set = await DraftAsync(s, request.RuleSetId, request.RowVersion, cancellationToken).ConfigureAwait(false);
        await s.ExecuteAsync("UPDATE mdm.vee_rule_set SET status = 'RETIRED', row_version = row_version + 1 WHERE status = 'ACTIVE'", null, cancellationToken).ConfigureAwait(false);
        await s.ExecuteAsync("UPDATE mdm.vee_rule_set SET status = 'ACTIVE', activated_at_utc = @now, activated_by = @by, row_version = row_version + 1 WHERE id = @id", new { now = this.Now, by = me.Username, id = set.Id }, cancellationToken).ConfigureAwait(false);
        audit.Record("VEE_ACTIVATED", "vee_rule_set", set.Id.ToString(CultureInfo.InvariantCulture), after: new { set.VersionNo });
        return set.VersionNo;
    }

    public async Task<bool> Handle(DeleteRuleDraft request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var set = await DraftAsync(s, request.RuleSetId, null, cancellationToken).ConfigureAwait(false);
        await s.ExecuteAsync("DELETE FROM mdm.vee_rule WHERE rule_set_id = @id", new { id = set.Id }, cancellationToken).ConfigureAwait(false);
        await s.ExecuteAsync("UPDATE mdm.vee_rule_set SET status = 'RETIRED', change_reason = @r, row_version = row_version + 1 WHERE id = @id", new { r = "Draft discarded: " + set.ChangeReason, id = set.Id }, cancellationToken).ConfigureAwait(false);
        audit.Record("VEE_DRAFT_DISCARDED", "vee_rule_set", set.Id.ToString(CultureInfo.InvariantCulture));
        return true;
    }

    public async Task<TrialResult> Handle(TestRules request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var version = await s.ScalarAsync<int?>("SELECT version_no FROM mdm.vee_rule_set WHERE id = @id", new { id = request.RuleSetId }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Rule set");
        var rules = await IngestionProcessor.LoadRulesAsync(s, version, cancellationToken).ConfigureAwait(false);
        var cal = LocalCalendar.ForId(await settings.GetAsync("display.time_zone", LocalCalendar.DefaultTimeZoneId, cancellationToken).ConfigureAwait(false));
        if (request.Scenario is { } scenario)
        {
            return await ScenarioTrialAsync(s, rules, version, cal, request, scenario, cancellationToken).ConfigureAwait(false);
        }

        var landing = await s.QuerySingleOrDefaultAsync<long?>(
            s.Dialect.Page("SELECT id FROM hes.read_batch WHERE meter_no = @m AND read_date = @d AND status IN ('PROCESSED', 'NEW', 'PICKED') ORDER BY received_at_utc DESC", "o", "n"),
            new { m = request.MeterNo, d = request.Date, o = 0, n = 1 }, cancellationToken).ConfigureAwait(false);
        if (landing is null)
        {
            throw AppException.NotFound("Landing message for this meter and day");
        }

        var device = await s.QuerySingleOrDefaultAsync<DevRow>("SELECT id, service_type FROM mdm.device WHERE meter_no = @m", new { m = request.MeterNo }, cancellationToken).ConfigureAwait(false);
        var mcs = device is null ? [] : await s.QueryAsync<McRow>("SELECT id, channel_code, uom_code, interval_minutes FROM mdm.measuring_component WHERE device_id = @d", new { d = device.Id }, cancellationToken).ConfigureAwait(false);
        var (start, end) = cal.DayBoundsUtc(request.Date);
        var installed = device is not null && await s.ScalarAsync<long>(
            "SELECT COUNT(*) FROM mdm.install_event WHERE device_id = @d AND effective_from_utc < @e AND (effective_to_utc IS NULL OR effective_to_utc > @s)", new { d = device.Id, e = end, s = start }, cancellationToken).ConfigureAwait(false) > 0;
        var rows = await s.QueryAsync<RawRow>("SELECT channel_code, uom_code, seq_no, interval_minutes, value FROM hes.interval_read WHERE batch_id = @b AND read_date = @d ORDER BY channel_code, seq_no", new { b = landing, d = request.Date }, cancellationToken).ConfigureAwait(false);
        var channels = new List<TrialChannel>();
        foreach (var g in rows.GroupBy(r => r.ChannelCode, StringComparer.Ordinal))
        {
            var mc = mcs.FirstOrDefault(m => m.ChannelCode == g.Key);
            var minutes = mc?.IntervalMinutes ?? g.First().IntervalMinutes;
            var hist = mc is null ? ChannelHistory.None : await IngestionProcessor.HistoryAsync(s, mc.Id, request.Date, cal, minutes, cal.IntervalCount(request.Date, minutes), cancellationToken).ConfigureAwait(false);
            var result = VeeEngine.ValidateInterval(rules, new IntervalDayInput(device?.ServiceType ?? "E", device is not null, mc is not null, installed, mc?.UomCode ?? string.Empty, g.First().UomCode, cal.IntervalCount(request.Date, minutes), g.Select(r => new ReceivedInterval(r.SeqNo, r.Value)).ToList(), hist));
            channels.Add(new TrialChannel(
                g.Key, result.Outcome.ToString().ToUpperInvariant(), result.Total, result.EstimatedCount, result.RejectedCount, result.MissingCount,
                result.Findings.Select(f => new TrialStep(f.RuleCode, f.Severity, f.Blocking, f.Message, f.Detail)).ToList(),
                result.Intervals.Select(i => new IntervalDto(i.Seq, start.AddMinutes((i.Seq - 1) * minutes), TimeZoneInfo.ConvertTimeFromUtc(start.AddMinutes((i.Seq - 1) * minutes), cal.Zone), i.Value, i.Quality)).ToList(),
                result.Trace, result.EstimationMethod));
        }

        return new TrialResult(version, request.MeterNo, request.Date, landing, channels, false);
    }

    /// <summary>
    /// Runs the rule set on a synthetic day for the meter's primary channel: the latest FINAL day before <c>Date</c> (or a flat day from history),
    /// with one injected defect. Nothing is stored.
    /// </summary>
    private static async Task<TrialResult> ScenarioTrialAsync(DbSession s, IReadOnlyList<VeeRule> rules, int version, LocalCalendar cal, TestRules request, string scenario, CancellationToken ct)
    {
        if (!TestRules.Scenarios.Contains(scenario))
        {
            throw AppException.Invalid("scenario", "Unknown scenario.");
        }

        var device = await s.QuerySingleOrDefaultAsync<DevRow>("SELECT id, service_type FROM mdm.device WHERE meter_no = @m", new { m = request.MeterNo }, ct).ConfigureAwait(false)
            ?? throw AppException.Invalid("meterNo", "Unknown meter.");
        var primary = device.ServiceType == "W" ? "W_VOL" : "E_AI";
        var mc = await s.QuerySingleOrDefaultAsync<McRow>("SELECT id, channel_code, uom_code, interval_minutes FROM mdm.measuring_component WHERE device_id = @d AND channel_code = @c", new { d = device.Id, c = primary }, ct).ConfigureAwait(false)
            ?? throw AppException.Invalid("meterNo", "The meter has no primary interval channel.");
        var minutes = mc.IntervalMinutes ?? 15;
        var n = cal.IntervalCount(request.Date, minutes);
        var hist = await IngestionProcessor.HistoryAsync(s, mc.Id, request.Date, cal, minutes, n, ct).ConfigureAwait(false);
        var values = Enumerable.Range(0, n).Select(i => (decimal?)Math.Round(hist.TypicalProfile is { } p && i < p.Count ? p[i] : hist.AverageInterval ?? 0.25m, 4)).ToArray();
        var uom = mc.UomCode;
        switch (scenario)
        {
            case "spike": values[n / 2] = (values[n / 2] ?? 0.25m) * 20 + 1; break;
            case "gap": for (var i = 40; i < 43 && i < n; i++) { values[i] = null; } break;
            case "longgap": for (var i = 20; i < 36 && i < n; i++) { values[i] = null; } break;
            case "negative": values[10] = -Math.Abs(values[10] ?? 0.5m); break;
            case "zero": Array.Fill(values, 0m); break;
            case "uom": uom = uom == "kWh" ? "Wh" : "L"; break;
        }

        var received = Enumerable.Range(0, scenario == "count" ? n - 4 : n).Select(i => new ReceivedInterval(i + 1, values[i])).ToList();
        var installed = await s.ScalarAsync<long>(
            "SELECT COUNT(*) FROM mdm.install_event WHERE device_id = @d AND effective_from_utc < @e AND (effective_to_utc IS NULL OR effective_to_utc > @st)",
            new { d = device.Id, e = cal.DayBoundsUtc(request.Date).EndUtc, st = cal.DayBoundsUtc(request.Date).StartUtc }, ct).ConfigureAwait(false) > 0;
        var result = VeeEngine.ValidateInterval(rules, new IntervalDayInput(device.ServiceType, true, true, installed, mc.UomCode, uom, n, received, hist));
        var (start, _) = cal.DayBoundsUtc(request.Date);
        var channel = new TrialChannel(
            primary, result.Outcome.ToString().ToUpperInvariant(), result.Total, result.EstimatedCount, result.RejectedCount, result.MissingCount,
            result.Findings.Select(f => new TrialStep(f.RuleCode, f.Severity, f.Blocking, f.Message, f.Detail)).ToList(),
            result.Intervals.Select(i => new IntervalDto(i.Seq, start.AddMinutes((i.Seq - 1) * minutes), TimeZoneInfo.ConvertTimeFromUtc(start.AddMinutes((i.Seq - 1) * minutes), cal.Zone), i.Value, i.Quality)).ToList(),
            result.Trace, result.EstimationMethod);
        return new TrialResult(version, request.MeterNo, request.Date, null, [channel], false);
    }

    public async Task<Paged<ExceptionDto>> Handle(ListExceptions request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var args = new Dictionary<string, object?> { ["st"] = TypedNull.Of(request.Status), ["sev"] = TypedNull.Of(request.Severity), ["r"] = TypedNull.Of(request.RuleCode), ["m"] = TypedNull.Of(request.MeterNo), ["f"] = TypedNull.Of(request.From), ["t"] = TypedNull.Of(request.To), ["q"] = TypedNull.Of(request.Like), ["svc"] = TypedNull.Of(request.ServiceType), ["au"] = TypedNull.Of(request.AssignedTo == "me" ? me.Username : request.AssignedTo) };
        var open = request.OpenOnly == true ? " AND e.status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS')" : string.Empty;
        return await Sql.PageAsync<ExceptionDto>(
            s, ExcSelect,
            ExcFrom + " WHERE (@st IS NULL OR e.status = @st) AND (@sev IS NULL OR e.severity = @sev) AND (@r IS NULL OR e.rule_code = @r) AND (@m IS NULL OR e.meter_no = @m) AND (@f IS NULL OR e.read_date >= @f) AND (@t IS NULL OR e.read_date <= @t) AND (@q IS NULL OR LOWER(e.exception_no) LIKE @q OR LOWER(e.meter_no) LIKE @q) AND (@svc IS NULL OR dv.service_type = @svc) AND (@au IS NULL OR u.username = @au)" + open,
            "e.created_at_utc DESC, e.id DESC", args, request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ExceptionSummary> Handle(GetExceptionSummary request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return new ExceptionSummary(
            await s.QueryAsync<StatusCount>("SELECT status, COUNT(*) AS count FROM mdm.vee_exception GROUP BY status ORDER BY status", null, cancellationToken).ConfigureAwait(false),
            await s.QueryAsync<StatusCount>("SELECT rule_code AS status, COUNT(*) AS count FROM mdm.vee_exception WHERE status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS') GROUP BY rule_code ORDER BY rule_code", null, cancellationToken).ConfigureAwait(false),
            await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.vee_exception WHERE is_blocking = @t AND status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS')", new { t = true }, cancellationToken).ConfigureAwait(false));
    }

    public async Task<ExceptionDetail> Handle(GetExceptionDetail request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var e = await s.QuerySingleOrDefaultAsync<ExceptionDto>($"SELECT {ExcSelect} {ExcFrom} WHERE e.id = @id", new { id = request.Id }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Exception");
        var h = await s.QueryAsync<ExceptionHistoryDto>("SELECT action, from_status, to_status, note, username, at_utc FROM mdm.exception_history WHERE exception_id = @id ORDER BY at_utc, id", new { id = request.Id }, cancellationToken).ConfigureAwait(false);
        return new ExceptionDetail(e, h);
    }

    public async Task<string> Handle(ExceptionAction request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var e = await s.QuerySingleOrDefaultAsync<ExceptionDto>($"SELECT {ExcSelect} {ExcFrom} WHERE e.id = @id", new { id = request.Id }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Exception");
        if (e.RowVersion != request.RowVersion)
        {
            throw AppException.Concurrency();
        }

        var isOpen = e.Status is "OPEN" or "ASSIGNED" or "IN_PROGRESS";
        var to = request.Action switch
        {
            "START" when isOpen => "IN_PROGRESS",
            "COMMENT" => e.Status,
            "RESOLVE" when isOpen => "RESOLVED",
            "WAIVE" when isOpen => "WAIVED",
            "CLOSE" when e.Status is "RESOLVED" or "WAIVED" => "CLOSED",
            "REOPEN" when e.Status is "RESOLVED" or "WAIVED" => "OPEN",
            _ => throw AppException.Conflict("invalid_transition", $"Action {request.Action} is not allowed in status {e.Status}."),
        };

        var dayRow = e.McId is { } dm && request.Action == "RESOLVE"
            ? await s.QuerySingleOrDefaultAsync<DayRow>("SELECT version_no, status, missing_count FROM mdm.measurement_day WHERE mc_id = @mc AND read_date = @d", new { mc = dm, d = e.ReadDate }, cancellationToken).ConfigureAwait(false)
            : null;

        // Prototype: accept / reject act on the whole day (all its open exceptions are resolved by the day command).
        if (request.Action == "RESOLVE" && e.McId is { } dayMc && dayRow is not null && request.Resolution is "ACCEPTED" or "REJECTED")
        {
            if (request.Resolution == "ACCEPTED")
            {
                await mediator.Send(new AcceptDay(dayMc, e.ReadDate, dayRow.VersionNo, $"{e.ExceptionNo}: {request.Note}".Trim(' ', ':')), cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await mediator.Send(new RejectDay(dayMc, e.ReadDate, dayRow.VersionNo, $"{e.ExceptionNo}: {request.Note}"), cancellationToken).ConfigureAwait(false);
            }

            audit.Record("EXCEPTION_RESOLVE", "vee_exception", e.Id.ToString(CultureInfo.InvariantCulture), new { e.Status }, new { status = "RESOLVED", request.Resolution, request.Note });
            return "RESOLVED";
        }

        if (request.Action == "RESOLVE" && request.Resolution == "NO_ACTION" && dayRow is { Status: "PENDING" })
        {
            throw AppException.Conflict("data_held", "The data is held: accept, estimate, edit or reject it instead of closing with no change.");
        }

        if (request.Action == "RESOLVE" && request.Resolution == "REPROCESSED")
        {
            var landing = e.ImdId is { } imdId
                ? await s.QuerySingleOrDefaultAsync<LandingKey>("SELECT hes_batch_id AS id, read_date FROM mdm.imd WHERE id = @id AND read_date = @d", new { id = imdId, d = e.ReadDate }, cancellationToken).ConfigureAwait(false)
                : null;
            if (landing is null)
            {
                throw AppException.Conflict("no_message", "This exception has no landing message to reprocess.");
            }

            await mediator.Send(new Reprocess([landing], $"{e.ExceptionNo}: {request.Note}".Trim(' ', ':')), cancellationToken).ConfigureAwait(false);
        }

        if (request.Action == "RESOLVE" && e.McId is { } mcId)
        {
            var day = dayRow;
            if (request.Resolution == "ESTIMATED" && day is { MissingCount: > 0 })
            {
                await mediator.Send(new EstimateIntervals(mcId, e.ReadDate, day.VersionNo, $"Resolve {e.ExceptionNo}: {request.Note}".Trim()), cancellationToken).ConfigureAwait(false);
            }
            else if (e.IsBlocking && request.Resolution is "ESTIMATED" or "EDITED" && day is { MissingCount: > 0 })
            {
                throw AppException.Conflict("still_missing", "The day still has missing intervals. Edit or estimate them first.");
            }
        }

        var resolution = request.Action switch { "RESOLVE" => request.Resolution, "WAIVE" => "WAIVED", _ => e.ResolutionCode };
        await s.ExecuteAsync(
            "UPDATE mdm.vee_exception SET status = @st, resolution_code = @rc, resolution_note = COALESCE(@note, resolution_note), resolved_at_utc = @ra, is_blocking = @blk, updated_at_utc = @now, updated_by = @by, row_version = row_version + 1 WHERE id = @id AND row_version = @rv",
            new
            {
                st = to, rc = resolution, note = request.Note, ra = to is "RESOLVED" or "WAIVED" ? this.Now : (DateTime?)null, blk = e.IsBlocking && to is not ("RESOLVED" or "WAIVED" or "CLOSED"),
                now = this.Now, by = me.Username, id = e.Id, rv = e.RowVersion,
            },
            cancellationToken).ConfigureAwait(false);
        await s.ExecuteAsync(
            "INSERT INTO mdm.exception_history (exception_id, action, from_status, to_status, note, user_id, username, at_utc) VALUES (@id, @a, @f, @t, @n, @uid, @u, @now)",
            new { id = e.Id, a = request.Action + (request.Resolution is null ? string.Empty : ":" + request.Resolution), f = e.Status, t = to, n = request.Note, uid = me.UserId, u = me.Username, now = this.Now }, cancellationToken).ConfigureAwait(false);

        // Release the day when its last blocking exception is closed and nothing is missing.
        if (e.McId is { } mc2 && to is "RESOLVED" or "WAIVED")
        {
            var blocking = await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.vee_exception WHERE mc_id = @mc AND read_date = @d AND is_blocking = @t AND status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS')", new { mc = mc2, d = e.ReadDate, t = true }, cancellationToken).ConfigureAwait(false);
            if (blocking == 0)
            {
                await s.ExecuteAsync(
                    "UPDATE mdm.measurement_day SET status = 'FINAL', finalized_at_utc = @now, updated_at_utc = @now, updated_by = @by WHERE mc_id = @mc AND read_date = @d AND status = 'PENDING' AND (missing_count = 0 OR @waived = @t)",
                    new { now = this.Now, by = me.Username, mc = mc2, d = e.ReadDate, waived = to == "WAIVED", t = true }, cancellationToken).ConfigureAwait(false);
            }
        }

        audit.Record("EXCEPTION_" + request.Action, "vee_exception", e.Id.ToString(CultureInfo.InvariantCulture), new { e.Status }, new { status = to, request.Resolution, request.Note });
        return to;
    }

    public async Task<IReadOnlyList<AssigneeDto>> Handle(ListAssignees request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QueryAsync<AssigneeDto>(
            "SELECT DISTINCT u.username, u.display_name FROM mdm.app_user u JOIN mdm.user_role ur ON ur.user_id = u.id JOIN mdm.role_permission rp ON rp.role_id = ur.role_id " +
            "WHERE u.is_active = @t AND rp.permission_code = 'exc.work' ORDER BY u.username",
            new { t = true }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> Handle(AssignExceptions request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var userId = await s.ScalarAsync<long?>("SELECT id FROM mdm.app_user WHERE username = @u AND is_active = @t", new { u = request.Username, t = true }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.Invalid("username", "Unknown or inactive user.");
        var n = 0;
        foreach (var id in request.Ids)
        {
            var from = await s.ScalarAsync<string>("SELECT status FROM mdm.vee_exception WHERE id = @id", new { id }, cancellationToken).ConfigureAwait(false);
            if (from is not ("OPEN" or "ASSIGNED" or "IN_PROGRESS"))
            {
                continue;
            }

            n += await s.ExecuteAsync(
                "UPDATE mdm.vee_exception SET assigned_to_user_id = @u, status = CASE WHEN status = 'OPEN' THEN 'ASSIGNED' ELSE status END, updated_at_utc = @now, updated_by = @by, row_version = row_version + 1 WHERE id = @id",
                new { u = userId, now = this.Now, by = me.Username, id }, cancellationToken).ConfigureAwait(false);
            await s.ExecuteAsync(
                "INSERT INTO mdm.exception_history (exception_id, action, from_status, to_status, note, user_id, username, at_utc) VALUES (@id, 'ASSIGN', @f, @t, @n, @uid, @u, @now)",
                new { id, f = from, t = from == "OPEN" ? "ASSIGNED" : from, n = "Assigned to " + request.Username, uid = me.UserId, u = me.Username, now = this.Now }, cancellationToken).ConfigureAwait(false);
        }

        audit.Record("EXCEPTIONS_ASSIGNED", "vee_exception", null, after: request);
        return n;
    }

    private static async Task<RuleSetDto> DraftAsync(DbSession s, long id, int? rowVersion, CancellationToken ct)
    {
        var set = await s.QuerySingleOrDefaultAsync<RuleSetDto>("SELECT id, version_no, status, change_reason, created_by, created_at_utc, activated_at_utc, activated_by, row_version FROM mdm.vee_rule_set WHERE id = @id", new { id }, ct).ConfigureAwait(false)
            ?? throw AppException.NotFound("Rule set");
        if (set.Status != "DRAFT")
        {
            throw AppException.Conflict("not_draft", "Only a draft can be changed; active and retired versions are read-only.");
        }

        if (rowVersion is { } v && v != set.RowVersion)
        {
            throw AppException.Concurrency();
        }

        return set;
    }

    private sealed record DevRow(long Id, string ServiceType);

    private sealed record McRow(long Id, string ChannelCode, string UomCode, short? IntervalMinutes);

    private sealed record RawRow(string ChannelCode, string UomCode, short SeqNo, short IntervalMinutes, decimal? Value);

    private sealed record DayRow(short VersionNo, string Status, short MissingCount);
}

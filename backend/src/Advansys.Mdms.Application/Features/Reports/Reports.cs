using System.Globalization;
using System.Text;
using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Features.Measurements;
using Advansys.Mdms.Application.Messaging;
using Advansys.Mdms.Domain.Time;

namespace Advansys.Mdms.Application.Features.Reports;

#pragma warning disable CS1591

public sealed record DashboardDto(
    string TimeZone,
    DateOnly Today,
    long Meters,
    long ElectricityMeters,
    long WaterMeters,
    long InstalledMeters,
    decimal CompletenessYesterdayPct,
    long OpenExceptions,
    long BlockingExceptions,
    long LandingBacklog,
    long EventsAwaitingAck,
    long CommandsAwaitingApproval,
    long OutboxPending,
    long OutboxDead,
    IReadOnlyList<TrendPoint> Trend,
    decimal? ElectricityFinalPctYesterday = null,
    decimal? WaterFinalPctYesterday = null,
    long OpenErrors = 0,
    long OpenWarnings = 0,
    long HeldDays = 0,
    decimal? FirstPassPctToday = null,
    long ImdToday = 0,
    long DeliveredToday = 0,
    long DeliveredLast30Days = 0,
    long FailedDeliveries = 0,
    IReadOnlyList<RuleCount>? OpenByRule = null,
    IReadOnlyList<DistrictCompleteness>? DistrictsYesterday = null);

/// <summary>Open exceptions of one VEE rule (name from the active rule set).</summary>
public sealed record RuleCount(string RuleCode, string? Name, string Severity, long Count);

/// <summary>Yesterday's final share of installed channel-days for one district.</summary>
public sealed record DistrictCompleteness(string Code, string Name, long ExpectedChannelDays, long FinalChannelDays, decimal? Pct);

public sealed record TrendPoint(DateOnly Date, long FinalDays, long PendingDays, decimal? ElectricityKwh, decimal? WaterM3);

[RequiresPermission(Perm.ReportView)]
public sealed record GetDashboard(int Days = 14) : IQuery<DashboardDto>;

public sealed record CompletenessRow(DateOnly Date, string ServiceType, long ExpectedChannelDays, long ReceivedChannelDays, long FinalChannelDays, decimal CompletenessPct);

[RequiresPermission(Perm.ReportView)]
public sealed record CompletenessReport(DateOnly From, DateOnly To) : IQuery<IReadOnlyList<CompletenessRow>>, IValidatable
{
    public IEnumerable<FieldError> Validate() => ReportRange.Check(this.From, this.To);
}

public sealed record ConsumptionRow(string DistrictCode, string DistrictName, string ServiceType, string UomCode, long ServicePoints, decimal? Total);

[RequiresPermission(Perm.ReportView)]
public sealed record ConsumptionReport(DateOnly From, DateOnly To) : IQuery<IReadOnlyList<ConsumptionRow>>, IValidatable
{
    public IEnumerable<FieldError> Validate() => ReportRange.Check(this.From, this.To);
}

public sealed record AgingRow(string Bucket, string Severity, long Count);

[RequiresPermission(Perm.ReportView)]
public sealed record ExceptionAgingReport : IQuery<IReadOnlyList<AgingRow>>;

public sealed record ValidationRow(string RuleCode, string Severity, long Raised, long OpenCount, long Resolved, long Waived);

[RequiresPermission(Perm.ReportView)]
public sealed record ValidationReport(DateOnly From, DateOnly To) : IQuery<IReadOnlyList<ValidationRow>>, IValidatable
{
    public IEnumerable<FieldError> Validate() => ReportRange.Check(this.From, this.To);
}

public static class ReportRange
{
    public static IEnumerable<FieldError> Check(DateOnly from, DateOnly to)
    {
        if (to < from) { yield return new("to", "invalid", "End must not be before start."); }
        if (to.DayNumber - from.DayNumber > 366) { yield return new("to", "invalid", "At most one year."); }
    }
}

/// <summary>CSV export: UTF-8 with BOM (Arabic/Unicode safe in spreadsheets), RFC 4180 quoting, and values starting with = + - @ tab or CR prefixed with an apostrophe (formula-injection guard).</summary>
public static class CsvExport
{
    public static byte[] Write<T>(IEnumerable<T> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var props = typeof(T).GetProperties();
        var sb = new StringBuilder();
        sb.AppendJoin(',', props.Select(p => Quote(p.Name))).Append("\r\n");
        foreach (var r in rows)
        {
            sb.AppendJoin(',', props.Select(p => Quote(Format(p.GetValue(r))))).Append("\r\n");
        }

        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    public static string Quote(string? value)
    {
        var v = value ?? string.Empty;
        if (v.Length > 0 && "=+-@\t\r".Contains(v[0], StringComparison.Ordinal) && !decimal.TryParse(v, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
        {
            v = "'" + v;
        }

        return v.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + v.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : v;
    }

    private static string? Format(object? v) => v switch
    {
        null => null,
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime t => t.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => v.ToString(),
    };
}

#pragma warning restore CS1591

internal sealed class ReportHandlers(IUnitOfWork uow, ISettings settings, TimeProvider clock) :
    IRequestHandler<GetDashboard, DashboardDto>,
    IRequestHandler<CompletenessReport, IReadOnlyList<CompletenessRow>>,
    IRequestHandler<ConsumptionReport, IReadOnlyList<ConsumptionRow>>,
    IRequestHandler<ExceptionAgingReport, IReadOnlyList<AgingRow>>,
    IRequestHandler<ValidationReport, IReadOnlyList<ValidationRow>>
{
    public async Task<DashboardDto> Handle(GetDashboard request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var cal = await this.CalendarAsync(cancellationToken).ConfigureAwait(false);
        var today = cal.LocalDateOf(clock.GetUtcNow().UtcDateTime);
        var days = Math.Clamp(request.Days, 1, 62);
        var completeness = await this.Handle(new CompletenessReport(today.AddDays(-1), today.AddDays(-1)), cancellationToken).ConfigureAwait(false);
        var exp = completeness.Sum(c => c.ExpectedChannelDays);
        var trend = new List<TrendPoint>();
        var rows = await s.QueryAsync<TrendRow>(
            "SELECT md.read_date, md.status, mc.channel_code, COUNT(*) AS n, SUM(md.total_value) AS total FROM mdm.measurement_day md JOIN mdm.measuring_component mc ON mc.id = md.mc_id " +
            "WHERE md.read_date >= @f AND md.read_date <= @t AND mc.channel_code IN ('E_AI', 'W_VOL') GROUP BY md.read_date, md.status, mc.channel_code",
            new { f = today.AddDays(-days), t = today }, cancellationToken).ConfigureAwait(false);
        for (var d = today.AddDays(-days); d <= today; d = d.AddDays(1))
        {
            var day = rows.Where(r => r.ReadDate == d).ToList();
            trend.Add(new TrendPoint(
                d, day.Where(r => r.Status == "FINAL").Sum(r => r.N), day.Where(r => r.Status == "PENDING").Sum(r => r.N),
                day.Where(r => r.ChannelCode == "E_AI" && r.Status == "FINAL").Sum(r => r.Total ?? 0), day.Where(r => r.ChannelCode == "W_VOL" && r.Status == "FINAL").Sum(r => r.Total ?? 0)));
        }

        Task<long> Count(string sql, object? p = null) => s.ScalarAsync<long>(sql, p, cancellationToken);
        var (todayStart, _) = cal.DayBoundsUtc(today);
        var imdToday = await Count("SELECT COUNT(*) FROM mdm.imd WHERE read_date >= @f AND received_at_utc >= @s AND status IN ('VALID', 'HELD', 'FAILED')", new { f = today.AddDays(-62), s = todayStart }).ConfigureAwait(false);
        var imdValid = await Count(
            "SELECT COUNT(*) FROM mdm.imd i WHERE i.read_date >= @f AND i.received_at_utc >= @s AND i.status = 'VALID' AND NOT EXISTS (SELECT 1 FROM mdm.vee_exception e WHERE e.imd_id = i.id)",
            new { f = today.AddDays(-62), s = todayStart }).ConfigureAwait(false);
        var byRule = (await s.QueryAsync<RuleCount>(
            "SELECT e.rule_code, MAX(r.name) AS name, e.severity, COUNT(*) AS count FROM mdm.vee_exception e " +
            "LEFT JOIN mdm.vee_rule r ON r.rule_code = e.rule_code AND r.rule_set_id = (SELECT MIN(id) FROM mdm.vee_rule_set WHERE status = 'ACTIVE') " +
            "WHERE e.status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS') GROUP BY e.rule_code, e.severity ORDER BY COUNT(*) DESC",
            null, cancellationToken).ConfigureAwait(false)).ToList();
        return new DashboardDto(
            cal.Zone.Id,
            today,
            await Count("SELECT COUNT(*) FROM mdm.device").ConfigureAwait(false),
            await Count("SELECT COUNT(*) FROM mdm.device WHERE service_type = 'E'").ConfigureAwait(false),
            await Count("SELECT COUNT(*) FROM mdm.device WHERE service_type = 'W'").ConfigureAwait(false),
            await Count("SELECT COUNT(*) FROM mdm.device WHERE status = 'INSTALLED'").ConfigureAwait(false),
            exp == 0 ? 0 : Math.Round(100m * completeness.Sum(c => c.FinalChannelDays) / exp, 1),
            await Count("SELECT COUNT(*) FROM mdm.vee_exception WHERE status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS')").ConfigureAwait(false),
            await Count("SELECT COUNT(*) FROM mdm.vee_exception WHERE is_blocking = @t AND status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS')", new { t = true }).ConfigureAwait(false),
            await Count("SELECT COUNT(*) FROM hes.read_batch WHERE status IN ('NEW', 'PICKED')").ConfigureAwait(false),
            await Count("SELECT COUNT(*) FROM mdm.device_event WHERE status = 'NEW' AND severity IN ('WARNING', 'CRITICAL')").ConfigureAwait(false),
            await Count("SELECT COUNT(*) FROM mdm.remote_command WHERE status = 'PENDING_APPROVAL'").ConfigureAwait(false),
            await Count("SELECT COUNT(*) FROM mdm.billing_outbox WHERE status IN ('PENDING', 'SENDING', 'FAILED')").ConfigureAwait(false),
            await Count("SELECT COUNT(*) FROM mdm.billing_outbox WHERE status = 'DEAD'").ConfigureAwait(false),
            trend,
            Pct(completeness, "E"),
            Pct(completeness, "W"),
            await Count("SELECT COUNT(*) FROM mdm.vee_exception WHERE severity = 'ERROR' AND status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS')").ConfigureAwait(false),
            await Count("SELECT COUNT(*) FROM mdm.vee_exception WHERE severity = 'WARNING' AND status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS')").ConfigureAwait(false),
            await Count("SELECT COUNT(*) FROM mdm.measurement_day WHERE status = 'PENDING'").ConfigureAwait(false),
            imdToday == 0 ? null : Math.Round(100m * imdValid / imdToday, 1),
            imdToday,
            await Count("SELECT COUNT(*) FROM mdm.billing_outbox WHERE status = 'ACKED' AND acked_at_utc >= @s", new { s = todayStart }).ConfigureAwait(false),
            await Count("SELECT COUNT(*) FROM mdm.billing_outbox WHERE status = 'ACKED' AND acked_at_utc >= @s", new { s = todayStart.AddDays(-30) }).ConfigureAwait(false),
            await Count("SELECT COUNT(*) FROM mdm.billing_outbox WHERE status IN ('FAILED', 'DEAD')").ConfigureAwait(false),
            byRule,
            await DistrictsAsync(s, cal, today.AddDays(-1), cancellationToken).ConfigureAwait(false));
    }

    private static decimal? Pct(IReadOnlyList<CompletenessRow> rows, string serviceType)
    {
        var r = rows.Where(x => x.ServiceType == serviceType).ToList();
        var expected = r.Sum(x => x.ExpectedChannelDays);
        return expected == 0 ? null : Math.Round(100m * r.Sum(x => Math.Min(x.FinalChannelDays, x.ExpectedChannelDays)) / expected, 1);
    }

    private static async Task<IReadOnlyList<DistrictCompleteness>> DistrictsAsync(DbSession s, LocalCalendar cal, DateOnly day, CancellationToken ct)
    {
        var (start, end) = cal.DayBoundsUtc(day);
        var rows = await s.QueryAsync<DistrictRow>(
            "SELECT d.code, d.name, COUNT(mc.id) AS expected, COUNT(md.id) AS final FROM mdm.install_event ie " +
            "JOIN mdm.service_point sp ON sp.id = ie.service_point_id JOIN mdm.district d ON d.id = sp.district_id " +
            "JOIN mdm.measuring_component mc ON mc.device_id = ie.device_id AND mc.is_active = @t " +
            "LEFT JOIN mdm.measurement_day md ON md.mc_id = mc.id AND md.read_date = @d AND md.status = 'FINAL' " +
            "WHERE ie.effective_from_utc < @e AND (ie.effective_to_utc IS NULL OR ie.effective_to_utc > @st) GROUP BY d.code, d.name ORDER BY d.code",
            new { t = true, d = day, e = end, st = start }, ct).ConfigureAwait(false);
        return rows.Select(r => new DistrictCompleteness(r.Code, r.Name, r.Expected, r.Final, r.Expected == 0 ? null : Math.Round(100m * Math.Min(r.Final, r.Expected) / r.Expected, 1))).ToList();
    }

    public async Task<IReadOnlyList<CompletenessRow>> Handle(CompletenessReport request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var cal = await this.CalendarAsync(cancellationToken).ConfigureAwait(false);
        var result = new List<CompletenessRow>();
        for (var d = request.From; d <= request.To; d = d.AddDays(1))
        {
            var (start, end) = cal.DayBoundsUtc(d);
            var expected = await s.QueryAsync<StatusCount>(
                "SELECT dv.service_type AS status, COUNT(*) AS count FROM mdm.install_event ie JOIN mdm.device dv ON dv.id = ie.device_id JOIN mdm.measuring_component mc ON mc.device_id = dv.id AND mc.is_active = @t " +
                "WHERE ie.effective_from_utc < @e AND (ie.effective_to_utc IS NULL OR ie.effective_to_utc > @s) GROUP BY dv.service_type",
                new { t = true, e = end, s = start }, cancellationToken).ConfigureAwait(false);
            var got = await s.QueryAsync<GotRow>(
                "SELECT dv.service_type, md.status, COUNT(*) AS n FROM mdm.measurement_day md JOIN mdm.measuring_component mc ON mc.id = md.mc_id JOIN mdm.device dv ON dv.id = mc.device_id WHERE md.read_date = @d GROUP BY dv.service_type, md.status",
                new { d }, cancellationToken).ConfigureAwait(false);
            foreach (var st in new[] { "E", "W" })
            {
                var e = expected.FirstOrDefault(x => x.Status == st)?.Count ?? 0;
                var received = got.Where(g => g.ServiceType == st).Sum(g => g.N);
                var final = got.Where(g => g.ServiceType == st && g.Status == "FINAL").Sum(g => g.N);
                result.Add(new CompletenessRow(d, st, e, received, final, e == 0 ? 0 : Math.Round(100m * Math.Min(final, e) / e, 2)));
            }
        }

        return result;
    }

    public async Task<IReadOnlyList<ConsumptionRow>> Handle(ConsumptionReport request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var cal = await this.CalendarAsync(cancellationToken).ConfigureAwait(false);
        return await s.QueryAsync<ConsumptionRow>(
            "SELECT d.code AS district_code, d.name AS district_name, sp.service_type, mc.uom_code, COUNT(DISTINCT sp.id) AS service_points, SUM(md.total_value) AS total " +
            "FROM mdm.measurement_day md JOIN mdm.measuring_component mc ON mc.id = md.mc_id JOIN mdm.install_event ie ON ie.device_id = mc.device_id " +
            "JOIN mdm.service_point sp ON sp.id = ie.service_point_id JOIN mdm.district d ON d.id = sp.district_id " +
            "WHERE md.read_date >= @f AND md.read_date <= @t AND md.status = 'FINAL' AND mc.channel_code IN ('E_AI', 'W_VOL') " +
            "AND ie.effective_from_utc < @tu AND (ie.effective_to_utc IS NULL OR ie.effective_to_utc > @fu) " +
            "GROUP BY d.code, d.name, sp.service_type, mc.uom_code ORDER BY d.code, sp.service_type",
            new { f = request.From, t = request.To, fu = cal.StartUtc(request.From), tu = cal.StartUtc(request.To.AddDays(1)) }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AgingRow>> Handle(ExceptionAgingReport request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow().UtcDateTime;
        var open = await s.QueryAsync<AgeRow>("SELECT severity, created_at_utc FROM mdm.vee_exception WHERE status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS')", null, cancellationToken).ConfigureAwait(false);
        static string Bucket(TimeSpan age) => age.TotalDays < 1 ? "0-1d" : age.TotalDays < 3 ? "1-3d" : age.TotalDays < 7 ? "3-7d" : ">7d";
        return open.GroupBy(o => (Bucket(now - o.CreatedAtUtc), o.Severity))
            .Select(g => new AgingRow(g.Key.Item1, g.Key.Severity, g.Count()))
            .OrderBy(r => Array.IndexOf(["0-1d", "1-3d", "3-7d", ">7d"], r.Bucket)).ThenBy(r => r.Severity, StringComparer.Ordinal).ToList();
    }

    public async Task<IReadOnlyList<ValidationRow>> Handle(ValidationReport request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QueryAsync<ValidationRow>(
            "SELECT rule_code, severity, COUNT(*) AS raised, SUM(CASE WHEN status IN ('OPEN', 'ASSIGNED', 'IN_PROGRESS') THEN 1 ELSE 0 END) AS open_count, " +
            "SUM(CASE WHEN status IN ('RESOLVED', 'CLOSED') THEN 1 ELSE 0 END) AS resolved, SUM(CASE WHEN status = 'WAIVED' THEN 1 ELSE 0 END) AS waived " +
            "FROM mdm.vee_exception WHERE read_date >= @f AND read_date <= @t GROUP BY rule_code, severity ORDER BY rule_code, severity",
            new { f = request.From, t = request.To }, cancellationToken).ConfigureAwait(false);
    }

    private async Task<LocalCalendar> CalendarAsync(CancellationToken ct)
        => LocalCalendar.ForId(await settings.GetAsync("display.time_zone", LocalCalendar.DefaultTimeZoneId, ct).ConfigureAwait(false));

    private sealed record TrendRow(DateOnly ReadDate, string Status, string ChannelCode, long N, decimal? Total);

    private sealed record GotRow(string ServiceType, string Status, long N);

    private sealed record DistrictRow(string Code, string Name, long Expected, long Final);

    private sealed record AgeRow(string Severity, DateTime CreatedAtUtc);
}

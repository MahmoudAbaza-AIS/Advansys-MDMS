using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Messaging;
using Advansys.Mdms.Domain.Time;

namespace Advansys.Mdms.Application.Features.Reports;

#pragma warning disable CS1591

/// <summary>Meter inventory grouped by service type, configuration and model, with counts per device status.</summary>
public sealed record MeterInventoryRow(
    string ServiceType,
    string Configuration,
    string ConfigurationName,
    string Manufacturer,
    string Model,
    long Total,
    long Active,
    long InStock,
    long Removed,
    long Faulty,
    long Retired);

[RequiresPermission(Perm.ReportView)]
public sealed record MeterInventoryReport : IQuery<IReadOnlyList<MeterInventoryRow>>;

/// <summary>Interface messages of one interface in the period, by outcome.</summary>
public sealed record InterfaceActivityRow(
    string InterfaceCode,
    string Name,
    string Direction,
    long Messages,
    long Accepted,
    long Held,
    long Rejected,
    long Duplicate,
    long Sent,
    long Delivered,
    long Failed,
    long Dead,
    long Info);

[RequiresPermission(Perm.ReportView)]
public sealed record InterfaceActivityReport(DateOnly From, DateOnly To) : IQuery<IReadOnlyList<InterfaceActivityRow>>, IValidatable
{
    public IEnumerable<FieldError> Validate() => ReportRange.Check(this.From, this.To);
}

/// <summary>A channel-day that holds estimated or edited intervals.</summary>
public sealed record EstimatedEditedRow(
    string MeterNo,
    string ServiceType,
    string Channel,
    DateOnly Date,
    int Estimated,
    int Edited,
    string? Method,
    string Status,
    short Version);

[RequiresPermission(Perm.ReportView)]
public sealed record EstimatedEditedReport(DateOnly From, DateOnly To) : IQuery<IReadOnlyList<EstimatedEditedRow>>, IValidatable
{
    public IEnumerable<FieldError> Validate() => ReportRange.Check(this.From, this.To);
}

#pragma warning restore CS1591

internal sealed class ParityReportHandlers(IUnitOfWork uow, ISettings settings) :
    IRequestHandler<MeterInventoryReport, IReadOnlyList<MeterInventoryRow>>,
    IRequestHandler<InterfaceActivityReport, IReadOnlyList<InterfaceActivityRow>>,
    IRequestHandler<EstimatedEditedReport, IReadOnlyList<EstimatedEditedRow>>
{
    public async Task<IReadOnlyList<MeterInventoryRow>> Handle(MeterInventoryReport request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QueryAsync<MeterInventoryRow>(
            "SELECT d.service_type, c.code AS configuration, c.name AS configuration_name, d.manufacturer, d.model, COUNT(*) AS total, " +
            "SUM(CASE WHEN d.status = 'INSTALLED' THEN 1 ELSE 0 END) AS active, " +
            "SUM(CASE WHEN d.status = 'IN_STOCK' THEN 1 ELSE 0 END) AS in_stock, " +
            "SUM(CASE WHEN d.status = 'REMOVED' THEN 1 ELSE 0 END) AS removed, " +
            "SUM(CASE WHEN d.status = 'FAULTY' THEN 1 ELSE 0 END) AS faulty, " +
            "SUM(CASE WHEN d.status = 'RETIRED' THEN 1 ELSE 0 END) AS retired " +
            "FROM mdm.device d JOIN mdm.device_config c ON c.id = d.device_config_id " +
            "GROUP BY d.service_type, c.code, c.name, d.manufacturer, d.model " +
            "ORDER BY d.service_type, c.code, d.manufacturer, d.model",
            null, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<InterfaceActivityRow>> Handle(InterfaceActivityReport request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var cal = LocalCalendar.ForId(await settings.GetAsync("display.time_zone", LocalCalendar.DefaultTimeZoneId, cancellationToken).ConfigureAwait(false));
        var from = cal.StartUtc(request.From);
        var to = cal.StartUtc(request.To.AddDays(1));
        static string Count(string outcome) => $"SUM(CASE WHEN m.outcome = '{outcome}' THEN 1 ELSE 0 END)";
        return await s.QueryAsync<InterfaceActivityRow>(
            "SELECT d.code AS interface_code, d.name, d.direction, COUNT(m.id) AS messages, " +
            $"{Count("ACCEPTED")} AS accepted, {Count("HELD")} AS held, {Count("REJECTED")} AS rejected, {Count("DUPLICATE")} AS duplicate, " +
            $"{Count("SENT")} AS sent, {Count("DELIVERED")} AS delivered, {Count("FAILED")} AS failed, {Count("DEAD")} AS dead, {Count("INFO")} AS info " +
            "FROM mdm.interface_def d LEFT JOIN mdm.interface_message m ON m.interface_code = d.code AND m.created_at_utc >= @f AND m.created_at_utc < @t " +
            "GROUP BY d.code, d.name, d.direction ORDER BY d.code",
            new { f = from, t = to }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<EstimatedEditedRow>> Handle(EstimatedEditedReport request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QueryAsync<EstimatedEditedRow>(
            "SELECT dv.meter_no, dv.service_type, mc.channel_code AS channel, md.read_date AS date, md.estimated_count AS estimated, md.edited_count AS edited, " +
            "md.est_method AS method, md.status, md.version_no AS version " +
            "FROM mdm.measurement_day md JOIN mdm.measuring_component mc ON mc.id = md.mc_id JOIN mdm.device dv ON dv.id = mc.device_id " +
            "WHERE md.read_date >= @f AND md.read_date <= @t AND md.channel_kind = 'I' AND (md.estimated_count > 0 OR md.edited_count > 0) " +
            "ORDER BY md.read_date DESC, dv.meter_no, mc.channel_code",
            new { f = request.From, t = request.To }, cancellationToken).ConfigureAwait(false);
    }
}

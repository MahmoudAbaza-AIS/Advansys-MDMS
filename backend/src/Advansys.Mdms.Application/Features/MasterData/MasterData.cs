using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Messaging;
using Advansys.Mdms.Domain.Time;

namespace Advansys.Mdms.Application.Features.MasterData;

#pragma warning disable CS1591 // request/response records are documented by the API reference

// ---------- Lookups and reference data ----------
public sealed record Lookup(string Code, string Name);

public sealed record LookupsResponse(IReadOnlyList<Lookup> Districts, IReadOnlyList<Lookup> Tariffs, IReadOnlyList<Lookup> Configs, IReadOnlyList<Lookup> Uoms, IReadOnlyList<Lookup> TouSchedules, string TimeZone);

[RequiresPermission(Perm.MdView)]
public sealed record GetLookups : IQuery<LookupsResponse>;

public sealed record DistrictDto(long Id, string Code, string Name, string Governorate, bool IsActive);

[RequiresPermission(Perm.MdEdit)]
public sealed record SaveDistrict(string Code, string Name, string Governorate, bool IsActive = true) : ICommand<long>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (string.IsNullOrWhiteSpace(this.Code) || this.Code.Length > 20) { yield return new("code", "invalid", "Code is required (max 20)."); }
        if (string.IsNullOrWhiteSpace(this.Name)) { yield return new("name", "required", "Name is required."); }
        if (string.IsNullOrWhiteSpace(this.Governorate)) { yield return new("governorate", "required", "Governorate is required."); }
    }
}

[RequiresPermission(Perm.MdEdit)]
public sealed record SaveTariff(string Code, string Name, string ServiceType, bool IsActive = true) : ICommand<string>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (string.IsNullOrWhiteSpace(this.Code) || this.Code.Length > 20) { yield return new("code", "invalid", "Code is required (max 20)."); }
        if (string.IsNullOrWhiteSpace(this.Name)) { yield return new("name", "required", "Name is required."); }
        if (this.ServiceType is not ("E" or "W")) { yield return new("serviceType", "invalid", "Service type must be E or W."); }
    }
}

// ---------- Accounts ----------
public sealed record AccountDto(long Id, string AccountNo, string? CustomerName, string? Phone, string? Email, string CustomerClass, string Status, string Source, int RowVersion, bool Masked);

[RequiresPermission(Perm.MdView)]
public sealed record ListAccounts : PageQuery, IQuery<Paged<AccountDto>>;

[RequiresPermission(Perm.MdView)]
public sealed record GetAccount(long Id) : IQuery<AccountDto>;

[RequiresPermission(Perm.MdEdit)]
public sealed record SaveAccount(long? Id, AccountInput Account, int? RowVersion) : ICommand<long>, IValidatable
{
    public IEnumerable<FieldError> Validate() => MasterDataStore.Validate(this.Account);
}

// ---------- Service points ----------
public sealed record ServicePointDto(long Id, string SpNo, string ServiceType, string PremiseClass, string DistrictCode, string? AddressLine, decimal? Latitude, decimal? Longitude, string TariffCode, string? AccountNo, string Status, string Source, string? MeterNo, int RowVersion, bool Masked = false, string? CustomerName = null);

[RequiresPermission(Perm.MdView)]
public sealed record ListServicePoints : PageQuery, IQuery<Paged<ServicePointDto>>
{
    public string? ServiceType { get; init; }

    public string? DistrictCode { get; init; }

    public string? Status { get; init; }
}

[RequiresPermission(Perm.MdView)]
public sealed record GetServicePoint(long Id) : IQuery<ServicePointDto>;

[RequiresPermission(Perm.MdEdit)]
public sealed record SaveServicePoint(long? Id, ServicePointInput ServicePoint, int? RowVersion) : ICommand<long>, IValidatable
{
    // An edit without the address is allowed: users without pii.view cannot see it, and the stored address is kept.
    public IEnumerable<FieldError> Validate() => MasterDataStore.Validate(this.Id is not null && string.IsNullOrWhiteSpace(this.ServicePoint.AddressLine) ? this.ServicePoint with { AddressLine = "(kept)" } : this.ServicePoint);
}

// ---------- Devices ----------
public sealed record DeviceDto(long Id, string MeterNo, string ServiceType, string ConfigCode, string Manufacturer, string Model, string SerialNo, string? Firmware, string Status, string Source, DateTime? CommissionedAtUtc, string? SpNo, int RowVersion, string? D1Status = null);

public sealed record ChannelDto(long Id, string McCode, string ChannelCode, string UomCode, string ChannelKind, short? IntervalMinutes, decimal? DialMax, bool IsActive);

public sealed record DeviceDetail(DeviceDto Device, IReadOnlyList<ChannelDto> Channels, IReadOnlyList<InstallationDto> Installations);

[RequiresPermission(Perm.MdView)]
public sealed record ListDevices : PageQuery, IQuery<Paged<DeviceDto>>
{
    public string? ServiceType { get; init; }

    public string? Status { get; init; }
}

[RequiresPermission(Perm.MdView)]
public sealed record GetDevice(long Id) : IQuery<DeviceDetail>;

[RequiresPermission(Perm.MdEdit)]
public sealed record SaveDevice(long? Id, DeviceInput Device, int? RowVersion) : ICommand<long>, IValidatable
{
    public IEnumerable<FieldError> Validate() => MasterDataStore.Validate(this.Device);
}

public sealed record ConfigDto(long Id, string Code, string Name, string ServiceType, bool IsActive, IReadOnlyList<ConfigChannelDto> Channels, long MeterCount = 0, long ComponentCount = 0);

public sealed record ConfigChannelDto(long Id, string ChannelCode, string MeasurementType, string UomCode, string ChannelKind, short? IntervalMinutes, decimal? DialMax);

[RequiresPermission(Perm.MdView)]
public sealed record ListConfigs : IQuery<IReadOnlyList<ConfigDto>>;

// ---------- Installations ----------
public sealed record InstallationDto(long Id, string MeterNo, string SpNo, string EventType, DateTime EffectiveFromUtc, DateTime? EffectiveToUtc, decimal? StartRead, decimal? EndRead, string? ReplacedMeterNo, string? InstallReason, string? RemovalReason, string? CreatedBy, DateTime CreatedAtUtc);

[RequiresPermission(Perm.MdView)]
public sealed record ListInstallations(string? MeterNo, string? SpNo) : IQuery<IReadOnlyList<InstallationDto>>;

/// <summary>Paged installation events (prototype Installations list): State = current | ended; EventType = INSTALL | EXCHANGE; Q matches meter or service point.</summary>
[RequiresPermission(Perm.MdView)]
public sealed record SearchInstallations : PageQuery, IQuery<Paged<InstallationDto>>
{
    public string? State { get; init; }

    public string? EventType { get; init; }
}

[RequiresPermission(Perm.InstEdit)]
public sealed record InstallMeter(InstallInput Install) : ICommand<long>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (string.IsNullOrWhiteSpace(this.Install.MeterNo)) { yield return new("meterNo", "required", "Meter is required."); }
        if (string.IsNullOrWhiteSpace(this.Install.SpNo)) { yield return new("spNo", "required", "Service point is required."); }
    }
}

[RequiresPermission(Perm.InstEdit)]
public sealed record RemoveMeter(long InstallationId, DateTime EffectiveToUtc, decimal? EndRead, string? Reason) : ICommand<bool>;

[RequiresPermission(Perm.InstEdit)]
public sealed record ExchangeMeter(string OldMeterNo, string NewMeterNo, DateTime EffectiveAtUtc, decimal? OldEndRead, decimal? NewStartRead, string? Reason) : ICommand<long>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (string.IsNullOrWhiteSpace(this.OldMeterNo)) { yield return new("oldMeterNo", "required", "Old meter is required."); }
        if (string.IsNullOrWhiteSpace(this.NewMeterNo)) { yield return new("newMeterNo", "required", "New meter is required."); }
        if (string.Equals(this.OldMeterNo, this.NewMeterNo, StringComparison.Ordinal)) { yield return new("newMeterNo", "invalid", "New meter must differ from the old meter."); }
    }
}

#pragma warning restore CS1591

internal sealed class MasterDataHandlers(IUnitOfWork uow, ICurrentUser me, IAuditWriter audit, ISettings settings, TimeProvider clock) :
    IRequestHandler<GetLookups, LookupsResponse>,
    IRequestHandler<SaveDistrict, long>,
    IRequestHandler<SaveTariff, string>,
    IRequestHandler<ListAccounts, Paged<AccountDto>>,
    IRequestHandler<GetAccount, AccountDto>,
    IRequestHandler<SaveAccount, long>,
    IRequestHandler<ListServicePoints, Paged<ServicePointDto>>,
    IRequestHandler<GetServicePoint, ServicePointDto>,
    IRequestHandler<SaveServicePoint, long>,
    IRequestHandler<ListDevices, Paged<DeviceDto>>,
    IRequestHandler<GetDevice, DeviceDetail>,
    IRequestHandler<SaveDevice, long>,
    IRequestHandler<ListConfigs, IReadOnlyList<ConfigDto>>,
    IRequestHandler<ListInstallations, IReadOnlyList<InstallationDto>>,
    IRequestHandler<SearchInstallations, Paged<InstallationDto>>,
    IRequestHandler<InstallMeter, long>,
    IRequestHandler<RemoveMeter, bool>,
    IRequestHandler<ExchangeMeter, long>
{
    private const string AccountCols = "id, account_no, customer_name, phone, email, customer_class, status, source, row_version";
    private const string SpSelect = "sp.id, sp.sp_no, sp.service_type, sp.premise_class, d.code AS district_code, sp.address_line, sp.latitude, sp.longitude, sp.tariff_code, a.account_no, sp.status, sp.source, " +
        "(SELECT dv.meter_no FROM mdm.install_event ie JOIN mdm.device dv ON dv.id = ie.device_id WHERE ie.service_point_id = sp.id AND ie.effective_to_utc IS NULL) AS meter_no, sp.row_version, a.customer_name";
    private const string SpFrom = "FROM mdm.service_point sp JOIN mdm.district d ON d.id = sp.district_id LEFT JOIN mdm.account a ON a.id = sp.account_id";
    private const string DevSelect = "dv.id, dv.meter_no, dv.service_type, c.code AS config_code, dv.manufacturer, dv.model, dv.serial_no, dv.firmware, dv.status, dv.source, dv.commissioned_at_utc, " +
        "(SELECT sp.sp_no FROM mdm.install_event ie JOIN mdm.service_point sp ON sp.id = ie.service_point_id WHERE ie.device_id = dv.id AND ie.effective_to_utc IS NULL) AS sp_no, dv.row_version";
    private const string DevFrom = "FROM mdm.device dv JOIN mdm.device_config c ON c.id = dv.device_config_id";
    private const string InstSelect = "SELECT ie.id, dv.meter_no, sp.sp_no, ie.event_type, ie.effective_from_utc, ie.effective_to_utc, ie.start_read, ie.end_read, rd.meter_no AS replaced_meter_no, ie.install_reason, ie.removal_reason, ie.created_by, ie.created_at_utc " +
        "FROM mdm.install_event ie JOIN mdm.device dv ON dv.id = ie.device_id JOIN mdm.service_point sp ON sp.id = ie.service_point_id LEFT JOIN mdm.device rd ON rd.id = ie.replaced_device_id";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<LookupsResponse> Handle(GetLookups request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var t = true;
        return new LookupsResponse(
            await s.QueryAsync<Lookup>("SELECT code, name FROM mdm.district WHERE is_active = @t ORDER BY code", new { t }, cancellationToken).ConfigureAwait(false),
            await s.QueryAsync<Lookup>("SELECT code, name FROM mdm.tariff WHERE is_active = @t ORDER BY code", new { t }, cancellationToken).ConfigureAwait(false),
            await s.QueryAsync<Lookup>("SELECT code, name FROM mdm.device_config WHERE is_active = @t ORDER BY code", new { t }, cancellationToken).ConfigureAwait(false),
            await s.QueryAsync<Lookup>("SELECT code, name FROM mdm.uom ORDER BY code", null, cancellationToken).ConfigureAwait(false),
            await s.QueryAsync<Lookup>("SELECT code, name FROM mdm.tou_schedule WHERE is_active = @t ORDER BY code", new { t }, cancellationToken).ConfigureAwait(false),
            await settings.GetAsync("display.time_zone", Domain.Time.LocalCalendar.DefaultTimeZoneId, cancellationToken).ConfigureAwait(false));
    }

    public async Task<long> Handle(SaveDistrict request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var id = await s.ScalarAsync<long?>("SELECT id FROM mdm.district WHERE code = @c", new { c = request.Code.Trim() }, cancellationToken).ConfigureAwait(false);
        if (id is null)
        {
            id = await s.InsertReturningIdAsync("INSERT INTO mdm.district (code, name, governorate, is_active) VALUES (@c, @n, @g, @a)", "id", new { c = request.Code.Trim(), n = request.Name.Trim(), g = request.Governorate.Trim(), a = request.IsActive }, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await s.ExecuteAsync("UPDATE mdm.district SET name = @n, governorate = @g, is_active = @a WHERE id = @id", new { n = request.Name.Trim(), g = request.Governorate.Trim(), a = request.IsActive, id }, cancellationToken).ConfigureAwait(false);
        }

        audit.Record("DISTRICT_SAVED", "district", MasterDataStore.Id(id.Value), after: request);
        return id.Value;
    }

    public async Task<string> Handle(SaveTariff request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var n = await s.ExecuteAsync("UPDATE mdm.tariff SET name = @n, service_type = @st, is_active = @a WHERE code = @c", new { c = request.Code.Trim(), n = request.Name.Trim(), st = request.ServiceType, a = request.IsActive }, cancellationToken).ConfigureAwait(false);
        if (n == 0)
        {
            await s.ExecuteAsync("INSERT INTO mdm.tariff (code, name, service_type, is_active) VALUES (@c, @n, @st, @a)", new { c = request.Code.Trim(), n = request.Name.Trim(), st = request.ServiceType, a = request.IsActive }, cancellationToken).ConfigureAwait(false);
        }

        audit.Record("TARIFF_SAVED", "tariff", request.Code, after: request);
        return request.Code;
    }

    public async Task<Paged<AccountDto>> Handle(ListAccounts request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var args = new Dictionary<string, object?> { ["q"] = TypedNull.Of(request.Like) };
        var where = "FROM mdm.account WHERE (@q IS NULL OR LOWER(account_no) LIKE @q" + (me.Has(Perm.PiiView) ? " OR LOWER(customer_name) LIKE @q)" : ")");
        var page = await Sql.PageAsync<AccountRaw>(s, AccountCols, where, "account_no", args, request, cancellationToken).ConfigureAwait(false);
        return new Paged<AccountDto>(page.Items.Select(this.Mask).ToList(), page.Total, page.Page, page.Size);
    }

    public async Task<AccountDto> Handle(GetAccount request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var row = await s.QuerySingleOrDefaultAsync<AccountRaw>($"SELECT {AccountCols} FROM mdm.account WHERE id = @id", new { id = request.Id }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Account");
        return this.Mask(row);
    }

    public async Task<long> Handle(SaveAccount request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        await CheckVersionAsync(s, "mdm.account", "account_no", request.Id, request.Account.AccountNo, request.RowVersion, cancellationToken).ConfigureAwait(false);
        var (id, result, before) = await MasterDataStore.UpsertAsync(s, request.Account, "MANUAL", me.Username, this.Now, cancellationToken).ConfigureAwait(false);
        if (result != UpsertResult.Unchanged)
        {
            audit.Record(result == UpsertResult.Created ? "ACCOUNT_CREATED" : "ACCOUNT_UPDATED", "account", MasterDataStore.Id(id), before, request.Account);
        }

        return id;
    }

    public async Task<Paged<ServicePointDto>> Handle(ListServicePoints request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var args = new Dictionary<string, object?> { ["q"] = TypedNull.Of(request.Like), ["st"] = TypedNull.Of(request.ServiceType), ["dc"] = TypedNull.Of(request.DistrictCode), ["status"] = TypedNull.Of(request.Status) };
        // Text matches the service point, its current meter and (only with pii.view) the customer name and address.
        var pii = me.Has(Perm.PiiView) ? " OR LOWER(a.customer_name) LIKE @q OR LOWER(sp.address_line) LIKE @q" : string.Empty;
        var page = await Sql.PageAsync<ServicePointDto>(
            s, SpSelect,
            SpFrom + " WHERE (@q IS NULL OR LOWER(sp.sp_no) LIKE @q OR EXISTS (SELECT 1 FROM mdm.install_event ie2 JOIN mdm.device dv2 ON dv2.id = ie2.device_id WHERE ie2.service_point_id = sp.id AND ie2.effective_to_utc IS NULL AND LOWER(dv2.meter_no) LIKE @q)" + pii + ") " +
            "AND (@st IS NULL OR sp.service_type = @st) AND (@dc IS NULL OR d.code = @dc) AND (@status IS NULL OR sp.status = @status)",
            "sp.sp_no", args, request, cancellationToken).ConfigureAwait(false);
        return new Paged<ServicePointDto>(page.Items.Select(this.Mask).ToList(), page.Total, page.Page, page.Size);
    }

    public async Task<ServicePointDto> Handle(GetServicePoint request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var row = await s.QuerySingleOrDefaultAsync<ServicePointDto>($"SELECT {SpSelect} {SpFrom} WHERE sp.id = @id", new { id = request.Id }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Service point");
        return this.Mask(row);
    }

    public async Task<long> Handle(SaveServicePoint request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        await CheckVersionAsync(s, "mdm.service_point", "sp_no", request.Id, request.ServicePoint.SpNo, request.RowVersion, cancellationToken).ConfigureAwait(false);
        var input = request.ServicePoint;
        if (request.Id is { } existingId && (!me.Has(Perm.PiiView) || string.IsNullOrWhiteSpace(input.AddressLine)))
        {
            // Personal data the caller cannot see (or did not send) is kept as stored.
            var kept = await s.QuerySingleOrDefaultAsync<KeptPii>("SELECT address_line, latitude, longitude FROM mdm.service_point WHERE id = @id", new { id = existingId }, cancellationToken).ConfigureAwait(false);
            if (kept is not null)
            {
                input = input with { AddressLine = kept.AddressLine, Latitude = kept.Latitude, Longitude = kept.Longitude };
            }
        }

        var (id, result, before) = await MasterDataStore.UpsertAsync(s, input, "MANUAL", me.Username, this.Now, cancellationToken).ConfigureAwait(false);
        if (result != UpsertResult.Unchanged)
        {
            audit.Record(result == UpsertResult.Created ? "SERVICE_POINT_CREATED" : "SERVICE_POINT_UPDATED", "service_point", MasterDataStore.Id(id), before, request.ServicePoint);
        }

        return id;
    }

    public async Task<Paged<DeviceDto>> Handle(ListDevices request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var args = new Dictionary<string, object?> { ["q"] = TypedNull.Of(request.Like), ["st"] = TypedNull.Of(request.ServiceType), ["status"] = TypedNull.Of(request.Status) };
        var page = await Sql.PageAsync<DeviceDto>(
            s, DevSelect, DevFrom + " WHERE (@q IS NULL OR LOWER(dv.meter_no) LIKE @q OR LOWER(dv.serial_no) LIKE @q) AND (@st IS NULL OR dv.service_type = @st) AND (@status IS NULL OR dv.status = @status)",
            "dv.meter_no", args, request, cancellationToken).ConfigureAwait(false);
        if (page.Items.Count == 0)
        {
            return page;
        }

        // D-1 data status of the primary channel (prototype "D-1 data" column): FINAL, PENDING or none (missing).
        var cal = LocalCalendar.ForId(await settings.GetAsync("display.time_zone", LocalCalendar.DefaultTimeZoneId, cancellationToken).ConfigureAwait(false));
        var d1 = cal.LocalDateOf(this.Now).AddDays(-1);
        var statuses = await s.QueryAsync<D1Row>(
            "SELECT mc.device_id, md.status FROM mdm.measuring_component mc JOIN mdm.measurement_day md ON md.mc_id = mc.id AND md.read_date = @d WHERE mc.device_id IN (@ids) AND mc.channel_code IN ('E_AI', 'W_VOL')",
            new { d = d1, ids = page.Items.Select(i => i.Id).ToArray() }, cancellationToken).ConfigureAwait(false);
        var byDevice = statuses.GroupBy(x => x.DeviceId).ToDictionary(g => g.Key, g => g.First().Status);
        return page with { Items = page.Items.Select(i => i with { D1Status = byDevice.TryGetValue(i.Id, out var st) ? st : null }).ToList() };
    }

    public async Task<DeviceDetail> Handle(GetDevice request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var dev = await s.QuerySingleOrDefaultAsync<DeviceDto>($"SELECT {DevSelect} {DevFrom} WHERE dv.id = @id", new { id = request.Id }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Device");
        var channels = await s.QueryAsync<ChannelDto>(
            "SELECT id, mc_code, channel_code, uom_code, channel_kind, interval_minutes, dial_max, is_active FROM mdm.measuring_component WHERE device_id = @id ORDER BY channel_code", new { id = request.Id }, cancellationToken).ConfigureAwait(false);
        var inst = await s.QueryAsync<InstallationDto>($"{InstSelect} WHERE ie.device_id = @id OR ie.replaced_device_id = @id ORDER BY ie.effective_from_utc", new { id = request.Id }, cancellationToken).ConfigureAwait(false);
        return new DeviceDetail(dev, channels, inst);
    }

    public async Task<long> Handle(SaveDevice request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        await CheckVersionAsync(s, "mdm.device", "meter_no", request.Id, request.Device.MeterNo, request.RowVersion, cancellationToken).ConfigureAwait(false);
        var (id, result, before) = await MasterDataStore.UpsertAsync(s, request.Device, "MANUAL", me.Username, this.Now, cancellationToken).ConfigureAwait(false);
        if (result != UpsertResult.Unchanged)
        {
            audit.Record(result == UpsertResult.Created ? "DEVICE_CREATED" : "DEVICE_UPDATED", "device", MasterDataStore.Id(id), before, request.Device);
        }

        return id;
    }

    public async Task<IReadOnlyList<ConfigDto>> Handle(ListConfigs request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var configs = await s.QueryAsync<ConfigHead>("SELECT id, code, name, service_type, is_active FROM mdm.device_config ORDER BY code", null, cancellationToken).ConfigureAwait(false);
        var channels = await s.QueryAsync<ConfigChannelRow>("SELECT id, device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, dial_max FROM mdm.config_channel ORDER BY device_config_id, sort_no", null, cancellationToken).ConfigureAwait(false);
        var counts = await s.QueryAsync<ConfigCountRow>(
            "SELECT dv.device_config_id, COUNT(DISTINCT dv.id) AS meters, COUNT(mc.id) AS components FROM mdm.device dv LEFT JOIN mdm.measuring_component mc ON mc.device_id = dv.id GROUP BY dv.device_config_id",
            null, cancellationToken).ConfigureAwait(false);
        return configs.Select(c =>
        {
            var n = counts.FirstOrDefault(x => x.DeviceConfigId == c.Id);
            return new ConfigDto(c.Id, c.Code, c.Name, c.ServiceType, c.IsActive, channels.Where(x => x.DeviceConfigId == c.Id).Select(x => new ConfigChannelDto(x.Id, x.ChannelCode, x.MeasurementType, x.UomCode, x.ChannelKind, x.IntervalMinutes, x.DialMax)).ToList(), n?.Meters ?? 0, n?.Components ?? 0);
        }).ToList();
    }

    public async Task<IReadOnlyList<InstallationDto>> Handle(ListInstallations request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await s.QueryAsync<InstallationDto>(
            $"{InstSelect} WHERE (@m IS NULL OR dv.meter_no = @m OR rd.meter_no = @m) AND (@sp IS NULL OR sp.sp_no = @sp) ORDER BY ie.effective_from_utc DESC",
            new { m = request.MeterNo, sp = request.SpNo }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Paged<InstallationDto>> Handle(SearchInstallations request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var state = request.State switch { "current" => " AND ie.effective_to_utc IS NULL", "ended" => " AND ie.effective_to_utc IS NOT NULL", _ => string.Empty };
        var args = new Dictionary<string, object?> { ["et"] = TypedNull.Of(request.EventType), ["q"] = TypedNull.Of(request.Like) };
        var from = InstSelect[(InstSelect.IndexOf(" FROM ", StringComparison.Ordinal) + 1)..];
        var cols = InstSelect["SELECT ".Length..InstSelect.IndexOf(" FROM ", StringComparison.Ordinal)];
        return await Sql.PageAsync<InstallationDto>(
            s, cols,
            from + " WHERE (@et IS NULL OR ie.event_type = @et) AND (@q IS NULL OR LOWER(dv.meter_no) LIKE @q OR LOWER(sp.sp_no) LIKE @q)" + state,
            "ie.effective_from_utc DESC, ie.id DESC", args, request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<long> Handle(InstallMeter request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var (id, result) = await MasterDataStore.InstallAsync(s, request.Install, me.Username, this.Now, cancellationToken).ConfigureAwait(false);
        if (result == UpsertResult.Created)
        {
            audit.Record("METER_INSTALLED", "install_event", MasterDataStore.Id(id), after: request.Install);
        }

        return id;
    }

    public async Task<bool> Handle(RemoveMeter request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var deviceId = await s.ScalarAsync<long?>("SELECT device_id FROM mdm.install_event WHERE id = @id", new { id = request.InstallationId }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Installation");
        await MasterDataStore.RemoveAsync(s, deviceId, request.EffectiveToUtc, request.EndRead, request.Reason, "REMOVED", me.Username, this.Now, cancellationToken).ConfigureAwait(false);
        audit.Record("METER_REMOVED", "install_event", MasterDataStore.Id(request.InstallationId), after: request);
        return true;
    }

    public async Task<long> Handle(ExchangeMeter request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var oldId = await s.ScalarAsync<long?>("SELECT id FROM mdm.device WHERE meter_no = @m", new { m = request.OldMeterNo.Trim() }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.Invalid("oldMeterNo", "Unknown meter.");
        var spId = await MasterDataStore.RemoveAsync(s, oldId, request.EffectiveAtUtc, request.OldEndRead, request.Reason ?? "Exchange", "REMOVED", me.Username, this.Now, cancellationToken).ConfigureAwait(false);
        var spNo = await s.ScalarAsync<string>("SELECT sp_no FROM mdm.service_point WHERE id = @id", new { id = spId }, cancellationToken).ConfigureAwait(false);
        var (id, _) = await MasterDataStore.InstallAsync(s, new InstallInput(request.NewMeterNo, spNo!, request.EffectiveAtUtc, request.NewStartRead, request.Reason ?? "Exchange"), me.Username, this.Now, cancellationToken, "EXCHANGE", oldId).ConfigureAwait(false);
        audit.Record("METER_EXCHANGED", "install_event", MasterDataStore.Id(id), after: request);
        return id;
    }

    private static async Task CheckVersionAsync(Advansys.Data.DbSession s, string table, string keyColumn, long? id, string key, int? rowVersion, CancellationToken ct)
    {
        if (id is null)
        {
            return;
        }

        var row = await s.QuerySingleOrDefaultAsync<VersionRow>($"SELECT {keyColumn} AS natural_key, row_version FROM {table} WHERE id = @id", new { id }, ct).ConfigureAwait(false)
            ?? throw AppException.NotFound("Record");
        if (!string.Equals(row.NaturalKey, key.Trim(), StringComparison.Ordinal))
        {
            throw AppException.Invalid(keyColumn, "The business key of an existing record cannot change.");
        }

        if (rowVersion is { } v && v != row.RowVersion)
        {
            throw AppException.Concurrency();
        }
    }

    private AccountDto Mask(AccountRaw r)
    {
        var show = me.Has(Perm.PiiView);
        return new AccountDto(r.Id, r.AccountNo, show ? r.CustomerName : null, show ? r.Phone : null, show ? r.Email : null, r.CustomerClass, r.Status, r.Source, r.RowVersion, !show);
    }

    private ServicePointDto Mask(ServicePointDto r) => me.Has(Perm.PiiView) ? r : r with { AddressLine = null, Latitude = null, Longitude = null, CustomerName = null, Masked = true };

    private sealed record AccountRaw(long Id, string AccountNo, string CustomerName, string? Phone, string? Email, string CustomerClass, string Status, string Source, int RowVersion);

    private sealed record VersionRow(string NaturalKey, int RowVersion);

    private sealed record D1Row(long DeviceId, string Status);

    private sealed record KeptPii(string AddressLine, decimal? Latitude, decimal? Longitude);

    private sealed record ConfigCountRow(long DeviceConfigId, long Meters, long Components);

    private sealed record ConfigHead(long Id, string Code, string Name, string ServiceType, bool IsActive);

    private sealed record ConfigChannelRow(long Id, long DeviceConfigId, string ChannelCode, string MeasurementType, string UomCode, string ChannelKind, short? IntervalMinutes, decimal? DialMax);
}

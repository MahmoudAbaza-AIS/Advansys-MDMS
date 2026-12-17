using System.Globalization;
using Advansys.Data;
using Advansys.Mdms.Application.Common;

namespace Advansys.Mdms.Application.Features.MasterData;

/// <summary>Input for an account (natural key: account number).</summary>
public sealed record AccountInput(string AccountNo, string CustomerName, string? Phone, string? Email, string CustomerClass = "R", string Status = "ACTIVE");

/// <summary>Input for a service point (natural key: service point number).</summary>
public sealed record ServicePointInput(string SpNo, string ServiceType, string DistrictCode, string AddressLine, string TariffCode, string? AccountNo, string PremiseClass = "R", decimal? Latitude = null, decimal? Longitude = null, string Status = "PENDING_INSTALL");

/// <summary>Input for a device (natural key: meter number).</summary>
public sealed record DeviceInput(string MeterNo, string SerialNo, string ConfigCode, string Manufacturer, string Model, string? Firmware = null, string Status = "IN_STOCK");

/// <summary>Input for an installation (natural key: meter + service point + effective from).</summary>
public sealed record InstallInput(string MeterNo, string SpNo, DateTime EffectiveFromUtc, decimal? StartRead = null, string? Reason = null);

/// <summary>Outcome of one upsert.</summary>
public enum UpsertResult
{
    /// <summary>A new row was created.</summary>
    Created,

    /// <summary>An existing row was changed.</summary>
    Updated,

    /// <summary>The existing row already had these values.</summary>
    Unchanged,
}

/// <summary>
/// Validation and idempotent create/update of master data by natural key. Shared by the screens, REST sync (IF-03)
/// and CSV/XLSX imports so the three paths behave identically.
/// </summary>
public static class MasterDataStore
{
    private static readonly string[] ServiceTypes = ["E", "W"];
    private static readonly string[] Classes = ["R", "C", "I", "G"];

    /// <summary>Validates an account.</summary>
    public static IEnumerable<FieldError> Validate(AccountInput a)
    {
        ArgumentNullException.ThrowIfNull(a);
        if (string.IsNullOrWhiteSpace(a.AccountNo) || a.AccountNo.Length > 20)
        {
            yield return new("accountNo", "invalid", "Account number is required (max 20).");
        }

        if (string.IsNullOrWhiteSpace(a.CustomerName) || a.CustomerName.Length > 200)
        {
            yield return new("customerName", "invalid", "Customer name is required (max 200).");
        }

        if (!Classes.Contains(a.CustomerClass))
        {
            yield return new("customerClass", "invalid", "Customer class must be R, C, I or G.");
        }

        if (a.Status is not ("ACTIVE" or "INACTIVE" or "CLOSED"))
        {
            yield return new("status", "invalid", "Status must be ACTIVE, INACTIVE or CLOSED.");
        }

        if (a.Email is { Length: > 0 } e && (!e.Contains('@', StringComparison.Ordinal) || e.Length > 200))
        {
            yield return new("email", "invalid", "E-mail is not valid.");
        }

        if (a.Phone is { Length: > 30 })
        {
            yield return new("phone", "invalid", "Phone is too long (max 30).");
        }
    }

    /// <summary>Validates a service point.</summary>
    public static IEnumerable<FieldError> Validate(ServicePointInput p)
    {
        ArgumentNullException.ThrowIfNull(p);
        if (string.IsNullOrWhiteSpace(p.SpNo) || p.SpNo.Length > 32)
        {
            yield return new("spNo", "invalid", "Service point number is required (max 32).");
        }

        if (!ServiceTypes.Contains(p.ServiceType))
        {
            yield return new("serviceType", "invalid", "Service type must be E or W.");
        }

        if (string.IsNullOrWhiteSpace(p.DistrictCode))
        {
            yield return new("districtCode", "required", "District is required.");
        }

        if (string.IsNullOrWhiteSpace(p.AddressLine) || p.AddressLine.Length > 300)
        {
            yield return new("addressLine", "invalid", "Address is required (max 300).");
        }

        if (string.IsNullOrWhiteSpace(p.TariffCode))
        {
            yield return new("tariffCode", "required", "Tariff is required.");
        }

        if (!Classes.Contains(p.PremiseClass))
        {
            yield return new("premiseClass", "invalid", "Premise class must be R, C, I or G.");
        }

        if (p.Latitude is < -90 or > 90)
        {
            yield return new("latitude", "invalid", "Latitude must be between -90 and 90.");
        }

        if (p.Longitude is < -180 or > 180)
        {
            yield return new("longitude", "invalid", "Longitude must be between -180 and 180.");
        }
    }

    /// <summary>Validates a device.</summary>
    public static IEnumerable<FieldError> Validate(DeviceInput d)
    {
        ArgumentNullException.ThrowIfNull(d);
        if (string.IsNullOrWhiteSpace(d.MeterNo) || d.MeterNo.Length > 32)
        {
            yield return new("meterNo", "invalid", "Meter number is required (max 32).");
        }

        if (string.IsNullOrWhiteSpace(d.SerialNo) || d.SerialNo.Length > 40)
        {
            yield return new("serialNo", "invalid", "Serial number is required (max 40).");
        }

        if (string.IsNullOrWhiteSpace(d.ConfigCode))
        {
            yield return new("configCode", "required", "Configuration is required.");
        }

        if (string.IsNullOrWhiteSpace(d.Manufacturer) || string.IsNullOrWhiteSpace(d.Model))
        {
            yield return new("model", "required", "Manufacturer and model are required.");
        }

        if (d.Status is not ("IN_STOCK" or "INSTALLED" or "REMOVED" or "FAULTY" or "RETIRED"))
        {
            yield return new("status", "invalid", "Unknown device status.");
        }
    }

    /// <summary>Creates or updates an account. Returns the id and what happened.</summary>
    public static async Task<(long Id, UpsertResult Result, object? Before)> UpsertAsync(DbSession s, AccountInput a, string source, string user, DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(a);
        var existing = await s.QuerySingleOrDefaultAsync<AccountRow>(
            "SELECT id, account_no, customer_name, phone, email, customer_class, status FROM mdm.account WHERE account_no = @no", new { no = a.AccountNo.Trim() }, ct).ConfigureAwait(false);
        if (existing is null)
        {
            var id = await s.InsertReturningIdAsync(
                "INSERT INTO mdm.account (account_no, customer_name, phone, email, customer_class, status, source, created_at_utc, created_by) VALUES (@no, @name, @phone, @email, @cls, @st, @src, @now, @by)",
                "id",
                new { no = a.AccountNo.Trim(), name = a.CustomerName.Trim(), phone = Blank(a.Phone), email = Blank(a.Email), cls = a.CustomerClass, st = a.Status, src = source, now, by = user },
                ct).ConfigureAwait(false);
            return (id, UpsertResult.Created, null);
        }

        if (existing.CustomerName == a.CustomerName.Trim() && existing.Phone == Blank(a.Phone) && existing.Email == Blank(a.Email) && existing.CustomerClass == a.CustomerClass && existing.Status == a.Status)
        {
            return (existing.Id, UpsertResult.Unchanged, existing);
        }

        await s.ExecuteAsync(
            "UPDATE mdm.account SET customer_name = @name, phone = @phone, email = @email, customer_class = @cls, status = @st, updated_at_utc = @now, updated_by = @by, row_version = row_version + 1 WHERE id = @id",
            new { name = a.CustomerName.Trim(), phone = Blank(a.Phone), email = Blank(a.Email), cls = a.CustomerClass, st = a.Status, now, by = user, id = existing.Id },
            ct).ConfigureAwait(false);
        return (existing.Id, UpsertResult.Updated, existing);
    }

    /// <summary>Creates or updates a service point (district, tariff and account resolved by code).</summary>
    public static async Task<(long Id, UpsertResult Result, object? Before)> UpsertAsync(DbSession s, ServicePointInput p, string source, string user, DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(p);
        var districtId = await s.ScalarAsync<long?>("SELECT id FROM mdm.district WHERE code = @c", new { c = p.DistrictCode.Trim() }, ct).ConfigureAwait(false)
            ?? throw AppException.Invalid("districtCode", $"Unknown district '{p.DistrictCode}'.");
        var tariff = await s.ScalarAsync<string>("SELECT code FROM mdm.tariff WHERE code = @c AND service_type = @t", new { c = p.TariffCode.Trim(), t = p.ServiceType }, ct).ConfigureAwait(false)
            ?? throw AppException.Invalid("tariffCode", $"Unknown tariff '{p.TariffCode}' for service type {p.ServiceType}.");
        long? accountId = null;
        if (!string.IsNullOrWhiteSpace(p.AccountNo))
        {
            accountId = await s.ScalarAsync<long?>("SELECT id FROM mdm.account WHERE account_no = @a", new { a = p.AccountNo.Trim() }, ct).ConfigureAwait(false)
                ?? throw AppException.Invalid("accountNo", $"Unknown account '{p.AccountNo}'.");
        }

        var existing = await s.QuerySingleOrDefaultAsync<SpRow>(
            "SELECT id, sp_no, service_type, premise_class, district_id, address_line, latitude, longitude, tariff_code, account_id, status FROM mdm.service_point WHERE sp_no = @no", new { no = p.SpNo.Trim() }, ct).ConfigureAwait(false);
        var args = new Dictionary<string, object?>
        {
            ["no"] = TypedNull.Of(p.SpNo.Trim()), ["st"] = TypedNull.Of(p.ServiceType), ["pc"] = TypedNull.Of(p.PremiseClass), ["d"] = TypedNull.Of(districtId), ["addr"] = TypedNull.Of(p.AddressLine.Trim()), ["lat"] = TypedNull.Of(p.Latitude), ["lon"] = TypedNull.Of(p.Longitude),
            ["tar"] = TypedNull.Of(tariff), ["acc"] = TypedNull.Of(accountId), ["status"] = TypedNull.Of(p.Status), ["src"] = TypedNull.Of(source), ["now"] = TypedNull.Of(now), ["by"] = TypedNull.Of(user),
        };
        if (existing is null)
        {
            var id = await s.InsertReturningIdAsync(
                "INSERT INTO mdm.service_point (sp_no, service_type, premise_class, district_id, address_line, latitude, longitude, tariff_code, account_id, status, source, created_at_utc, created_by) VALUES (@no, @st, @pc, @d, @addr, @lat, @lon, @tar, @acc, @status, @src, @now, @by)",
                "id", args, ct).ConfigureAwait(false);
            return (id, UpsertResult.Created, null);
        }

        // The installation lifecycle owns ACTIVE: a sync or import saying PENDING_INSTALL does not undo an installation.
        if (existing.Status == "ACTIVE" && p.Status == "PENDING_INSTALL")
        {
            p = p with { Status = "ACTIVE" };
            args["status"] = TypedNull.Of(p.Status);
        }

        // A service point with a meter installed must stay ACTIVE (prototype rule); remove the meter first.
        if (p.Status != "ACTIVE" && await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.install_event WHERE service_point_id = @id AND effective_to_utc IS NULL", new { id = existing.Id }, ct).ConfigureAwait(false) > 0)
        {
            throw AppException.Invalid("status", "A service point with an installed meter must stay ACTIVE. Remove the meter first.");
        }

        if (existing.ServiceType != p.ServiceType)
        {
            throw AppException.Invalid("serviceType", "The service type of an existing service point cannot change.");
        }

        if (existing.PremiseClass == p.PremiseClass && existing.DistrictId == districtId && existing.AddressLine == p.AddressLine.Trim() && existing.Latitude == p.Latitude
            && existing.Longitude == p.Longitude && existing.TariffCode == tariff && existing.AccountId == accountId && existing.Status == p.Status)
        {
            return (existing.Id, UpsertResult.Unchanged, existing);
        }

        args["id"] = existing.Id;
        await s.ExecuteAsync(
            "UPDATE mdm.service_point SET premise_class = @pc, district_id = @d, address_line = @addr, latitude = @lat, longitude = @lon, tariff_code = @tar, account_id = @acc, status = @status, updated_at_utc = @now, updated_by = @by, row_version = row_version + 1 WHERE id = @id",
            args, ct).ConfigureAwait(false);
        return (existing.Id, UpsertResult.Updated, existing);
    }

    /// <summary>Creates or updates a device. A new device gets one measuring component per configuration channel.</summary>
    public static async Task<(long Id, UpsertResult Result, object? Before)> UpsertAsync(DbSession s, DeviceInput d, string source, string user, DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(d);
        var cfg = await s.QuerySingleOrDefaultAsync<ConfigRow>("SELECT id, code, service_type FROM mdm.device_config WHERE code = @c AND is_active = @t", new { c = d.ConfigCode.Trim(), t = true }, ct).ConfigureAwait(false)
            ?? throw AppException.Invalid("configCode", $"Unknown configuration '{d.ConfigCode}'.");
        var existing = await s.QuerySingleOrDefaultAsync<DeviceRow>(
            "SELECT id, meter_no, serial_no, service_type, device_config_id, manufacturer, model, firmware, status FROM mdm.device WHERE meter_no = @no", new { no = d.MeterNo.Trim() }, ct).ConfigureAwait(false);
        if (existing is null)
        {
            if (d.Status is "INSTALLED" or "REMOVED")
            {
                throw AppException.Invalid("status", "A new meter cannot be INSTALLED or REMOVED: the status follows its installations (record an installation).");
            }

            var dup = await s.ScalarAsync<long?>("SELECT id FROM mdm.device WHERE serial_no = @sn", new { sn = d.SerialNo.Trim() }, ct).ConfigureAwait(false);
            if (dup is not null)
            {
                throw AppException.Invalid("serialNo", $"Serial number '{d.SerialNo}' belongs to another meter.");
            }

            var id = await s.InsertReturningIdAsync(
                "INSERT INTO mdm.device (meter_no, service_type, device_config_id, manufacturer, model, serial_no, firmware, status, source, commissioned_at_utc, created_at_utc, created_by) VALUES (@no, @st, @cfg, @man, @mod, @sn, @fw, @status, @src, @comm, @now, @by)",
                "id",
                new { no = d.MeterNo.Trim(), st = cfg.ServiceType, cfg = cfg.Id, man = d.Manufacturer.Trim(), mod = d.Model.Trim(), sn = d.SerialNo.Trim(), fw = Blank(d.Firmware), status = d.Status, src = source, comm = source == "HES" ? now : (DateTime?)null, now, by = user },
                ct).ConfigureAwait(false);
            await CreateComponentsAsync(s, id, d.MeterNo.Trim(), cfg.Id, ct).ConfigureAwait(false);
            return (id, UpsertResult.Created, null);
        }

        if (existing.DeviceConfigId != cfg.Id)
        {
            throw AppException.Invalid("configCode", "The configuration of an existing meter cannot change (it determines its channels).");
        }

        if (existing.SerialNo == d.SerialNo.Trim() && existing.Manufacturer == d.Manufacturer.Trim() && existing.Model == d.Model.Trim() && existing.Firmware == Blank(d.Firmware))
        {
            return (existing.Id, UpsertResult.Unchanged, existing);
        }

        await s.ExecuteAsync(
            "UPDATE mdm.device SET serial_no = @sn, manufacturer = @man, model = @mod, firmware = @fw, updated_at_utc = @now, updated_by = @by, row_version = row_version + 1 WHERE id = @id",
            new { sn = d.SerialNo.Trim(), man = d.Manufacturer.Trim(), mod = d.Model.Trim(), fw = Blank(d.Firmware), now, by = user, id = existing.Id },
            ct).ConfigureAwait(false);
        return (existing.Id, UpsertResult.Updated, existing);
    }

    /// <summary>Creates the measuring components of a device from its configuration channels.</summary>
    public static async Task CreateComponentsAsync(DbSession s, long deviceId, string meterNo, long configId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        var channels = await s.QueryAsync<ChannelRow>(
            "SELECT id, channel_code, uom_code, channel_kind, interval_minutes, dial_max FROM mdm.config_channel WHERE device_config_id = @c ORDER BY sort_no", new { c = configId }, ct).ConfigureAwait(false);
        foreach (var c in channels)
        {
            await s.ExecuteAsync(
                "INSERT INTO mdm.measuring_component (device_id, config_channel_id, mc_code, channel_code, uom_code, channel_kind, interval_minutes, dial_max, is_active) VALUES (@d, @cc, @code, @ch, @uom, @kind, @im, @dm, @t)",
                new { d = deviceId, cc = c.Id, code = meterNo + "." + c.ChannelCode, ch = c.ChannelCode, uom = c.UomCode, kind = c.ChannelKind, im = c.IntervalMinutes, dm = c.DialMax, t = true },
                ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Installs a meter at a service point from a point in time. Rejects overlaps: the meter or the service point
    /// may have at most one open installation, and the new period may not start before an existing period ends.
    /// Idempotent: the same meter, service point and start time again returns Unchanged.
    /// </summary>
    public static async Task<(long Id, UpsertResult Result)> InstallAsync(DbSession s, InstallInput i, string user, DateTime now, CancellationToken ct, string eventType = "INSTALL", long? replacedDeviceId = null)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(i);
        var dev = await s.QuerySingleOrDefaultAsync<DeviceRow>(
            "SELECT id, meter_no, serial_no, service_type, device_config_id, manufacturer, model, firmware, status FROM mdm.device WHERE meter_no = @m", new { m = i.MeterNo.Trim() }, ct).ConfigureAwait(false)
            ?? throw AppException.Invalid("meterNo", $"Unknown meter '{i.MeterNo}'.");
        var sp = await s.QuerySingleOrDefaultAsync<SpRow>(
            "SELECT id, sp_no, service_type, premise_class, district_id, address_line, latitude, longitude, tariff_code, account_id, status FROM mdm.service_point WHERE sp_no = @p", new { p = i.SpNo.Trim() }, ct).ConfigureAwait(false)
            ?? throw AppException.Invalid("spNo", $"Unknown service point '{i.SpNo}'.");
        var same = await s.ScalarAsync<long?>(
            "SELECT id FROM mdm.install_event WHERE device_id = @d AND service_point_id = @sp AND effective_from_utc = @f", new { d = dev.Id, sp = sp.Id, f = i.EffectiveFromUtc }, ct).ConfigureAwait(false);
        if (same is { } sameId)
        {
            return (sameId, UpsertResult.Unchanged);
        }

        if (dev.ServiceType != sp.ServiceType)
        {
            throw AppException.Conflict("service_type_mismatch", "Meter and service point have different service types.");
        }

        if (i.EffectiveFromUtc > now)
        {
            throw AppException.Invalid("effectiveFromUtc", "The installation date cannot be in the future (after the business date).");
        }

        if (dev.Status is "RETIRED" or "FAULTY")
        {
            throw AppException.Conflict("device_not_installable", $"Meter status {dev.Status} cannot be installed.");
        }

        var overlap = await s.ScalarAsync<long>(
            "SELECT COUNT(*) FROM mdm.install_event WHERE (device_id = @d OR service_point_id = @sp) AND (effective_to_utc IS NULL OR effective_to_utc > @f)",
            new { d = dev.Id, sp = sp.Id, f = i.EffectiveFromUtc }, ct).ConfigureAwait(false);
        if (overlap > 0)
        {
            throw AppException.Conflict("install_overlap", "The meter or the service point already has an installation overlapping this period.");
        }

        var id = await s.InsertReturningIdAsync(
            "INSERT INTO mdm.install_event (device_id, service_point_id, event_type, effective_from_utc, install_reason, replaced_device_id, start_read, created_at_utc, created_by) VALUES (@d, @sp, @et, @f, @r, @rep, @sr, @now, @by)",
            "id",
            new { d = dev.Id, sp = sp.Id, et = eventType, f = i.EffectiveFromUtc, r = Blank(i.Reason), rep = replacedDeviceId, sr = i.StartRead, now, by = user },
            ct).ConfigureAwait(false);
        await s.ExecuteAsync("UPDATE mdm.device SET status = 'INSTALLED', updated_at_utc = @now, updated_by = @by, row_version = row_version + 1 WHERE id = @id", new { now, by = user, id = dev.Id }, ct).ConfigureAwait(false);
        await s.ExecuteAsync("UPDATE mdm.service_point SET status = 'ACTIVE', updated_at_utc = @now, updated_by = @by, row_version = row_version + 1 WHERE id = @id", new { now, by = user, id = sp.Id }, ct).ConfigureAwait(false);
        return (id, UpsertResult.Created);
    }

    /// <summary>Ends the open installation of a meter.</summary>
    public static async Task<long> RemoveAsync(DbSession s, long deviceId, DateTime effectiveToUtc, decimal? endRead, string? reason, string newStatus, string user, DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        var open = await s.QuerySingleOrDefaultAsync<OpenInstall>(
            "SELECT id, service_point_id, effective_from_utc FROM mdm.install_event WHERE device_id = @d AND effective_to_utc IS NULL", new { d = deviceId }, ct).ConfigureAwait(false)
            ?? throw AppException.Conflict("not_installed", "The meter has no open installation.");
        if (effectiveToUtc <= open.EffectiveFromUtc)
        {
            throw AppException.Invalid("effectiveToUtc", "Removal must be after the installation start.");
        }

        if (effectiveToUtc > now)
        {
            throw AppException.Invalid("effectiveToUtc", "The removal date cannot be in the future (after the business date).");
        }

        await s.ExecuteAsync(
            "UPDATE mdm.install_event SET effective_to_utc = @t, end_read = @er, removal_reason = @r, updated_at_utc = @now, updated_by = @by, row_version = row_version + 1 WHERE id = @id",
            new { t = effectiveToUtc, er = endRead, r = Blank(reason), now, by = user, id = open.Id }, ct).ConfigureAwait(false);
        await s.ExecuteAsync("UPDATE mdm.device SET status = @st, updated_at_utc = @now, updated_by = @by, row_version = row_version + 1 WHERE id = @id", new { st = newStatus, now, by = user, id = deviceId }, ct).ConfigureAwait(false);
        return open.ServicePointId;
    }

    private static string? Blank(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    internal sealed record AccountRow(long Id, string AccountNo, string CustomerName, string? Phone, string? Email, string CustomerClass, string Status);

    internal sealed record SpRow(long Id, string SpNo, string ServiceType, string PremiseClass, long DistrictId, string AddressLine, decimal? Latitude, decimal? Longitude, string TariffCode, long? AccountId, string Status);

    internal sealed record DeviceRow(long Id, string MeterNo, string SerialNo, string ServiceType, long DeviceConfigId, string Manufacturer, string Model, string? Firmware, string Status);

    private sealed record ConfigRow(long Id, string Code, string ServiceType);

    private sealed record ChannelRow(long Id, string ChannelCode, string UomCode, string ChannelKind, short? IntervalMinutes, decimal? DialMax);

    private sealed record OpenInstall(long Id, long ServicePointId, DateTime EffectiveFromUtc);

    /// <summary>Formats an id for audit records.</summary>
    public static string Id(long id) => id.ToString(CultureInfo.InvariantCulture);
}

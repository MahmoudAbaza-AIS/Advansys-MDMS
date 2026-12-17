using System.Globalization;
using System.Text;
using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Messaging;
using ClosedXML.Excel;

namespace Advansys.Mdms.Application.Features.MasterData;

#pragma warning disable CS1591

/// <summary>REST synchronisation batch (IF-03). Items are processed in dependency order: accounts, service points, devices, installations.</summary>
[RequiresPermission(Perm.SyncWrite)]
public sealed record SyncMasterData(string? MessageRef, IReadOnlyList<AccountInput>? Accounts, IReadOnlyList<ServicePointInput>? ServicePoints, IReadOnlyList<DeviceInput>? Devices, IReadOnlyList<InstallInput>? Installations) : ICommand<SyncResult>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        var n = (this.Accounts?.Count ?? 0) + (this.ServicePoints?.Count ?? 0) + (this.Devices?.Count ?? 0) + (this.Installations?.Count ?? 0);
        if (n == 0) { yield return new("items", "required", "The batch is empty."); }
        if (n > 5000) { yield return new("items", "too_many", "At most 5000 items per batch."); }
        if (this.MessageRef is { Length: > 64 }) { yield return new("messageRef", "invalid", "Message reference is too long (max 64)."); }
    }
}

public sealed record SyncItemResult(string Entity, string Key, string Outcome, IReadOnlyList<FieldError> Errors);

public sealed record SyncResult(string? MessageRef, string CorrId, int Created, int Updated, int Unchanged, int Rejected, IReadOnlyList<SyncItemResult> Items);

public sealed record ImportJobDto(long Id, string JobNo, string ImportType, string FileFormat, string FileName, string Status, int TotalRows, int OkRows, int CreatedRows, int UpdatedRows, int UnchangedRows, int FailedRows, string CreatedBy, DateTime CreatedAtUtc, DateTime? FinishedAtUtc);

public sealed record ImportErrorDto(int RowNo, string? FieldName, string Message);

public sealed record ImportDetail(ImportJobDto Job, IReadOnlyList<ImportErrorDto> Errors);

/// <summary>Runs a master-data import from a CSV or XLSX file. Valid rows are applied; invalid rows are reported per row, field and reason.</summary>
[RequiresPermission(Perm.ImportRun)]
public sealed record RunImport(string ImportType, string FileName, byte[] Content) : ICommand<ImportDetail>, IValidatable
{
    public IEnumerable<FieldError> Validate()
    {
        if (!ImportFormats.Columns.ContainsKey(this.ImportType)) { yield return new("importType", "invalid", "ACCOUNT, SERVICE_POINT, DEVICE or INSTALL."); }
        if (ImportFormats.FormatOf(this.FileName) is null) { yield return new("file", "invalid", "Upload a .csv or .xlsx file."); }
        if (this.Content is null || this.Content.Length == 0) { yield return new("file", "required", "The file is empty."); }
        if (this.Content is { Length: > 10 * 1024 * 1024 }) { yield return new("file", "too_large", "At most 10 MB."); }
    }
}

[RequiresPermission(Perm.MdView)]
public sealed record ListImports : PageQuery, IQuery<Paged<ImportJobDto>>;

[RequiresPermission(Perm.MdView)]
public sealed record GetImport(long Id) : IQuery<ImportDetail>;

public sealed record FileResult(string FileName, string ContentType, byte[] Content);

[RequiresPermission(Perm.ImportRun)]
public sealed record GetImportTemplate(string ImportType, string Format) : IQuery<FileResult>;

/// <summary>Column layouts of the import files (first row = header; names are case-insensitive).</summary>
public static class ImportFormats
{
    public static IReadOnlyDictionary<string, string[]> Columns { get; } = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["ACCOUNT"] = ["account_no", "customer_name", "phone", "email", "customer_class", "status"],
        ["SERVICE_POINT"] = ["sp_no", "service_type", "district_code", "address_line", "tariff_code", "account_no", "premise_class", "latitude", "longitude"],
        ["DEVICE"] = ["meter_no", "serial_no", "config_code", "manufacturer", "model", "firmware"],
        ["INSTALL"] = ["meter_no", "sp_no", "effective_from_utc", "start_read", "reason"],
    };

    public static IReadOnlyDictionary<string, string[]> Examples { get; } = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["ACCOUNT"] = ["A0000001", "Example Customer", "+20 100 000 0000", "customer@example.invalid", "R", "ACTIVE"],
        ["SERVICE_POINT"] = ["SP0000001", "E", "D01", "1 Example Street", "E-RES", "A0000001", "R", "30.044420", "31.235712"],
        ["DEVICE"] = ["EM900001", "SN-EM900001", "ELEC-1P", "ExampleCo", "X1", "1.0.0"],
        ["INSTALL"] = ["EM900001", "SP0000001", "2026-11-01T00:00:00Z", "0", "New connection"],
    };

    /// <summary>Columns a file may omit (the row parser treats them as optional). Templates still contain them.</summary>
    public static IReadOnlyDictionary<string, string[]> Optional { get; } = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["ACCOUNT"] = ["phone", "email", "customer_class", "status"],
        ["SERVICE_POINT"] = ["account_no", "premise_class", "latitude", "longitude"],
        ["DEVICE"] = ["firmware"],
        ["INSTALL"] = ["start_read", "reason"],
    };

    /// <summary>Accepted alternative header names (for example the HES simulator master-data export uses device_config_code).</summary>
    public static IReadOnlyDictionary<string, string[]> Aliases { get; } = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["config_code"] = ["device_config_code"],
    };

    /// <summary>Whether a header row satisfies a template column (present, present under an alias, or optional).</summary>
    public static bool HasColumn(string importType, string column, IReadOnlyDictionary<string, string> header)
    {
        ArgumentNullException.ThrowIfNull(header);
        return header.ContainsKey(column)
            || (Aliases.TryGetValue(column, out var alias) && alias.Any(header.ContainsKey))
            || (Optional.TryGetValue(importType, out var optional) && optional.Contains(column, StringComparer.Ordinal));
    }

    public static string? FormatOf(string? fileName) => Path.GetExtension(fileName ?? string.Empty).ToUpperInvariant() switch
    {
        ".CSV" => "CSV",
        ".XLSX" => "XLSX",
        _ => null,
    };

    /// <summary>Reads rows as header-keyed dictionaries (row numbers start at 2: row 1 is the header).</summary>
    public static IReadOnlyList<(int RowNo, Dictionary<string, string> Values)> Read(string format, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var rows = new List<(int, Dictionary<string, string>)>();
        if (format == "XLSX")
        {
            using var ms = new MemoryStream(content);
            using var wb = new XLWorkbook(ms);
            var ws = wb.Worksheets.First();
            var used = ws.RangeUsed();
            if (used is null)
            {
                return rows;
            }

            var header = used.FirstRow().Cells().Select(c => c.GetString().Trim().ToLowerInvariant()).ToList();
            foreach (var row in used.RowsUsed().Skip(1))
            {
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < header.Count; i++)
                {
                    var cell = row.Cell(i + 1);
                    map[header[i]] = cell.DataType == XLDataType.DateTime ? cell.GetDateTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture) : cell.GetFormattedString().Trim();
                }

                rows.Add((row.RowNumber(), map));
            }

            return rows;
        }

        var text = Encoding.UTF8.GetString(content).TrimStart('﻿');
        var lines = ParseCsv(text);
        if (lines.Count == 0)
        {
            return rows;
        }

        var head = lines[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        for (var r = 1; r < lines.Count; r++)
        {
            if (lines[r].All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < head.Count; i++)
            {
                map[head[i]] = i < lines[r].Count ? lines[r][i].Trim() : string.Empty;
            }

            rows.Add((r + 1, map));
        }

        return rows;
    }

    /// <summary>RFC 4180 CSV parser (quoted fields, embedded commas, quotes and new lines).</summary>
    public static List<List<string>> ParseCsv(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var result = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"')
            {
                quoted = true;
            }
            else if (c == ',')
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if (c is '\r' or '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                row.Add(field.ToString());
                field.Clear();
                result.Add(row);
                row = [];
            }
            else
            {
                field.Append(c);
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            result.Add(row);
        }

        return result;
    }

    /// <summary>Builds a template file (header + one example row).</summary>
    public static FileResult Template(string type, string format)
    {
        var cols = Columns[type];
        var example = Examples[type];
        var name = $"mdms-import-{type.ToLowerInvariant().Replace('_', '-')}";
        if (format == "XLSX")
        {
            using var wb = new XLWorkbook();
            var ws = wb.AddWorksheet(type);
            for (var i = 0; i < cols.Length; i++)
            {
                ws.Cell(1, i + 1).Value = cols[i];
                ws.Cell(1, i + 1).Style.Font.Bold = true;
                ws.Cell(2, i + 1).SetValue(example[i]);
                ws.Cell(2, i + 1).Style.NumberFormat.Format = "@";
            }

            ws.Columns().AdjustToContents();
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return new FileResult(name + ".xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ms.ToArray());
        }

        var sb = new StringBuilder();
        sb.AppendJoin(',', cols).Append("\r\n").AppendJoin(',', example.Select(Reports.CsvExport.Quote)).Append("\r\n");
        return new FileResult(name + ".csv", "text/csv; charset=utf-8", Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray());
    }
}

#pragma warning restore CS1591

internal sealed class IntakeHandlers(IUnitOfWork uow, ICurrentUser me, IAuditWriter audit, TimeProvider clock) :
    IRequestHandler<SyncMasterData, SyncResult>,
    IRequestHandler<RunImport, ImportDetail>,
    IRequestHandler<ListImports, Paged<ImportJobDto>>,
    IRequestHandler<GetImport, ImportDetail>,
    IRequestHandler<GetImportTemplate, FileResult>
{
    private const string JobCols = "id, job_no, import_type, file_format, file_name, status, total_rows, ok_rows, created_rows, updated_rows, unchanged_rows, failed_rows, created_by, created_at_utc, finished_at_utc";

    public async Task<SyncResult> Handle(SyncMasterData request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow().UtcDateTime;
        var items = new List<SyncItemResult>();
        foreach (var a in request.Accounts ?? [])
        {
            items.Add(await this.ApplyAsync(s, "account", a.AccountNo, MasterDataStore.Validate(a), () => MasterDataStore.UpsertAsync(s, a, "API", me.Username, now, cancellationToken), a, request.MessageRef, now, cancellationToken).ConfigureAwait(false));
        }

        foreach (var p in request.ServicePoints ?? [])
        {
            items.Add(await this.ApplyAsync(s, "service_point", p.SpNo, MasterDataStore.Validate(p), () => MasterDataStore.UpsertAsync(s, p, "API", me.Username, now, cancellationToken), p, request.MessageRef, now, cancellationToken).ConfigureAwait(false));
        }

        foreach (var d in request.Devices ?? [])
        {
            items.Add(await this.ApplyAsync(s, "device", d.MeterNo, MasterDataStore.Validate(d), () => MasterDataStore.UpsertAsync(s, d, "API", me.Username, now, cancellationToken), d, request.MessageRef, now, cancellationToken).ConfigureAwait(false));
        }

        foreach (var i in request.Installations ?? [])
        {
            items.Add(await this.ApplyAsync(
                s, "installation", $"{i.MeterNo}@{i.SpNo}", [],
                async () => { var (id, r) = await MasterDataStore.InstallAsync(s, i, me.Username, now, cancellationToken).ConfigureAwait(false); return (id, r, (object?)null); },
                i, request.MessageRef, now, cancellationToken).ConfigureAwait(false));
        }

        return new SyncResult(request.MessageRef, me.CorrelationId, items.Count(x => x.Outcome == "CREATED"), items.Count(x => x.Outcome == "UPDATED"), items.Count(x => x.Outcome == "UNCHANGED"), items.Count(x => x.Outcome == "REJECTED"), items);
    }

    public async Task<ImportDetail> Handle(RunImport request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow().UtcDateTime;
        var format = ImportFormats.FormatOf(request.FileName)!;
        var jobId = await s.InsertReturningIdAsync(
            "INSERT INTO mdm.import_job (job_no, import_type, file_format, file_name, status, created_by, created_at_utc, corr_id) VALUES (@no, @t, @f, @fn, 'RUNNING', @by, @now, @corr)",
            "id",
            new { no = Numbers.New("IMP", now), t = request.ImportType, f = format, fn = Path.GetFileName(request.FileName), by = me.Username, now, corr = me.CorrelationId },
            cancellationToken).ConfigureAwait(false);
        IReadOnlyList<(int RowNo, Dictionary<string, string> Values)> rows;
        try
        {
            rows = ImportFormats.Read(format, request.Content);
        }
        catch (Exception ex) when (ex is FormatException or InvalidDataException or IOException or ArgumentException or InvalidOperationException)
        {
            await s.ExecuteAsync("INSERT INTO mdm.import_error (import_job_id, row_no, message) VALUES (@j, 0, @m)", new { j = jobId, m = "The file could not be read: " + ex.Message }, cancellationToken).ConfigureAwait(false);
            await s.ExecuteAsync("UPDATE mdm.import_job SET status = 'FAILED', finished_at_utc = @now WHERE id = @id", new { now, id = jobId }, cancellationToken).ConfigureAwait(false);
            return await this.Handle(new GetImport(jobId), cancellationToken).ConfigureAwait(false);
        }

        var expected = ImportFormats.Columns[request.ImportType];
        int created = 0, updated = 0, unchanged = 0, failed = 0;
        var missingCols = rows.Count == 0 ? [] : expected.Where(c => !ImportFormats.HasColumn(request.ImportType, c, rows[0].Values)).ToList();
        if (missingCols.Count > 0)
        {
            await s.ExecuteAsync("INSERT INTO mdm.import_error (import_job_id, row_no, field_name, message) VALUES (@j, 1, @f, @m)", new { j = jobId, f = string.Join(",", missingCols), m = "Missing column(s) in the header row." }, cancellationToken).ConfigureAwait(false);
            failed = rows.Count;
            rows = [];
        }

        foreach (var (rowNo, v) in rows)
        {
            List<FieldError> errors;
            Func<Task<(long, UpsertResult, object?)>>? apply = null;
            try
            {
                (errors, apply) = this.Prepare(s, request.ImportType, v, now, cancellationToken);
            }
            catch (FormatException ex)
            {
                errors = [new FieldError(ex.Message, "invalid", "Value has the wrong format.")];
            }

            if (errors.Count == 0 && apply is not null)
            {
                try
                {
                    var (_, result, _) = await apply().ConfigureAwait(false);
                    created += result == UpsertResult.Created ? 1 : 0;
                    updated += result == UpsertResult.Updated ? 1 : 0;
                    unchanged += result == UpsertResult.Unchanged ? 1 : 0;
                    continue;
                }
                catch (AppException ex)
                {
                    errors = ex.Errors.Count > 0 ? [.. ex.Errors] : [new FieldError(string.Empty, ex.Code, ex.Message)];
                }
            }

            failed++;
            foreach (var e in errors)
            {
                await s.ExecuteAsync("INSERT INTO mdm.import_error (import_job_id, row_no, field_name, message) VALUES (@j, @r, @f, @m)", new { j = jobId, r = rowNo, f = string.IsNullOrEmpty(e.Field) ? null : ToColumn(e.Field), m = e.Message }, cancellationToken).ConfigureAwait(false);
            }
        }

        var total = created + updated + unchanged + failed;
        var status = failed == 0 ? "DONE" : failed == total ? "FAILED" : "PARTIAL";
        await s.ExecuteAsync(
            "UPDATE mdm.import_job SET status = @st, total_rows = @t, ok_rows = @ok, created_rows = @c, updated_rows = @u, unchanged_rows = @un, failed_rows = @f, finished_at_utc = @now WHERE id = @id",
            new { st = status, t = total, ok = created + updated + unchanged, c = created, u = updated, un = unchanged, f = failed, now, id = jobId }, cancellationToken).ConfigureAwait(false);
        audit.Record("IMPORT_RUN", "import_job", jobId.ToString(CultureInfo.InvariantCulture), after: new { request.ImportType, request.FileName, status, created, updated, unchanged, failed });
        return await this.Handle(new GetImport(jobId), cancellationToken).ConfigureAwait(false);
    }

    public async Task<Paged<ImportJobDto>> Handle(ListImports request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        return await Sql.PageAsync<ImportJobDto>(s, JobCols, "FROM mdm.import_job WHERE (@q IS NULL OR LOWER(file_name) LIKE @q OR LOWER(job_no) LIKE @q)", "created_at_utc DESC, id DESC", new Dictionary<string, object?> { ["q"] = TypedNull.Of(request.Like) }, request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ImportDetail> Handle(GetImport request, CancellationToken cancellationToken)
    {
        var s = await uow.SessionAsync(cancellationToken).ConfigureAwait(false);
        var job = await s.QuerySingleOrDefaultAsync<ImportJobDto>($"SELECT {JobCols} FROM mdm.import_job WHERE id = @id", new { id = request.Id }, cancellationToken).ConfigureAwait(false)
            ?? throw AppException.NotFound("Import");
        var errors = await s.QueryAsync<ImportErrorDto>("SELECT row_no, field_name, message FROM mdm.import_error WHERE import_job_id = @id ORDER BY row_no, id", new { id = request.Id }, cancellationToken).ConfigureAwait(false);
        return new ImportDetail(job, errors);
    }

    public Task<FileResult> Handle(GetImportTemplate request, CancellationToken cancellationToken)
    {
        var type = request.ImportType.ToUpperInvariant().Replace('-', '_');
        var format = request.Format.ToUpperInvariant();
        if (!ImportFormats.Columns.ContainsKey(type) || format is not ("CSV" or "XLSX"))
        {
            throw AppException.NotFound("Template");
        }

        return Task.FromResult(ImportFormats.Template(type, format));
    }

    private static string ToColumn(string field) => string.Concat(field.Select((c, i) => char.IsUpper(c) ? (i > 0 ? "_" : string.Empty) + char.ToLowerInvariant(c) : c.ToString()));

    private (List<FieldError> Errors, Func<Task<(long, UpsertResult, object?)>>? Apply) Prepare(DbSession s, string type, Dictionary<string, string> v, DateTime now, CancellationToken ct)
    {
        string Get(string k) => v.TryGetValue(k, out var x) ? x : string.Empty;
        string? Opt(string k) => string.IsNullOrWhiteSpace(Get(k)) ? null : Get(k);
        decimal? Dec(string k) => Opt(k) is { } x ? decimal.Parse(x, NumberStyles.Number, CultureInfo.InvariantCulture) : null;
        switch (type)
        {
            case "ACCOUNT":
                var a = new AccountInput(Get("account_no"), Get("customer_name"), Opt("phone"), Opt("email"), Opt("customer_class") ?? "R", Opt("status") ?? "ACTIVE");
                return (MasterDataStore.Validate(a).ToList(), () => MasterDataStore.UpsertAsync(s, a, "IMPORT", me.Username, now, ct));
            case "SERVICE_POINT":
                decimal? lat, lon;
                try { lat = Dec("latitude"); lon = Dec("longitude"); }
                catch (FormatException) { return ([new FieldError("latitude", "invalid", "Latitude/longitude must be numbers.")], null); }
                var p = new ServicePointInput(Get("sp_no"), Get("service_type"), Get("district_code"), Get("address_line"), Get("tariff_code"), Opt("account_no"), Opt("premise_class") ?? "R", lat, lon);
                return (MasterDataStore.Validate(p).ToList(), () => MasterDataStore.UpsertAsync(s, p, "IMPORT", me.Username, now, ct));
            case "DEVICE":
                var d = new DeviceInput(Get("meter_no"), Get("serial_no"), Opt("config_code") ?? Get("device_config_code"), Get("manufacturer"), Get("model"), Opt("firmware"));
                return (MasterDataStore.Validate(d).ToList(), () => MasterDataStore.UpsertAsync(s, d, "IMPORT", me.Username, now, ct));
            default:
                if (!DateTime.TryParse(Get("effective_from_utc"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var from))
                {
                    return ([new FieldError("effectiveFromUtc", "invalid", "effective_from_utc must be an ISO date-time in UTC.")], null);
                }

                decimal? sr;
                try { sr = Dec("start_read"); }
                catch (FormatException) { return ([new FieldError("startRead", "invalid", "start_read must be a number.")], null); }
                var i = new InstallInput(Get("meter_no"), Get("sp_no"), DateTime.SpecifyKind(from, DateTimeKind.Utc), sr, Opt("reason"));
                var errs = new List<FieldError>();
                if (string.IsNullOrWhiteSpace(i.MeterNo)) { errs.Add(new("meterNo", "required", "meter_no is required.")); }
                if (string.IsNullOrWhiteSpace(i.SpNo)) { errs.Add(new("spNo", "required", "sp_no is required.")); }
                return (errs, async () => { var (id, r) = await MasterDataStore.InstallAsync(s, i, me.Username, now, ct).ConfigureAwait(false); return (id, r, null); });
        }
    }

    private async Task<SyncItemResult> ApplyAsync(DbSession s, string entity, string key, IEnumerable<FieldError> validation, Func<Task<(long Id, UpsertResult Result, object? Before)>> apply, object input, string? messageRef, DateTime now, CancellationToken ct)
    {
        var errors = validation.ToList();
        string outcome;
        if (errors.Count == 0)
        {
            try
            {
                var (id, result, before) = await apply().ConfigureAwait(false);
                outcome = result.ToString().ToUpperInvariant();
                if (result != UpsertResult.Unchanged)
                {
                    audit.Record($"SYNC_{entity.ToUpperInvariant()}_{outcome}", entity, id.ToString(CultureInfo.InvariantCulture), before, input, "IF-03 " + messageRef);
                }
            }
            catch (AppException ex)
            {
                errors = ex.Errors.Count > 0 ? [.. ex.Errors] : [new FieldError(string.Empty, ex.Code, ex.Message)];
                outcome = "REJECTED";
            }
        }
        else
        {
            outcome = "REJECTED";
        }

        await s.ExecuteAsync(
            "INSERT INTO mdm.interface_message (interface_code, message_ref, corr_id, direction, outcome, entity_type, entity_ref, error_text, actor, created_at_utc) VALUES ('IF-03', @ref, @corr, 'I', @o, @et, @er, @t, @a, @now)",
            new
            {
                @ref = messageRef, corr = me.CorrelationId, o = outcome switch { "REJECTED" => "REJECTED", "UNCHANGED" => "DUPLICATE", _ => "ACCEPTED" }, et = entity, er = key.Length > 64 ? key[..64] : key,
                t = errors.Count == 0 ? outcome : string.Join("; ", errors.Select(e => $"{e.Field}: {e.Message}")), a = me.Username, now,
            },
            ct).ConfigureAwait(false);
        return new SyncItemResult(entity, key, outcome, errors);
    }
}

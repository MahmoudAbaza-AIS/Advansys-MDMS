using Advansys.Mdms.Application.Features.Admin;
using Advansys.Mdms.Application.Features.Auth;
using Advansys.Mdms.Application.Features.MasterData;
using Advansys.Mdms.Application.Features.Measurements;
using Advansys.Mdms.Application.Features.Operations;
using Advansys.Mdms.Application.Features.Reports;
using Advansys.Mdms.Application.Features.Search;
using Advansys.Mdms.Application.Features.Usage;
using Advansys.Mdms.Application.Features.Vee;
using Advansys.Mdms.Application.Messaging;
using Microsoft.AspNetCore.Mvc;

namespace Advansys.Mdms.Api.Endpoints;

/// <summary>REST endpoints under /api/v1. Every endpoint sends exactly one request through the mediator.</summary>
public static class Endpoints
{
    /// <summary>Maps all endpoints.</summary>
    public static void MapMdmsApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1");
        MapAuth(api.MapGroup("/auth").WithTags("Auth"));
        MapMasterData(api);
        MapOperations(api);
        MapVee(api);
        MapUsage(api);
        MapReports(api);
        MapAdmin(api.MapGroup("/admin").WithTags("Administration"));
    }

    private static void MapAuth(RouteGroupBuilder g)
    {
        g.MapGet("/config", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetAuthConfig(), ct))).WithSummary("Sign-in configuration (public)");
        g.MapPost("/login", async (Login body, IMediator m, CancellationToken ct) => Outcome(await m.Send(body, ct))).WithSummary("Local sign-in (Jwt mode)");
        g.MapPost("/refresh", async (Refresh body, IMediator m, CancellationToken ct) => Outcome(await m.Send(body, ct))).WithSummary("Rotate the refresh token");
        g.MapPost("/logout", async (Logout body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body, ct))).WithSummary("Revoke the refresh token family");
        g.MapGet("/me", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetMe(), ct))).WithSummary("Signed-in user, roles and effective permissions");
        g.MapPut("/locale", async (SetMyLocale body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body, ct)));
        g.MapPost("/password", async (ChangePassword body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body, ct)));
    }

    private static void MapMasterData(RouteGroupBuilder api)
    {
        var g = api.MapGroup(string.Empty).WithTags("Master data");
        g.MapGet("/lookups", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetLookups(), ct)));
        g.MapPut("/districts", async (SaveDistrict body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body, ct)));
        g.MapPut("/tariffs", async (SaveTariff body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body, ct)));
        g.MapGet("/accounts", async ([AsParameters] ListAccounts q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        g.MapGet("/accounts/{id:long}", async (long id, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetAccount(id), ct)));
        g.MapPost("/accounts", async (SaveAccount body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { Id = null }, ct)));
        g.MapPut("/accounts/{id:long}", async (long id, SaveAccount body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { Id = id }, ct)));
        g.MapGet("/service-points", async ([AsParameters] ListServicePoints q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        g.MapGet("/service-points/{id:long}", async (long id, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetServicePoint(id), ct)));
        g.MapPost("/service-points", async (SaveServicePoint body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { Id = null }, ct)));
        g.MapPut("/service-points/{id:long}", async (long id, SaveServicePoint body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { Id = id }, ct)));
        g.MapGet("/devices", async ([AsParameters] ListDevices q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        g.MapGet("/devices/{id:long}", async (long id, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetDevice(id), ct)));
        g.MapPost("/devices", async (SaveDevice body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { Id = null }, ct)));
        g.MapPut("/devices/{id:long}", async (long id, SaveDevice body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { Id = id }, ct)));
        g.MapGet("/configs", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new ListConfigs(), ct)));
        g.MapGet("/installations", async (string? meterNo, string? spNo, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new ListInstallations(meterNo, spNo), ct)));
        g.MapGet("/installations/search", async ([AsParameters] SearchInstallations q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct))).WithSummary("Paged installation events (state=current|ended, eventType, q)");
        g.MapPost("/installations", async (InstallInput body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new InstallMeter(body), ct)));
        g.MapPost("/installations/{id:long}/remove", async (long id, RemoveMeter body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { InstallationId = id }, ct)));
        g.MapPost("/installations/exchange", async (ExchangeMeter body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body, ct)));

        var i = api.MapGroup("/imports").WithTags("Imports");
        i.MapGet(string.Empty, async ([AsParameters] ListImports q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        i.MapGet("/{id:long}", async (long id, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetImport(id), ct)));
        i.MapGet("/templates/{type}", async (string type, string? format, IMediator m, CancellationToken ct) =>
        {
            var f = await m.Send(new GetImportTemplate(type, format ?? "csv"), ct);
            return TypedResults.File(f.Content, f.ContentType, f.FileName);
        }).WithSummary("Download an import template (format=csv|xlsx)");
        i.MapPost(string.Empty, async (IFormFile file, [FromForm] string importType, IMediator m, CancellationToken ct) =>
        {
            using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);
            return TypedResults.Ok(await m.Send(new RunImport(importType, file.FileName, ms.ToArray()), ct));
        }).DisableAntiforgery().WithSummary("Upload a CSV or XLSX import (multipart: file, importType)");

        api.MapPost("/sync/master-data", async (SyncMasterData body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body, ct)))
            .WithTags("Integration").WithSummary("IF-03 master-data synchronisation (batch upsert by natural keys)");
    }

    private static void MapOperations(RouteGroupBuilder api)
    {
        var ing = api.MapGroup("/ingestion").WithTags("Ingestion");
        ing.MapGet("/imd", async ([AsParameters] ListImd q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        ing.MapGet("/landing", async ([AsParameters] ListLanding q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        ing.MapGet("/backlog", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetBacklog(), ct)));
        ing.MapGet("/imd-in-error", async (string? meterNo, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new ListImdInError(meterNo), ct))).WithSummary("Landing messages of a meter with an open DEV, INST, UOM or CNT exception");
        ing.MapPost("/reprocess", async (Reprocess body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body, ct)));
        ing.MapGet("/imd/{id:long}/{date}", async (long id, DateOnly date, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetImd(id, date), ct))).WithSummary("IMD detail: raw payload, landing message, processing history, exceptions");
        ing.MapGet("/today", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetIngestionToday(), ct))).WithSummary("Today's inbound outcomes and IMD in error");

        var ms = api.MapGroup("/measurements").WithTags("Measurements");
        ms.MapGet(string.Empty, async ([AsParameters] SearchMeasurements q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        ms.MapGet("/{mcId:long}/{date}", async (long mcId, DateOnly date, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetMeasurement(mcId, date), ct)));
        ms.MapGet("/{mcId:long}/daily", async (long mcId, DateOnly from, DateOnly to, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetDaily(mcId, from, to), ct)));
        ms.MapPost("/{mcId:long}/{date}/edit", async (long mcId, DateOnly date, EditIntervals body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { McId = mcId, Date = date }, ct)));
        ms.MapPost("/{mcId:long}/{date}/estimate", async (long mcId, DateOnly date, EstimateIntervals body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { McId = mcId, Date = date }, ct)));
        ms.MapPost("/{mcId:long}/{date}/accept", async (long mcId, DateOnly date, AcceptDay body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { McId = mcId, Date = date }, ct))).WithSummary("Accept a held day as it is");
        ms.MapPost("/{mcId:long}/{date}/reject", async (long mcId, DateOnly date, RejectDay body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { McId = mcId, Date = date }, ct))).WithSummary("Reject a day's data with a reason");

        var ev = api.MapGroup("/events").WithTags("Events");
        ev.MapGet(string.Empty, async ([AsParameters] ListEvents q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        ev.MapGet("/{id:long}", async (long id, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetEvent(id), ct)));
        ev.MapPost("/acknowledge", async (AcknowledgeEvents body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body, ct)));

        var cmd = api.MapGroup("/commands").WithTags("Simulated commands");
        cmd.MapGet(string.Empty, async ([AsParameters] ListCommands q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        cmd.MapPost(string.Empty, async (RequestCommand body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body, ct)));
        cmd.MapPost("/{id:long}/approve", async (long id, ApproveCommand body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { Id = id }, ct)));
        cmd.MapPost("/{id:long}/reject", async (long id, RejectCommand body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { Id = id }, ct)));
        cmd.MapPost("/{id:long}/cancel", async (long id, CancelCommand body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { Id = id }, ct)));
    }

    private static void MapVee(RouteGroupBuilder api)
    {
        var v = api.MapGroup("/vee").WithTags("VEE");
        v.MapGet("/rule-sets", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new ListRuleSets(), ct)));
        v.MapGet("/rule-sets/{id:long}/rules", async (long id, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetRules(id), ct)));
        v.MapPost("/rule-sets", async (CreateRuleDraft body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body, ct)));
        v.MapPut("/rule-sets/{id:long}/rules", async (long id, UpdateRules body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { RuleSetId = id }, ct)));
        v.MapPost("/rule-sets/{id:long}/activate", async (long id, ActivateRuleSet body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { RuleSetId = id }, ct)));
        v.MapDelete("/rule-sets/{id:long}", async (long id, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new DeleteRuleDraft(id), ct)));
        v.MapPost("/rule-sets/{id:long}/test", async (long id, TestRules body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { RuleSetId = id }, ct)))
            .WithSummary("Trial a rule set on a stored day without saving anything");

        var e = api.MapGroup("/exceptions").WithTags("Exceptions");
        e.MapGet(string.Empty, async ([AsParameters] ListExceptions q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        e.MapGet("/summary", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetExceptionSummary(), ct)));
        e.MapGet("/assignees", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new ListAssignees(), ct))).WithSummary("Active users who may work exceptions (exc.work)");
        e.MapGet("/{id:long}", async (long id, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetExceptionDetail(id), ct)));
        e.MapPost("/{id:long}/actions", async (long id, ExceptionAction body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { Id = id }, ct)));
        e.MapPost("/assign", async (AssignExceptions body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body, ct)));
    }

    private static void MapUsage(RouteGroupBuilder api)
    {
        var u = api.MapGroup("/usage").WithTags("Usage and billing");
        u.MapPost("/requests", async (RequestUsage body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body, ct))).WithSummary("Request a usage calculation (executed by the worker)");
        u.MapGet("/requests", async ([AsParameters] ListUsageRequests q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        u.MapGet("/requests/{id:long}", async (long id, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetUsageRequest(id), ct)));
        u.MapGet(string.Empty, async ([AsParameters] ListUsage q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        u.MapGet("/{id:long}", async (long id, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetUsage(id), ct)));
        u.MapPost("/{id:long}/queue", async (long id, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new QueueUsage(id), ct)));
        u.MapGet("/{id:long}/payload", async (long id, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetUsagePayload(id), ct)))
            .WithSummary("Billing payload of a usage transaction (stored in the outbox, or rebuilt as the worker sends it). Contract PROPOSED (Q-06)");
        u.MapPost("/queue-all", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new QueueAllUsage(), ct)))
            .WithSummary("Queue every CALCULATED usage transaction for delivery; duplicate blocking applies");
        var o = api.MapGroup("/outbox").WithTags("Usage and billing");
        o.MapGet(string.Empty, async ([AsParameters] ListOutbox q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        o.MapPost("/{id:long}/retry", async (long id, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new RetryOutbox(id), ct)));
        o.MapPost("/retry-all", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new RetryAllOutbox(), ct)))
            .WithSummary("Retry every FAILED or DEAD delivery with its original idempotency key");
    }

    private static void MapReports(RouteGroupBuilder api)
    {
        api.MapGet("/dashboard", async (int? days, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GetDashboard(days ?? 14), ct))).WithTags("Reports");
        api.MapGet("/search", async (string q, int? limit, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new GlobalSearch(q, limit ?? 8), ct)))
            .WithTags("Search").WithSummary("360° search").WithDescription("Meters, service points, accounts, exceptions, IMD, usage transactions and interface messages matching the text; categories follow the caller's view permissions and customer names need pii.view.");
        var r = api.MapGroup("/reports").WithTags("Reports");
        r.MapGet("/completeness", async (DateOnly from, DateOnly to, string? format, IMediator m, CancellationToken ct) => Report(await m.Send(new CompletenessReport(from, to), ct), format, "completeness"));
        r.MapGet("/consumption", async (DateOnly from, DateOnly to, string? format, IMediator m, CancellationToken ct) => Report(await m.Send(new ConsumptionReport(from, to), ct), format, "consumption-by-district"));
        r.MapGet("/exception-aging", async (string? format, IMediator m, CancellationToken ct) => Report(await m.Send(new ExceptionAgingReport(), ct), format, "exception-aging"));
        r.MapGet("/validation", async (DateOnly from, DateOnly to, string? format, IMediator m, CancellationToken ct) => Report(await m.Send(new ValidationReport(from, to), ct), format, "validation-results"));
        r.MapGet("/meter-inventory", async (string? format, IMediator m, CancellationToken ct) => Report(await m.Send(new MeterInventoryReport(), ct), format, "meter-inventory"))
            .WithSummary("Meter inventory by service type, status and configuration (format=csv for CSV)");
        r.MapGet("/interface-activity", async (DateOnly from, DateOnly to, string? format, IMediator m, CancellationToken ct) => Report(await m.Send(new InterfaceActivityReport(from, to), ct), format, "interface-activity"))
            .WithSummary("Interface messages by interface and outcome between two local dates (format=csv for CSV)");
        r.MapGet("/estimated-edited", async (DateOnly from, DateOnly to, string? format, IMediator m, CancellationToken ct) => Report(await m.Send(new EstimatedEditedReport(from, to), ct), format, "estimated-edited"))
            .WithSummary("Channel-days with estimated or edited intervals (format=csv for CSV)");
    }

    private static void MapAdmin(RouteGroupBuilder g)
    {
        g.MapGet("/users", async ([AsParameters] ListUsers q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        g.MapPost("/users", async (SaveUser body, IMediator m, Hosting.UserResolver users, CancellationToken ct) => { var r = await m.Send(body with { Id = null }, ct); users.Clear(); return TypedResults.Ok(r); });
        g.MapPut("/users/{id:long}", async (long id, SaveUser body, IMediator m, Hosting.UserResolver users, CancellationToken ct) => { var r = await m.Send(body with { Id = id }, ct); users.Clear(); return TypedResults.Ok(r); });
        g.MapPost("/users/{id:long}/unlock", async (long id, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new UnlockUser(id), ct)));
        g.MapGet("/roles", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new ListRoles(), ct)));
        g.MapPost("/roles", async (SaveRole body, IMediator m, Hosting.UserResolver users, CancellationToken ct) => { var r = await m.Send(body with { Id = null }, ct); users.Clear(); return TypedResults.Ok(r); });
        g.MapPut("/roles/{id:long}", async (long id, SaveRole body, IMediator m, Hosting.UserResolver users, CancellationToken ct) => { var r = await m.Send(body with { Id = id }, ct); users.Clear(); return TypedResults.Ok(r); });
        g.MapDelete("/roles/{id:long}", async (long id, IMediator m, Hosting.UserResolver users, CancellationToken ct) => { var r = await m.Send(new DeleteRole(id), ct); users.Clear(); return TypedResults.Ok(r); });
        g.MapGet("/permissions", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new ListPermissions(), ct)));
        g.MapGet("/settings", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new ListSettings(), ct)));
        g.MapPut("/settings/{key}", async (string key, SettingValue body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new UpdateSetting(key, body.Value), ct)));
        g.MapGet("/retention", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new ListRetention(), ct)));
        g.MapPut("/retention/{table}", async (string table, UpdateRetention body, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(body with { Table = table }, ct)));
        g.MapGet("/jobs", async ([AsParameters] ListJobRuns q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        g.MapGet("/interfaces", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new ListInterfaces(), ct)));
        g.MapGet("/interface-messages", async ([AsParameters] ListInterfaceMessages q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        g.MapGet("/audit", async ([AsParameters] SearchAudit q, IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(q, ct)));
        g.MapGet("/audit/verify", async (IMediator m, CancellationToken ct) => TypedResults.Ok(await m.Send(new VerifyAudit(), ct)));
        g.MapGet("/audit/export", async ([AsParameters] ExportAudit q, IMediator m, CancellationToken ct) =>
            TypedResults.File(CsvExport.Write(await m.Send(q, ct)), "text/csv; charset=utf-8", "audit-log.csv"))
            .WithSummary("Audit log as CSV (UTF-8 with BOM, formula-injection safe) with the same filters as /admin/audit");
    }

    private static IResult Outcome(AuthOutcome o) => o.Tokens is { } t
        ? TypedResults.Ok(t)
        : TypedResults.Problem(title: o.Message, statusCode: o.Status, extensions: new Dictionary<string, object?> { ["code"] = o.Code });

    private static IResult Report<T>(IReadOnlyList<T> rows, string? format, string name)
        => string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase)
            ? TypedResults.File(CsvExport.Write(rows), "text/csv; charset=utf-8", $"{name}.csv")
            : TypedResults.Ok(rows);

    /// <summary>Body of a setting update.</summary>
    public sealed record SettingValue(string Value);
}

using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Advansys.HesSim.Generation;
using Advansys.HesSim.Options;
using Advansys.HesSim.Services;

namespace Advansys.HesSim.Api;

/// <summary>Partial settings update; omitted fields keep their value.</summary>
public sealed record SettingsPatch(
    double? RatePerSecond,
    int? BatchSize,
    double? DefectPercent,
    IReadOnlyList<DefectType>? DefectTypes,
    double? LatePercent,
    int? LateDelayMinutes,
    double? CorrectionPercent,
    double? EventsPerMeterPerDay,
    int? CommissionPerDay,
    int? CommandPollSeconds,
    double? CommandFailurePercent);

/// <summary>Back-fill body: <c>{ "from": "2026-11-01", "to": "2026-11-30", "meters": 2000, "defectPercent": 5 }</c>.</summary>
public sealed record BackfillBody(DateOnly From, DateOnly To, int? Meters, double? DefectPercent, IReadOnlyList<DefectType>? DefectTypes);

/// <summary>Send-now body: <c>{ "count": 20 }</c> (1 to 500).</summary>
public sealed record SendBody(int Count);

/// <summary>Commission body: <c>{ "count": 5 }</c>.</summary>
public sealed record CommissionBody(int Count);

/// <summary>The simulator REST API under <c>/api/v1/sim</c> (HES Simulator Guide §8).</summary>
public static class SimApi
{
    /// <summary>Maps the endpoints.</summary>
    public static void Map(WebApplication app, SimulatorOptions options)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(options);
        var g = app.MapGroup("/api/v1/sim");
        g.AddEndpointFilter(async (context, next) =>
        {
            if (!string.IsNullOrEmpty(options.ApiKey))
            {
                var supplied = context.HttpContext.Request.Headers["X-Api-Key"].ToString();
                if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied), Encoding.UTF8.GetBytes(options.ApiKey)))
                {
                    return Results.Problem("Missing or wrong X-Api-Key.", statusCode: StatusCodes.Status401Unauthorized);
                }
            }

            try
            {
                return await next(context);
            }
            catch (DatabaseNotConfiguredException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            catch (DbException ex)
            {
                return Results.Problem("Database error: " + ex.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });

        g.MapGet("/status", async (SimContext ctx, CancellationToken ct) =>
        {
            var now = ctx.UtcNow;
            var s = ctx.State;
            IReadOnlyDictionary<string, long>? counts = null;
            string? dbError = null;
            if (ctx.HasDatabase)
            {
                try
                {
                    counts = await ctx.Store.CountsAsync(ct);
                }
                catch (Exception ex) when (ex is DbException or InvalidOperationException or TimeoutException)
                {
                    dbError = ex.Message;
                }
            }

            return Results.Ok(new
            {
                nowUtc = now,
                today = ctx.LocalToday,
                collectingDate = s.CollectingDate ?? ctx.LocalToday.AddDays(-1),
                timeZone = ctx.Options.TimeZone,
                provider = ctx.Options.Database.Provider,
                databaseConfigured = ctx.HasDatabase,
                databaseError = dbError,
                seed = ctx.Options.Fleet.Seed,
                meters = ctx.Fleet.Count,
                feed = new { running = s.FeedRunning, runId = s.FeedRunId, planned = s.PlannedToday, remaining = s.RemainingToday },
                counters = s.Counters,
                settings = s.Settings,
                backfill = s.Backfill,
                hesCounts = counts,
            });
        });

        g.MapPost("/start", async (FeedEngine feed, CancellationToken ct) =>
            await feed.StartFeedAsync("api", ct) ? Results.Ok(new { running = true }) : Results.Conflict(new { running = true, message = "Feed already running." }));

        g.MapPost("/stop", async (FeedEngine feed, CancellationToken ct) =>
            await feed.StopFeedAsync(ct) ? Results.Ok(new { running = false }) : Results.Ok(new { running = false, message = "Feed was not running." }));

        g.MapGet("/settings", (SimContext ctx) => Results.Ok(ctx.State.Settings));

        g.MapPut("/settings", (SettingsPatch p, SimContext ctx) =>
        {
            var c = ctx.State.Settings;
            var next = c with
            {
                RatePerSecond = p.RatePerSecond ?? c.RatePerSecond,
                BatchSize = p.BatchSize ?? c.BatchSize,
                DefectPercent = p.DefectPercent ?? c.DefectPercent,
                DefectTypes = p.DefectTypes ?? c.DefectTypes,
                LatePercent = p.LatePercent ?? c.LatePercent,
                LateDelayMinutes = p.LateDelayMinutes ?? c.LateDelayMinutes,
                CorrectionPercent = p.CorrectionPercent ?? c.CorrectionPercent,
                EventsPerMeterPerDay = p.EventsPerMeterPerDay ?? c.EventsPerMeterPerDay,
                CommissionPerDay = p.CommissionPerDay ?? c.CommissionPerDay,
                CommandPollSeconds = p.CommandPollSeconds ?? c.CommandPollSeconds,
                CommandFailurePercent = p.CommandFailurePercent ?? c.CommandFailurePercent,
            };
            if (next.Validate() is { } error)
            {
                return Results.Problem(error, statusCode: StatusCodes.Status400BadRequest);
            }

            ctx.State.Settings = next;
            ctx.State.Write("INFO", "Feed settings saved.");
            return Results.Ok(next);
        });

        g.MapPost("/backfill", (BackfillBody body, BackfillService backfill) =>
        {
            var request = new BackfillRequest(body.From, body.To, body.Meters, body.DefectPercent, body.DefectTypes);
            if (backfill.Validate(request) is { } error)
            {
                return Results.Problem(error, statusCode: StatusCodes.Status400BadRequest);
            }

            return backfill.TryStart(request, "api")
                ? Results.Accepted("/api/v1/sim/status", new { started = true, request })
                : Results.Conflict(new { started = false, message = "A back-fill is already running." });
        });

        g.MapPost("/send", async (SendBody body, FeedEngine feed, CancellationToken ct) =>
            body.Count is < 1 or > 500
                ? Results.Problem("count must be between 1 and 500.", statusCode: StatusCodes.Status400BadRequest)
                : Results.Ok(new { sent = await feed.SendNowAsync(body.Count, ct) }));

        ManualMessages.Map(g);

        g.MapGet("/scenarios", () => Results.Ok(ScenarioRunner.Scenarios));
        g.MapPost("/scenarios/{name}", async (string name, ScenarioRunner runner, CancellationToken ct) =>
        {
            if (!ScenarioRunner.Scenarios.Any(s => s.Name == name))
            {
                return Results.NotFound(new { message = $"Unknown scenario '{name}'." });
            }

            return Results.Ok(await runner.RunAsync(name, "api", ct));
        });

        g.MapGet("/fleet", (SimContext ctx, int? offset, int? limit, string? q) =>
        {
            var all = ctx.Fleet.All.Where(m => string.IsNullOrEmpty(q) || m.MeterNo.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            var items = all.Skip(Math.Max(0, offset ?? 0)).Take(Math.Clamp(limit ?? 100, 1, 1000)).Select(m => new
            {
                m.MeterNo,
                m.SerialNo,
                serviceType = m.ServiceType.ToString(),
                configCode = m.ConfigCode,
                m.Model,
                customerClass = m.CustomerClass.ToString(),
                m.DailyMean,
                relayState = ctx.Fleet.RelayState(m),
                m.IsRollover,
                m.IsCommissioned,
            });
            return Results.Ok(new { total = all.Count, items });
        });

        g.MapPost("/fleet/commission", async (CommissionBody body, SimContext ctx, CancellationToken ct) =>
        {
            if (body.Count is < 1 or > 1000)
            {
                return Results.Problem("count must be in [1, 1000].", statusCode: StatusCodes.Status400BadRequest);
            }

            long runId = await ctx.Store.StartRunAsync("COMMISSION", null, body.Count, ctx.Options.Fleet.Seed, 0, null, "api", ct);
            var meters = await ctx.CommissionAsync(body.Count, ct);
            await ctx.Store.UpdateRunAsync(runId, 0, ctx.UtcNow, ct);
            return Results.Ok(new { runId, meters = meters.Select(m => new { m.MeterNo, serviceType = m.ServiceType.ToString(), m.ConfigCode }) });
        });

        g.MapGet("/messages", (SimContext ctx) => Results.Ok(ctx.State.RecentMessages));
        g.MapGet("/events", (SimContext ctx) => Results.Ok(ctx.State.RecentEvents));
        g.MapGet("/log", (SimContext ctx) => Results.Ok(ctx.State.Log));
        g.MapGet("/commands", async (SimContext ctx, CancellationToken ct) => Results.Ok(await ctx.Store.RecentCommandsAsync(100, ct)));

        g.MapGet("/dst-days/{year:int}", (int year, SimContext ctx) =>
        {
            if (year is < 1970 or > 2100)
            {
                return Results.Problem("year must be in [1970, 2100].", statusCode: StatusCodes.Status400BadRequest);
            }

            return Results.Ok(ctx.Calendar.NonStandardDays(year).Select(d => new
            {
                date = d.Date,
                hours = d.Length.TotalHours,
                quarterHours = ctx.Calendar.IntervalCount(d.Date, 15),
                hourly = ctx.Calendar.IntervalCount(d.Date, 60),
            }));
        });

        g.MapGet("/masterdata", (MasterDataExporter exporter) => Results.File(exporter.BuildZip(), "application/zip", "hessim-masterdata.zip"));
        g.MapGet("/masterdata/{file}", (string file, MasterDataExporter exporter) =>
            exporter.Build().TryGetValue(file, out var content)
                ? Results.File(Encoding.UTF8.GetBytes(content), "text/csv", file)
                : Results.NotFound(new { message = $"Files: {string.Join(", ", MasterDataExporter.FileNames)}" }));
    }
}

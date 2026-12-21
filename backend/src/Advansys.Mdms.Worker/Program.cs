// MDMS worker: a separate process that claims landing data, runs VEE, takes over events/commissioning/command
// results, calculates usage and delivers determinants to billing. Exposes only /health/live and /health/ready.
using Advansys.Data;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Features.Usage;
using Advansys.Mdms.Infrastructure;
using Advansys.Mdms.Worker;

var builder = WebApplication.CreateBuilder(args);
// Runs under the Windows Service Control Manager when started as a service; console and container hosting are unchanged.
builder.Host.UseWindowsService(o => o.ServiceName = "Advansys MDMS Worker");
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(o =>
{
    o.IncludeScopes = true;
    o.UseUtcTimestamp = true;
});

var options = new WorkerOptions();
builder.Configuration.GetSection("Mdms:Worker").Bind(options);
builder.Services.AddSingleton(options);
builder.Services.AddMdmsCore(builder.Configuration, "worker");
builder.Services.AddSingleton<ICurrentUser, WorkerUser>();
builder.Services.AddSingleton<WorkerAuthInfo>();
builder.Services.AddSingleton<Advansys.Mdms.Application.Features.Auth.IAuthInfo>(sp => sp.GetRequiredService<WorkerAuthInfo>());
builder.Services.AddSingleton<Advansys.Mdms.Application.Features.Auth.ITokenIssuer>(sp => sp.GetRequiredService<WorkerAuthInfo>());
builder.Services.AddHttpClient<IBillingClient, HttpBillingClient>(c => c.Timeout = TimeSpan.FromSeconds(options.BillingTimeoutSeconds));

var loops = new List<Type>();
if (options.Runs("ingestion"))
{
    for (var i = 1; i <= Math.Max(1, options.IngestionLoops); i++)
    {
        var index = i;
        builder.Services.AddSingleton(sp => ActivatorUtilities.CreateInstance<IngestionLoop>(sp, index));
    }
}

void AddLoop<T>(string name)
    where T : LoopBase
{
    if (options.Runs(name))
    {
        builder.Services.AddSingleton<T>();
        loops.Add(typeof(T));
    }
}

AddLoop<HesLoop>("events");
AddLoop<UsageLoop>("usage");
AddLoop<BillingLoop>("billing");
AddLoop<HousekeepingLoop>("housekeeping");
AddLoop<ArchiveLoop>("archive");
builder.Services.AddSingleton<IEnumerable<LoopBase>>(sp => sp.GetServices<IngestionLoop>().Cast<LoopBase>().Concat(loops.Select(t => (LoopBase)sp.GetRequiredService(t))).ToList());
builder.Services.AddHostedService(sp => new LoopHost(sp.GetRequiredService<IEnumerable<LoopBase>>()));

var app = builder.Build();
app.MapGet("/health/live", () => Results.Text("Healthy", "text/plain"));
app.MapGet("/health/ready", async (SqlDb db, IEnumerable<LoopBase> all, CancellationToken ct) =>
{
    try
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(3));
        await using var s = await db.OpenAsync(cts.Token);
        await s.ScalarAsync<int>("SELECT COUNT(*) FROM mdm.schema_version", null, cts.Token);
        return Results.Json(new { status = "Ready", database = "Up", loops = all.Select(l => new { l.Name, l.LastBeat }) });
    }
    catch (Exception ex) when (!ct.IsCancellationRequested)
    {
        return Results.Json(new { status = "NotReady", database = "Down", error = ex.GetType().Name }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});
await app.RunAsync();

/// <summary>Runs every enabled loop as one hosted service and stops them together (graceful stop finishes the current item).</summary>
internal sealed class LoopHost(IEnumerable<LoopBase> loops) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => Task.WhenAll(loops.Select(l => l.StartAsync(cancellationToken)));

    public Task StopAsync(CancellationToken cancellationToken) => Task.WhenAll(loops.Select(l => l.StopAsync(cancellationToken)));
}

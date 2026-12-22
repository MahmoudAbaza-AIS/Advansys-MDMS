using System.Text.Json.Serialization;
using Advansys.HesSim.Api;
using Advansys.HesSim.Options;
using Advansys.HesSim.Services;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Advansys.HesSim;

/// <summary>Raised when the simulator is started in the Production environment without explicit permission.</summary>
public sealed class ProductionRefusedException : InvalidOperationException
{
    /// <summary>Initializes a new instance of the <see cref="ProductionRefusedException"/> class.</summary>
    public ProductionRefusedException()
        : base("The HES simulator refuses to start in the Production environment: it writes data as if it came from real meters. Set Simulator:AllowInProduction=true only if you really mean it.")
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ProductionRefusedException"/> class.</summary>
    public ProductionRefusedException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ProductionRefusedException"/> class.</summary>
    public ProductionRefusedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Builds the simulator host (web service and CLI share it).</summary>
public static class SimHost
{
    /// <summary>Default listening address.</summary>
    public const string DefaultUrl = "http://localhost:5080";

    /// <summary>Refuses Production unless <c>Simulator:AllowInProduction</c> is true; warns when it is.</summary>
    /// <exception cref="ProductionRefusedException">Production without explicit permission.</exception>
    public static void EnforceProductionGuard(IHostEnvironment environment, SimulatorOptions options, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        if (!environment.IsProduction())
        {
            return;
        }

        if (!options.AllowInProduction)
        {
            throw new ProductionRefusedException();
        }

#pragma warning disable CA1848 // one-off startup message
        logger.LogWarning("HES SIMULATOR RUNNING IN PRODUCTION ENVIRONMENT (Simulator:AllowInProduction=true). It writes simulated meter data into the hes schema. Never point it at a production database.");
#pragma warning restore CA1848
    }

    /// <summary>Builds the application. Throws <see cref="ProductionRefusedException"/> before anything starts when the guard refuses.</summary>
    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        // Runs under the Windows Service Control Manager when started as a service; console and container hosting are unchanged.
        builder.Host.UseWindowsService(o => o.ServiceName = "Advansys HES Simulator");

        // Structured JSON logs with scopes and UTC timestamps, like the API, worker and mock billing (decision 29).
        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(o =>
        {
            o.IncludeScopes = true;
            o.UseUtcTimestamp = true;
        });
        configure?.Invoke(builder);
        if (string.IsNullOrEmpty(builder.Configuration["urls"]))
        {
            builder.WebHost.UseUrls(DefaultUrl);
        }

        var options = builder.Configuration.GetSection(SimulatorOptions.Section).Get<SimulatorOptions>() ?? new SimulatorOptions();
        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<SimContext>();
        builder.Services.AddSingleton<BackfillService>();
        builder.Services.AddSingleton<ScenarioRunner>();
        builder.Services.AddSingleton<MasterDataExporter>();
        builder.Services.AddSingleton<MigrationTool>();
        builder.Services.AddHostedService<FleetSyncService>();
        builder.Services.AddSingleton<FeedEngine>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<FeedEngine>());
        builder.Services.AddSingleton<CommandExecutor>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<CommandExecutor>());
        builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);
        builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        var app = builder.Build();
        EnforceProductionGuard(app.Environment, options, app.Logger);

        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
        app.MapHealthChecks("/health/ready", new() { Predicate = r => r.Tags.Contains("ready") });
        SimApi.Map(app, options);
        if (!File.Exists(Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html")))
        {
            app.MapGet("/", () => Results.Text("HES simulator API is running. The control page is not built: run `npm ci && npm run build` in hes-simulator/control-ui (output goes to wwwroot).", "text/plain"));
        }

        return app;
    }
}

/// <summary>Ready when the database answers.</summary>
public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly SimContext ctx;

    /// <summary>Initializes a new instance of the <see cref="DatabaseHealthCheck"/> class.</summary>
    public DatabaseHealthCheck(SimContext ctx) => this.ctx = ctx;

    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!this.ctx.HasDatabase)
        {
            return HealthCheckResult.Unhealthy("Simulator:Database:ConnectionString is not set.");
        }

        try
        {
            return await this.ctx.Store.PingAsync(cancellationToken) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Unexpected answer.");
        }
        catch (Exception ex) when (ex is System.Data.Common.DbException or InvalidOperationException or TimeoutException or System.Net.Sockets.SocketException)
        {
            return HealthCheckResult.Unhealthy("Database not reachable: " + ex.Message);
        }
    }
}

/// <summary>Synchronises the fleet with hes.meter at start-up, before the feed and the command executor run.</summary>
public sealed class FleetSyncService : IHostedService
{
    private readonly SimContext ctx;
    private readonly ILogger<FleetSyncService> logger;

    /// <summary>Initializes a new instance of the <see cref="FleetSyncService"/> class.</summary>
    public FleetSyncService(SimContext ctx, ILogger<FleetSyncService> logger)
    {
        this.ctx = ctx;
        this.logger = logger;
    }

    /// <inheritdoc/>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        this.ctx.State.Write("INFO", $"Simulator started: {this.ctx.Fleet.Count} meters, seed {this.ctx.Options.Fleet.Seed}, zone {this.ctx.Options.TimeZone}, feed auto-start {this.ctx.Options.Feed.AutoStart}.");
        if (!this.ctx.HasDatabase)
        {
            this.ctx.State.Write("WARN", "No database configured (Simulator:Database:ConnectionString).");
            return;
        }

        try
        {
            await this.ctx.SyncFleetAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
#pragma warning disable CA1848
            this.logger.LogError(ex, "Fleet synchronisation with hes.meter failed");
#pragma warning restore CA1848
            this.ctx.State.Write("ERROR", "Fleet synchronisation failed: " + ex.Message);
        }
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

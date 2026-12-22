using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Advansys.HesSim.Tests;

/// <summary>Production safety of the real start-up path.</summary>
public sealed class HostTests
{
    [Fact]
    public async Task Service_refuses_to_start_in_production()
    {
        var ex = Assert.Throws<ProductionRefusedException>(() => SimHost.Build(["--environment", "Production"]));
        Assert.Contains("AllowInProduction", ex.Message, StringComparison.Ordinal);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Service_starts_in_production_only_with_explicit_permission()
    {
        await using var app = SimHost.Build(["--environment", "Production", "--Simulator:AllowInProduction", "true", "--urls", "http://127.0.0.1:0"]);
        Assert.True(app.Environment.IsProduction());
    }

    [Fact]
    public async Task Service_builds_in_development_with_feed_auto_start_off()
    {
        await using var app = SimHost.Build(["--environment", "Development", "--urls", "http://127.0.0.1:0"]);
        var options = app.Services.GetRequiredService<Options.SimulatorOptions>();
        Assert.False(options.Feed.AutoStart);
        Assert.False(options.AllowInProduction);
        Assert.Equal(2000, app.Services.GetRequiredService<Services.SimContext>().Fleet.Count);
    }

    [Fact]
    public async Task Service_logs_structured_json_with_scopes_and_utc_timestamps()
    {
        // Decision 29 (Phase F): the simulator used the plain console logger while the other hosts wrote JSON.
        await using var app = SimHost.Build(["--environment", "Development", "--urls", "http://127.0.0.1:0"]);
        var console = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.Extensions.Logging.Console.ConsoleLoggerOptions>>().Value;
        Assert.Equal(Microsoft.Extensions.Logging.Console.ConsoleFormatterNames.Json, console.FormatterName);
        var json = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.Extensions.Logging.Console.JsonConsoleFormatterOptions>>().Value;
        Assert.True(json.IncludeScopes);
        Assert.True(json.UseUtcTimestamp);
        Assert.Single(app.Services.GetServices<Microsoft.Extensions.Logging.ILoggerProvider>());
    }

    [Fact]
    public async Task Cli_refuses_in_production()
    {
        await Assert.ThrowsAsync<ProductionRefusedException>(() => Cli.SimCli.RunAsync(["export-masterdata", "--environment", "Production", "--out", Path.GetTempPath()], TextWriter.Null));
    }
}

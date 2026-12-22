using Advansys.HesSim.Options;
using Advansys.HesSim.Services;

namespace Advansys.HesSim.Tests;

/// <summary>A clock fixed at a given instant (can be moved by tests).</summary>
public sealed class FixedTime(DateTime utc) : TimeProvider
{
    /// <summary>Gets or sets the current instant.</summary>
    public DateTime Utc { get; set; } = DateTime.SpecifyKind(utc, DateTimeKind.Utc);

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => new(this.Utc);
}

/// <summary>Helpers to build simulator contexts.</summary>
public static class Sim
{
    /// <summary>"Now" used by the tests: 2026-12-13 10:00 UTC (12:00 Cairo).</summary>
    public static readonly DateTime Now = new(2026, 12, 13, 10, 0, 0, DateTimeKind.Utc);

    /// <summary>Creates options for a small fleet.</summary>
    public static SimulatorOptions Options(int electricity = 40, int water = 20, int seed = 20261206, int firstE = 100001, int firstW = 200001, string? connection = null)
    {
        var o = new SimulatorOptions();
        o.Fleet.ElectricityMeters = electricity;
        o.Fleet.WaterMeters = water;
        o.Fleet.Seed = seed;
        o.Fleet.FirstElectricityNumber = firstE;
        o.Fleet.FirstWaterNumber = firstW;
        o.Database.ConnectionString = connection;
        o.Database.Provider = HesDbFixture.Provider;
        return o;
    }

    /// <summary>Creates a context.</summary>
    public static SimContext Context(SimulatorOptions? options = null, DateTime? now = null) => new(options ?? Options(), new FixedTime(now ?? Now));
}

/// <summary>Locates the repository root (the folder holding Advansys.Mdms.slnx).</summary>
internal static class RepoRoot
{
    private static readonly Lazy<string> Root = new(() =>
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(System.IO.Path.Combine(dir.FullName, "Advansys.Mdms.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    });

    public static string Path => Root.Value;
}

using System.Globalization;
using Advansys.HesSim.Services;

namespace Advansys.HesSim.Cli;

/// <summary>
/// Command line (HES Simulator Guide §9):
/// <code>
/// hessim                                   run the service and control page
/// hessim backfill --from 2026-11-01 --to 2026-11-30 [--meters 2000] [--defects 5]
/// hessim export-masterdata --out masterdata
/// hessim export-legacy-sample --out legacy.csv [--days 30] [--meters 20] [--end 2026-10-31]
/// hessim migrate-import --file legacy.csv --batch B001 [--baseline baseline-B001.csv]
/// hessim migrate-reconcile --batch B001 [--baseline baseline-B001.csv] [--out report.csv]
/// </code>
/// </summary>
public static class SimCli
{
    /// <summary>Gets the CLI commands.</summary>
    public static IReadOnlyList<string> Commands { get; } = ["backfill", "export-masterdata", "export-legacy-sample", "migrate-import", "migrate-reconcile"];

    /// <summary>Runs a CLI command. Returns the process exit code.</summary>
    public static async Task<int> RunAsync(string[] args, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        string command = args[0];
        var rest = args.Skip(1).ToArray();
        var o = Parse(rest);
        await using var app = SimHost.Build(rest);
        var ctx = app.Services.GetRequiredService<SimContext>();
        var ct = CancellationToken.None;
        switch (command)
        {
            case "backfill":
            {
                var req = new BackfillRequest(
                    Date(Required(o, "from")),
                    Date(Required(o, "to")),
                    o.TryGetValue("meters", out var m) ? int.Parse(m, CultureInfo.InvariantCulture) : null,
                    o.TryGetValue("defects", out var d) ? double.Parse(d, CultureInfo.InvariantCulture) : null);
                await ctx.SyncFleetAsync(ct);
                var r = await app.Services.GetRequiredService<BackfillService>().RunAsync(req, "cli", ct);
                await output.WriteLineAsync(string.Create(CultureInfo.InvariantCulture,
                    $"Back-fill run {r.RunId}: {r.Days} day(s) x {r.Meters} meter(s) -> {r.Messages} messages ({r.Defects} defective, {r.Corrections} corrections), {r.Intervals} intervals, {r.Registers} registers, {r.Events} events in {r.Seconds} s ({(r.Seconds > 0 ? r.Messages / r.Seconds : 0):F0} msg/s)."));
                return 0;
            }

            case "export-masterdata":
            {
                string dir = o.GetValueOrDefault("out") ?? "masterdata";
                await app.Services.GetRequiredService<MasterDataExporter>().WriteAsync(dir, ct);
                await output.WriteLineAsync($"Wrote {string.Join(", ", MasterDataExporter.FileNames)} to {Path.GetFullPath(dir)} ({ctx.Fleet.BaseFleet.Count} meters).");
                return 0;
            }

            case "export-legacy-sample":
            {
                string file = o.GetValueOrDefault("out") ?? "legacy.csv";
                int days = o.TryGetValue("days", out var ds) ? int.Parse(ds, CultureInfo.InvariantCulture) : 30;
                int meters = o.TryGetValue("meters", out var ms) ? int.Parse(ms, CultureInfo.InvariantCulture) : 20;
                var end = o.TryGetValue("end", out var e) ? Date(e) : ctx.LocalToday.AddDays(-1);
                int rows = await app.Services.GetRequiredService<MigrationTool>().ExportLegacySampleAsync(file, days, meters, end, ct);
                await output.WriteLineAsync($"Wrote {rows} legacy rows ({meters} meters x {days} days ending {end:yyyy-MM-dd}) to {Path.GetFullPath(file)}.");
                return 0;
            }

            case "migrate-import":
            {
                string batch = Required(o, "batch");
                string baseline = o.GetValueOrDefault("baseline") ?? $"baseline-{batch}.csv";
                var (messages, baselineRows, runId) = await app.Services.GetRequiredService<MigrationTool>().ImportAsync(Required(o, "file"), batch, baseline, "cli", ct);
                await output.WriteLineAsync($"Migration run {runId}: {messages} messages landed (source MIGRATION, refs MIG-{batch}-*); baseline {baselineRows} rows in {Path.GetFullPath(baseline)}.");
                return 0;
            }

            case "migrate-reconcile":
            {
                string batch = Required(o, "batch");
                string baseline = o.GetValueOrDefault("baseline") ?? $"baseline-{batch}.csv";
                string report = o.GetValueOrDefault("out") ?? $"reconcile-{batch}.csv";
                if (o.ContainsKey("mdm-connection"))
                {
                    await output.WriteLineAsync("NOTE: --mdm-connection is not used yet: the MDMS measurement store is built in M3. Reconciling baseline against the hes landing area only.");
                }

                var rows = await app.Services.GetRequiredService<MigrationTool>().ReconcileAsync(batch, baseline, report, ct);
                var byResult = rows.GroupBy(r => r.Result).Select(g => $"{g.Key} {g.Count()}");
                await output.WriteLineAsync($"Reconciled {rows.Count} meter/day/channel rows: {string.Join(", ", byResult)}. Report: {Path.GetFullPath(report)}.");
                return rows.All(r => r.Result == "MATCHED") ? 0 : 1;
            }

            default:
                await output.WriteLineAsync($"Unknown command '{command}'. Commands: {string.Join(", ", Commands)}.");
                return 2;
        }
    }

    private static Dictionary<string, string> Parse(string[] args)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith("--", StringComparison.Ordinal) && !args[i].Contains('=', StringComparison.Ordinal) && i + 1 < args.Length)
            {
                map[args[i][2..]] = args[++i];
            }
        }

        return map;
    }

    private static string Required(Dictionary<string, string> o, string name)
        => o.TryGetValue(name, out var v) ? v : throw new ArgumentException($"--{name} is required.");

    private static DateOnly Date(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}

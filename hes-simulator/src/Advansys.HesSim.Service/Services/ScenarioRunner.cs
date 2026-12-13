using System.Globalization;
using Advansys.HesSim.Generation;

namespace Advansys.HesSim.Services;

/// <summary>A scenario of the HES Simulator Guide §6.</summary>
/// <param name="Name">Scenario name used in the API.</param>
/// <param name="Sends">What the simulator sends.</param>
/// <param name="ExpectedInMdms">What the guide expects the MDMS to do (for the tester; not checked here).</param>
public sealed record ScenarioInfo(string Name, string Sends, string ExpectedInMdms);

/// <summary>Result of a scenario run.</summary>
public sealed record ScenarioResult(string Name, long RunId, int Messages, int Events, int Commissioned, IReadOnlyList<string> BatchRefs, IReadOnlyList<string> Meters, string Summary);

/// <summary>Runs the one-click test scenarios.</summary>
public sealed class ScenarioRunner
{
    private readonly SimContext ctx;

    /// <summary>Initializes a new instance of the <see cref="ScenarioRunner"/> class.</summary>
    public ScenarioRunner(SimContext ctx) => this.ctx = ctx ?? throw new ArgumentNullException(nameof(ctx));

    /// <summary>Gets the scenarios.</summary>
    public static IReadOnlyList<ScenarioInfo> Scenarios { get; } =
    [
        new("duplicate-message", "The last message twice: same message ID, then same content under a new ID", "First: DUPLICATE, nothing stored. Second: a new version with no changed values"),
        new("unknown-meter", "Three messages for meters the MDMS does not know", "Three FAILED messages and one DEV exception each"),
        new("malformed", "Five structurally broken messages (truncated interval list or renamed channel)", "FAILED with CNT or DEV exceptions"),
        new("spike-burst", "Twenty messages for yesterday, each with one spike", "SPK warnings; the spike interval estimated"),
        new("missing-day", "Ten messages for yesterday with long gaps (16-40 quarter-hours / 4-10 hours of NULL values)", "Days held, MISS errors to resolve"),
        new("dst-days", "The daylight-saving change days of the current year for twenty meters", "Days of 92 and 100 intervals validated without CNT errors"),
        new("rollover", "Fourteen days around the rollover date for the meters whose register passes the dial maximum", "Rollover recognised, no REG error, correct usage"),
        new("power-outage", "Outage and restore events for ten electricity meters", "Events listed, critical ones waiting for acknowledgement"),
        new("commission-5", "Five new meters (hes.commissioning)", "Five meters in stock in the MDMS, source HES"),
    ];

    /// <summary>Runs a scenario by name.</summary>
    /// <exception cref="KeyNotFoundException">The scenario does not exist.</exception>
    public async Task<ScenarioResult> RunAsync(string name, string startedBy, CancellationToken ct)
    {
        if (!Scenarios.Any(s => s.Name == name))
        {
            throw new KeyNotFoundException($"Unknown scenario '{name}'.");
        }

        var now = this.ctx.UtcNow;
        var yesterday = this.ctx.LocalToday.AddDays(-1);
        var store = this.ctx.Store;
        var fleet = this.ctx.Fleet;
        var seed = this.ctx.Options.Fleet.Seed;
        var messages = new List<LandingMessage>();
        var events = new List<DeviceEventRow>();
        int commissioned = 0;
        int meterCount;
        string defects = string.Empty;
        long runId = 0;
        var rng = new DetRandom(seed, now.Ticks, DetRandom.Tag(name));

        async Task<long> StartAsync(int meters, double pct, string types)
            => runId = await store.StartRunAsync("SCENARIO", name, meters, seed, pct, types, startedBy, ct);

        string Ref(SimMeter m, DateOnly d) => string.Create(CultureInfo.InvariantCulture, $"SC{runId}-{m.MeterNo}-{d:yyyyMMdd}");

        LandingMessage Clean(SimMeter m, DateOnly d) => this.ctx.Generator.Generate(m, d, now) with { BatchRef = Ref(m, d) };

        LandingMessage Defective(SimMeter m, DateOnly d, DefectType type, DefectVariant variant)
            => DefectInjector.Apply(Clean(m, d), m, type, rng, this.ctx.Consumption.RegisterEnd(m, d.AddDays(-1)), variant)[0];

        switch (name)
        {
            case "duplicate-message":
            {
                await StartAsync(1, 0, nameof(DefectType.Duplicate));
                var last = this.ctx.State.LastMessage;
                if (last is null)
                {
                    // Nothing sent yet: send the original first so that there is a "last message".
                    var m0 = fleet.All[0];
                    last = this.ctx.Generator.Generate(m0, yesterday, now);
                    messages.Add(last);
                }

                messages.Add(last with { CorrId = LandingMessage.NewCorrId(), SentAtUtc = now, Defect = "Duplicate(sameId)" });
                messages.Add(last with { CorrId = LandingMessage.NewCorrId(), SentAtUtc = now, BatchRef = last.BatchRef + "-DUP" + runId.ToString(CultureInfo.InvariantCulture), Defect = "Duplicate(newId)" });
                meterCount = 1;
                break;
            }

            case "unknown-meter":
            {
                await StartAsync(3, 100, nameof(DefectType.UnknownMeter));
                foreach (var m in fleet.Select(3))
                {
                    messages.Add(DefectInjector.Apply(Clean(m, yesterday), m, DefectType.UnknownMeter, rng, 0m)[0]);
                }

                meterCount = 3;
                break;
            }

            case "malformed":
            {
                await StartAsync(5, 100, nameof(DefectType.Malformed));
                int i = 0;
                foreach (var m in fleet.Select(5))
                {
                    messages.Add(Defective(m, yesterday, DefectType.Malformed, i++ % 2 == 0 ? DefectVariant.Truncate : DefectVariant.RenameChannel));
                }

                meterCount = 5;
                break;
            }

            case "spike-burst":
            {
                await StartAsync(20, 100, nameof(DefectType.Spike));
                foreach (var m in fleet.Select(20))
                {
                    messages.Add(Defective(m, yesterday, DefectType.Spike, DefectVariant.Any));
                }

                meterCount = 20;
                break;
            }

            case "missing-day":
            {
                await StartAsync(10, 100, nameof(DefectType.MissingIntervals));
                foreach (var m in fleet.Select(10))
                {
                    messages.Add(Defective(m, yesterday, DefectType.MissingIntervals, DefectVariant.LongGap));
                }

                meterCount = 10;
                break;
            }

            case "dst-days":
            {
                var days = this.ctx.Calendar.NonStandardDays(this.ctx.LocalToday.Year).Select(x => x.Date).Where(d => d <= yesterday).ToList();
                var meters = fleet.Select(20);
                await StartAsync(meters.Count, 0, defects);
                if (days.Count > 0)
                {
                    await store.EnsurePartitionsAsync(days.Min(), days.Max(), ct);
                }

                foreach (var d in days)
                {
                    messages.AddRange(meters.Select(m => Clean(m, d)));
                }

                meterCount = meters.Count;
                break;
            }

            case "rollover":
            {
                var meters = fleet.All.Where(m => m.IsRollover).ToList();
                var r = this.ctx.Options.Fleet.Rollover;
                var from = r.AddDays(-7);
                var to = r.AddDays(6) > yesterday ? yesterday : r.AddDays(6);
                await StartAsync(meters.Count, 0, defects);
                if (from <= to)
                {
                    await store.EnsurePartitionsAsync(from, to, ct);
                    for (var d = from; d <= to; d = d.AddDays(1))
                    {
                        messages.AddRange(meters.Select(m => Clean(m, d)));
                    }
                }

                meterCount = meters.Count;
                break;
            }

            case "power-outage":
            {
                var meters = fleet.All.Where(m => m.IsElectricity).Take(10).ToList();
                await StartAsync(meters.Count, 0, defects);
                foreach (var m in meters)
                {
                    var outAt = now.AddMinutes(-rng.Next(30, 240));
                    var minutes = rng.Next(5, 25);
                    events.AddRange(EventFactory.Outage(m.MeterNo, outAt, minutes));
                }

                meterCount = meters.Count;
                break;
            }

            default: // commission-5
            {
                await StartAsync(5, 0, defects);
                var created = await this.ctx.CommissionAsync(5, ct);
                commissioned = created.Count;
                await store.UpdateRunAsync(runId, 0, this.ctx.UtcNow, ct);
                return new ScenarioResult(name, runId, 0, 0, commissioned, [], created.Select(m => m.MeterNo).ToList(), $"Commissioned {commissioned} meters.");
            }
        }

        int batchSize = Math.Max(1, this.ctx.State.Settings.BatchSize);
        for (int i = 0; i < Math.Max(messages.Count, 1); i += batchSize)
        {
            var chunk = messages.Skip(i).Take(batchSize).ToList();
            var evChunk = i == 0 ? events : [];
            if (chunk.Count > 0 || evChunk.Count > 0)
            {
                await this.ctx.DeliverAsync(chunk, evChunk, "scenario:" + name, ct);
            }
        }

        await store.UpdateRunAsync(runId, messages.Count, this.ctx.UtcNow, ct);
        string summary = $"{name}: {messages.Count} message(s), {events.Count} event(s) for {meterCount} meter(s).";
        this.ctx.State.Write("INFO", $"Scenario run {runId} {summary}");
        return new ScenarioResult(name, runId, messages.Count, events.Count, commissioned, messages.Select(m => m.BatchRef).Distinct().ToList(), messages.Select(m => m.MeterNo).Concat(events.Select(e => e.MeterNo)).Distinct().ToList(), summary);
    }
}

using System.Collections.Concurrent;
using System.Globalization;
using Advansys.HesSim.Generation;
using Advansys.HesSim.Options;

namespace Advansys.HesSim.Services;

/// <summary>The fleet in memory: the deterministic base fleet plus meters commissioned at run time, with relay states.</summary>
public sealed class FleetRegistry
{
    private readonly object gate = new();
    private readonly ConcurrentDictionary<string, string> relay = new(StringComparer.Ordinal);
    private readonly FleetOptions options;
    private readonly ConsumptionModel consumption;
    private List<SimMeter> all;
    private Dictionary<string, SimMeter> byNo;

    /// <summary>Initializes a new instance of the <see cref="FleetRegistry"/> class.</summary>
    public FleetRegistry(FleetOptions options, ConsumptionModel consumption)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
        this.consumption = consumption ?? throw new ArgumentNullException(nameof(consumption));
        this.BaseFleet = FleetBuilder.Build(options, consumption);
        this.all = [.. this.BaseFleet];
        this.byNo = this.all.ToDictionary(m => m.MeterNo, StringComparer.Ordinal);
    }

    /// <summary>Gets the deterministic base fleet (the master data).</summary>
    public IReadOnlyList<SimMeter> BaseFleet { get; }

    /// <summary>Gets a snapshot of all meters.</summary>
    public IReadOnlyList<SimMeter> All
    {
        get
        {
            lock (this.gate)
            {
                return this.all.ToList();
            }
        }
    }

    /// <summary>Gets the number of meters.</summary>
    public int Count
    {
        get
        {
            lock (this.gate)
            {
                return this.all.Count;
            }
        }
    }

    /// <summary>Finds a meter by number.</summary>
    public SimMeter? Find(string meterNo)
    {
        lock (this.gate)
        {
            return this.byNo.GetValueOrDefault(meterNo);
        }
    }

    /// <summary>Returns the relay state of a meter (CONNECTED, DISCONNECTED; NONE for water).</summary>
    public string RelayState(SimMeter meter)
    {
        ArgumentNullException.ThrowIfNull(meter);
        return this.relay.GetValueOrDefault(meter.MeterNo) ?? (meter.IsElectricity ? "CONNECTED" : "NONE");
    }

    /// <summary>Sets the relay state of a meter.</summary>
    public void SetRelayState(string meterNo, string state) => this.relay[meterNo] = state;

    /// <summary>Picks the first <paramref name="count"/> meters, electricity and water in fleet proportion (all when null or larger).</summary>
    public IReadOnlyList<SimMeter> Select(int? count)
    {
        var snapshot = this.All;
        if (count is null || count.Value >= snapshot.Count)
        {
            return snapshot;
        }

        int n = Math.Max(0, count.Value);
        var e = snapshot.Where(m => m.IsElectricity).ToList();
        var w = snapshot.Where(m => !m.IsElectricity).ToList();
        int ne = snapshot.Count == 0 ? 0 : (int)Math.Round((double)n * e.Count / snapshot.Count, MidpointRounding.AwayFromZero);
        ne = Math.Min(ne, e.Count);
        int nw = Math.Min(n - ne, w.Count);
        return [.. e.Take(ne), .. w.Take(nw)];
    }

    /// <summary>Takes over relay states from hes.meter and adds meters commissioned by an earlier run (present in hes.commissioning). Other meters in hes.meter are ignored.</summary>
    public void AddKnown(IEnumerable<(string MeterNo, string ServiceType, string RelayState, bool Commissioned)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        lock (this.gate)
        {
            foreach (var r in rows)
            {
                if (!this.byNo.ContainsKey(r.MeterNo) && r.Commissioned && r.ServiceType is "E" or "W")
                {
                    // Attributes follow from the meter number; the register anchor of a meter commissioned in an
                    // earlier run is not stored in hes, so it restarts from the fleet epoch (documented limitation).
                    var m = FleetBuilder.Create(r.MeterNo, r.ServiceType[0], this.options.Seed, this.options.CommercialShare, this.options.ThreePhaseShare, this.options.Epoch);
                    m = FleetBuilder.Finish(m with { IsCommissioned = true }, false, this.options, this.consumption);
                    this.all.Add(m);
                    this.byNo[m.MeterNo] = m;
                }

                if (this.byNo.ContainsKey(r.MeterNo))
                {
                    this.relay[r.MeterNo] = r.RelayState;
                }
            }
        }
    }

    /// <summary>Creates new meters with the next free numbers and adds them to the fleet.</summary>
    public IReadOnlyList<SimMeter> Commission(int count, DateOnly localDate, int salt)
    {
        var created = new List<SimMeter>();
        lock (this.gate)
        {
            for (int i = 0; i < count; i++)
            {
                var r = new DetRandom(this.options.Seed, salt, this.all.Count, DetRandom.Tag("commission"));
                char type = r.Chance(70) ? 'E' : 'W';
                string prefix = type == 'E' ? "EM" : "WM";
                int first = type == 'E' ? this.options.FirstElectricityNumber : this.options.FirstWaterNumber;
                int next = this.all.Where(m => m.MeterNo.StartsWith(prefix, StringComparison.Ordinal) && !m.MeterNo.StartsWith(prefix + "9", StringComparison.Ordinal))
                    .Select(m => int.TryParse(m.MeterNo.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : 0)
                    .DefaultIfEmpty(first - 1)
                    .Max() + 1;
                string no = prefix + next.ToString(CultureInfo.InvariantCulture);
                var meter = FleetBuilder.Create(no, type, this.options.Seed, this.options.CommercialShare, this.options.ThreePhaseShare, localDate);
                var rr = new DetRandom(this.options.Seed, meter.Key, DetRandom.Tag("new-register"));
                meter = meter with { RegisterBase = Math.Round((decimal)(rr.NextDouble() * 5), 3), IsCommissioned = true };
                this.all.Add(meter);
                this.byNo[no] = meter;
                created.Add(meter);
            }
        }

        return created;
    }
}

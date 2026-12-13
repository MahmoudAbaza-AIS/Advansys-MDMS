using System.Globalization;
using Advansys.HesSim.Options;
using Advansys.Mdms.Landing;

namespace Advansys.HesSim.Generation;

/// <summary>A meter of the simulated fleet.</summary>
public sealed record SimMeter
{
    /// <summary>Gets the meter number (EM100001, WM200001, ...).</summary>
    public required string MeterNo { get; init; }

    /// <summary>Gets the serial number.</summary>
    public required string SerialNo { get; init; }

    /// <summary>Gets the service type: E electricity, W water.</summary>
    public required char ServiceType { get; init; }

    /// <summary>Gets the MDMS device configuration code (ELEC-1P, ELEC-3P, WATER).</summary>
    public required string ConfigCode { get; init; }

    /// <summary>Gets the manufacturer (fictitious).</summary>
    public required string Manufacturer { get; init; }

    /// <summary>Gets the model (fictitious).</summary>
    public required string Model { get; init; }

    /// <summary>Gets the firmware version.</summary>
    public required string Firmware { get; init; }

    /// <summary>Gets the simulated communication address.</summary>
    public required string CommAddress { get; init; }

    /// <summary>Gets the customer class: R residential, C commercial.</summary>
    public required char CustomerClass { get; init; }

    /// <summary>Gets the mean consumption per 24-hour day (kWh or m3).</summary>
    public required decimal DailyMean { get; init; }

    /// <summary>Gets the reactive/active ratio (electricity only).</summary>
    public decimal ReactiveRatio { get; init; }

    /// <summary>Gets the register dial maximum (999999.999 kWh or 99999.999 m3).</summary>
    public required decimal DialMax { get; init; }

    /// <summary>Gets the register value at the start of <see cref="AnchorDate"/>.</summary>
    public decimal RegisterBase { get; init; }

    /// <summary>Gets the local date the register is anchored at (installation or commissioning date).</summary>
    public required DateOnly AnchorDate { get; init; }

    /// <summary>Gets a value indicating whether the register passes the dial maximum on the rollover date.</summary>
    public bool IsRollover { get; init; }

    /// <summary>Gets a value indicating whether the meter was commissioned at run time (not part of the master data).</summary>
    public bool IsCommissioned { get; init; }

    /// <summary>Gets the stable random key of the meter.</summary>
    public long Key => DetRandom.Tag(this.MeterNo);

    /// <summary>Gets a value indicating whether this is an electricity meter.</summary>
    public bool IsElectricity => this.ServiceType == 'E';
}

/// <summary>Channel definitions per service type (assumption A-03, LandingContract).</summary>
public static class Channels
{
    /// <summary>Electricity dial maximum (kWh).</summary>
    public const decimal ElecDialMax = 999999.999m;

    /// <summary>Water dial maximum (m3).</summary>
    public const decimal WaterDialMax = 99999.999m;

    /// <summary>Interval channels of a service type: code, unit, minutes.</summary>
    public static IReadOnlyList<(string Code, string Uom, int Minutes)> Intervals(char serviceType) => serviceType == 'E'
        ? [(LandingContract.ElecActive, "kWh", 15), (LandingContract.ElecReactive, "kvarh", 15)]
        : [(LandingContract.WaterVolume, "m3", 60)];

    /// <summary>Main interval channel (the one the register accumulates).</summary>
    public static (string Code, string Uom, int Minutes) MainChannel(char serviceType) => Intervals(serviceType)[0];

    /// <summary>Register channel of a service type.</summary>
    public static (string Code, string Uom) Register(char serviceType) => serviceType == 'E'
        ? (LandingContract.ElecRegister, "kWh")
        : (LandingContract.WaterRegister, "m3");
}

/// <summary>Builds the deterministic fleet from the seed.</summary>
public static class FleetBuilder
{
    /// <summary>Builds the base fleet: electricity meters first, then water meters.</summary>
    public static IReadOnlyList<SimMeter> Build(FleetOptions options, ConsumptionModel consumption)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(consumption);
        int nE = Math.Max(0, options.ElectricityMeters);
        int nW = Math.Max(0, options.WaterMeters);
        int rollover = Math.Max(0, options.RolloverMeters);
        int rollE = nE == 0 ? 0 : nW == 0 ? rollover : (rollover + 1) / 2;
        int rollW = rollover - rollE;
        var rollEIdx = Spread(rollE, nE);
        var rollWIdx = Spread(rollW, nW);

        var list = new List<SimMeter>(nE + nW);
        for (int i = 0; i < nE; i++)
        {
            string no = "EM" + (options.FirstElectricityNumber + i).ToString(CultureInfo.InvariantCulture);
            list.Add(Finish(Create(no, 'E', options.Seed, options.CommercialShare, options.ThreePhaseShare, options.Epoch), rollEIdx.Contains(i), options, consumption));
        }

        for (int i = 0; i < nW; i++)
        {
            string no = "WM" + (options.FirstWaterNumber + i).ToString(CultureInfo.InvariantCulture);
            list.Add(Finish(Create(no, 'W', options.Seed, options.CommercialShare, options.ThreePhaseShare, options.Epoch), rollWIdx.Contains(i), options, consumption));
        }

        return list;
    }

    /// <summary>Creates a meter (without register base) from its number; used for the fleet and for commissioning.</summary>
    public static SimMeter Create(string meterNo, char serviceType, int seed, double commercialShare, double threePhaseShare, DateOnly anchor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(meterNo);
        var r = new DetRandom(seed, DetRandom.Tag(meterNo), DetRandom.Tag("meter"));
        bool commercial = r.NextDouble() < commercialShare;
        char cls = commercial ? 'C' : 'R';
        if (serviceType == 'E')
        {
            bool threePhase = commercial || r.NextDouble() < threePhaseShare;
            double mean = commercial ? 40 + (r.NextDouble() * 80) : threePhase ? 12 + (r.NextDouble() * 13) : 6 + (r.NextDouble() * 8);
            return new SimMeter
            {
                MeterNo = meterNo,
                SerialNo = "SN" + meterNo,
                ServiceType = 'E',
                ConfigCode = threePhase ? "ELEC-3P" : "ELEC-1P",
                Manufacturer = "Simulated Metering",
                Model = threePhase ? "SIM-E3" : "SIM-E1",
                Firmware = r.Chance(70) ? "2.4.1" : "2.3.7",
                CommAddress = string.Create(CultureInfo.InvariantCulture, $"10.{r.Next(16, 32)}.{r.Next(0, 256)}.{r.Next(1, 255)}"),
                CustomerClass = cls,
                DailyMean = Math.Round((decimal)mean, 3),
                ReactiveRatio = Math.Round((decimal)(0.15 + (r.NextDouble() * 0.3)), 3),
                DialMax = Channels.ElecDialMax,
                AnchorDate = anchor,
            };
        }

        double wmean = commercial ? 2 + (r.NextDouble() * 6) : 0.3 + (r.NextDouble() * 0.6);
        return new SimMeter
        {
            MeterNo = meterNo,
            SerialNo = "SN" + meterNo,
            ServiceType = 'W',
            ConfigCode = "WATER",
            Manufacturer = "Simulated Metering",
            Model = "SIM-W1",
            Firmware = r.Chance(70) ? "1.8.0" : "1.7.5",
            CommAddress = "LORA-" + r.NextULong().ToString("X12", CultureInfo.InvariantCulture)[..12],
            CustomerClass = cls,
            DailyMean = Math.Round((decimal)wmean, 3),
            DialMax = Channels.WaterDialMax,
            AnchorDate = anchor,
        };
    }

    /// <summary>Sets the register base: a random value for normal meters, or a value that passes the dial maximum on the rollover date.</summary>
    public static SimMeter Finish(SimMeter meter, bool rollover, FleetOptions options, ConsumptionModel consumption)
    {
        ArgumentNullException.ThrowIfNull(meter);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(consumption);
        if (!rollover)
        {
            var r = new DetRandom(options.Seed, meter.Key, DetRandom.Tag("register"));
            decimal baseValue = Math.Round(meter.DialMax * (decimal)(0.1 + (r.NextDouble() * 0.4)), 3);
            return meter with { RegisterBase = baseValue };
        }

        // Register at the start of the rollover date is just below the dial maximum, so it passes it during that day.
        var probe = meter with { RegisterBase = 0m, IsRollover = true };
        var rolloverDate = options.Rollover;
        decimal before = consumption.Cumulative(probe, rolloverDate.AddDays(-1));
        decimal half = Math.Round(consumption.DailyTotal(probe, rolloverDate) / 2m, 4);
        decimal target = meter.DialMax - half;
        return probe with { RegisterBase = ConsumptionModel.Wrap(target - before, meter.DialMax) };
    }

    private static HashSet<int> Spread(int count, int total)
    {
        var set = new HashSet<int>();
        for (int k = 0; k < count && total > 0; k++)
        {
            set.Add((int)((long)(k + 1) * total / (count + 1)));
        }

        return set;
    }
}

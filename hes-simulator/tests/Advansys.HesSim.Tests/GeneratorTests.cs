using Advansys.HesSim.Generation;
using Advansys.Mdms.Landing;

namespace Advansys.HesSim.Tests;

/// <summary>Fleet, readings, daylight saving, register continuity and rollover, payload hash.</summary>
public sealed class GeneratorTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);

    [Fact]
    public void Default_fleet_has_2000_meters_with_expected_numbers_and_configs()
    {
        var ctx = Sim.Context(new Options.SimulatorOptions());
        var fleet = ctx.Fleet.BaseFleet;
        Assert.Equal(2000, fleet.Count);
        Assert.Equal(1400, fleet.Count(m => m.IsElectricity));
        Assert.Equal("EM100001", fleet[0].MeterNo);
        Assert.Equal("EM101400", fleet[1399].MeterNo);
        Assert.Equal("WM200001", fleet[1400].MeterNo);
        Assert.Equal("WM200600", fleet[^1].MeterNo);
        Assert.All(fleet.Where(m => m.IsElectricity), m => Assert.Contains(m.ConfigCode, new[] { "ELEC-1P", "ELEC-3P" }));
        Assert.All(fleet.Where(m => !m.IsElectricity), m => Assert.Equal("WATER", m.ConfigCode));
        Assert.Contains(fleet, m => m.ConfigCode == "ELEC-3P");
        Assert.Contains(fleet, m => m.ConfigCode == "ELEC-1P");
        Assert.Equal(4, fleet.Count(m => m.IsRollover));
        Assert.Equal(2, fleet.Count(m => m.IsRollover && m.IsElectricity));
        Assert.Equal(fleet.Count, fleet.Select(m => m.SerialNo).Distinct().Count());
        double commercial = fleet.Count(m => m.CustomerClass == 'C') / (double)fleet.Count;
        Assert.InRange(commercial, 0.13, 0.23);
    }

    [Fact]
    public void Same_seed_gives_same_fleet_and_readings()
    {
        var a = Sim.Context();
        var b = Sim.Context();
        Assert.Equal(a.Fleet.BaseFleet, b.Fleet.BaseFleet);
        foreach (var meter in a.Fleet.BaseFleet.Take(10).Concat(a.Fleet.BaseFleet.TakeLast(5)))
        {
            var ma = a.Generator.Generate(meter, Day, Sim.Now);
            var mb = b.Generator.Generate(b.Fleet.Find(meter.MeterNo)!, Day, Sim.Now);
            Assert.Equal(ma.Intervals, mb.Intervals);
            Assert.Equal(ma.Registers, mb.Registers);
            Assert.Equal(ma.PayloadHash(), mb.PayloadHash());
            Assert.NotEqual(ma.CorrId, mb.CorrId); // unique per delivered message
        }
    }

    [Fact]
    public void Different_seed_gives_different_readings()
    {
        var a = Sim.Context(Sim.Options(seed: 1));
        var b = Sim.Context(Sim.Options(seed: 2));
        var ma = a.Generator.Generate(a.Fleet.BaseFleet[0], Day, Sim.Now);
        var mb = b.Generator.Generate(b.Fleet.BaseFleet[0], Day, Sim.Now);
        Assert.NotEqual(ma.PayloadHash(), mb.PayloadHash());
    }

    [Theory]
    [InlineData("2026-04-24", 92, 23)]
    [InlineData("2026-10-29", 100, 25)]
    [InlineData("2026-12-01", 96, 24)]
    public void Daylight_saving_days_have_92_or_100_quarter_hours(string date, int quarterHours, int hours)
    {
        var ctx = Sim.Context();
        var d = DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture);
        var elec = ctx.Generator.Generate(ctx.Fleet.BaseFleet[0], d, Sim.Now);
        var water = ctx.Generator.Generate(ctx.Fleet.BaseFleet.First(m => !m.IsElectricity), d, Sim.Now);
        Assert.Equal(quarterHours, elec.Intervals.Count(i => i.Channel == LandingContract.ElecActive));
        Assert.Equal(quarterHours, elec.Intervals.Count(i => i.Channel == LandingContract.ElecReactive));
        Assert.Equal(hours, water.Intervals.Count(i => i.Channel == LandingContract.WaterVolume));
        Assert.Equal(Enumerable.Range(1, quarterHours).Select(i => (short)i), elec.Intervals.Where(i => i.Channel == LandingContract.ElecActive).Select(i => i.SeqNo));
        var (start, end) = ctx.Calendar.DayBoundsUtc(d);
        Assert.Equal(start, elec.Intervals[0].StartUtc);
        Assert.Equal(end, elec.Intervals.Where(i => i.Channel == LandingContract.ElecActive).Max(i => i.StartUtc).AddMinutes(15));
        Assert.Equal(end, elec.Registers.Single().ReadAtUtc);
        Assert.Equal(3, elec.ChannelCount);
        Assert.Equal(2, water.ChannelCount);
    }

    [Fact]
    public void Register_is_previous_register_plus_interval_sum()
    {
        var ctx = Sim.Context();
        foreach (var meter in ctx.Fleet.BaseFleet.Where(m => !m.IsRollover).Take(5).Concat(ctx.Fleet.BaseFleet.Where(m => !m.IsElectricity).Take(3)))
        {
            var main = Channels.MainChannel(meter.ServiceType).Code;
            decimal previous = ctx.Generator.Generate(meter, Day.AddDays(-1), Sim.Now).Registers[0].Value!.Value;
            for (var d = Day; d < Day.AddDays(5); d = d.AddDays(1))
            {
                var msg = ctx.Generator.Generate(meter, d, Sim.Now);
                decimal sum = msg.Intervals.Where(i => i.Channel == main).Sum(i => i.Value!.Value);
                Assert.Equal(previous + sum, msg.Registers[0].Value);
                Assert.All(msg.Intervals, i => Assert.True(i.Value >= 0));
                previous = msg.Registers[0].Value!.Value;
            }
        }
    }

    [Fact]
    public void Rollover_meters_pass_the_dial_maximum_on_the_rollover_date()
    {
        var ctx = Sim.Context(new Options.SimulatorOptions());
        var rollover = ctx.Options.Fleet.Rollover;
        var meters = ctx.Fleet.BaseFleet.Where(m => m.IsRollover).ToList();
        Assert.Equal(4, meters.Count);
        foreach (var m in meters)
        {
            var main = Channels.MainChannel(m.ServiceType).Code;
            decimal before = ctx.Generator.Generate(m, rollover.AddDays(-1), Sim.Now).Registers[0].Value!.Value;
            var msg = ctx.Generator.Generate(m, rollover, Sim.Now);
            decimal after = msg.Registers[0].Value!.Value;
            decimal sum = msg.Intervals.Where(i => i.Channel == main).Sum(i => i.Value!.Value);
            Assert.True(before > m.DialMax - sum, $"{m.MeterNo}: {before} should be within one day of {m.DialMax}");
            Assert.True(after < before, $"{m.MeterNo}: register should wrap ({before} -> {after})");
            Assert.Equal(before + sum - (m.DialMax + 0.001m), after);
        }
    }

    [Fact]
    public void Payload_hash_is_stable_and_follows_the_landing_contract()
    {
        var ctx = Sim.Context();
        var msg = ctx.Generator.Generate(ctx.Fleet.BaseFleet[0], Day, Sim.Now);
        string expected = LandingContract.PayloadHash(
            msg.Intervals.Select(i => new LandingInterval(i.Channel, i.Uom, i.SeqNo, i.Value)),
            msg.Registers.Select(r => new LandingRegister(r.Channel, r.Uom, r.Value)));
        Assert.Equal(expected, msg.PayloadHash());
        Assert.Matches("^[0-9a-f]{64}$", msg.PayloadHash());
        Assert.Equal(msg.PayloadHash(), msg.Redeliver().PayloadHash());
        Assert.Equal(msg.PayloadHash(), (msg with { Intervals = msg.Intervals.Reverse().ToList() }).PayloadHash());
        var changed = msg with { Intervals = msg.Intervals.Select((v, i) => i == 0 ? v with { Value = v.Value + 0.0001m } : v).ToList() };
        Assert.NotEqual(msg.PayloadHash(), changed.PayloadHash());

        // A fixed, hand-built message hashes to the same value forever (guards against accidental contract changes).
        var fixedMsg = LandingContract.PayloadHash([new LandingInterval("E_AI", "kWh", 1, 0.25m)], [new LandingRegister("E_AI_REG", "kWh", 10m)]);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("I|E_AI|kWh|1|0.2500\nR|E_AI_REG|kWh|10.000000\n"u8)), fixedMsg);
    }

    [Fact]
    public void Dst_days_of_2026_are_listed()
    {
        var ctx = Sim.Context();
        var days = ctx.Calendar.NonStandardDays(2026);
        Assert.Equal([new DateOnly(2026, 4, 24), new DateOnly(2026, 10, 29)], days.Select(d => d.Date));
    }

    [Fact]
    public void Master_data_files_match_the_fleet()
    {
        var ctx = Sim.Context(new Options.SimulatorOptions());
        var files = new Services.MasterDataExporter(ctx).Build();
        Assert.Equal(Services.MasterDataExporter.FileNames.Order(StringComparer.Ordinal), files.Keys.Order(StringComparer.Ordinal));
        static int Rows(string csv) => csv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length - 1;
        Assert.Equal(1400, Rows(files["accounts.csv"]));
        Assert.Equal(2000, Rows(files["service_points.csv"]));
        Assert.Equal(2000, Rows(files["devices.csv"]));
        Assert.Equal(2000, Rows(files["installs.csv"]));
        Assert.Contains("\nEM100001,", files["devices.csv"], StringComparison.Ordinal);
        Assert.Contains("\nWM200600,", files["installs.csv"], StringComparison.Ordinal);
        Assert.Equal(files["devices.csv"], new Services.MasterDataExporter(Sim.Context(new Options.SimulatorOptions())).Build()["devices.csv"]);
        Assert.True(new Services.MasterDataExporter(ctx).BuildZip().Length > 1000);
    }
}

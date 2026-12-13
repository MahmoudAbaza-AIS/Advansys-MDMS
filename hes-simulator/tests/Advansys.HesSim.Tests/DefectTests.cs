using Advansys.HesSim.Generation;
using Advansys.HesSim.Services;
using Advansys.Mdms.Landing;

namespace Advansys.HesSim.Tests;

/// <summary>Each of the ten defects, applied on its own.</summary>
public sealed class DefectTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);
    private readonly SimContext ctx = Sim.Context();

    private SimMeter Elec => this.ctx.Fleet.BaseFleet.First(m => m.IsElectricity && !m.IsRollover);

    private SimMeter Water => this.ctx.Fleet.BaseFleet.First(m => !m.IsElectricity && !m.IsRollover);

    [Fact]
    public void All_ten_defect_types_exist_and_parse()
    {
        Assert.Equal(10, DefectInjector.All.Count);
        Assert.Equal(DefectInjector.All, DefectInjector.Parse("all"));
        Assert.Equal([DefectType.Spike, DefectType.ZeroDay], DefectInjector.Parse("spike, zero-day"));
        Assert.Throws<ArgumentException>(() => DefectInjector.Parse("bogus"));
    }

    [Theory]
    [InlineData(DefectVariant.ShortGap, 1, 4)]
    [InlineData(DefectVariant.LongGap, 16, 40)]
    public void Missing_intervals_keep_every_row_with_null_values(DefectVariant variant, int min, int max)
    {
        var (clean, bad) = this.Apply(this.Elec, DefectType.MissingIntervals, variant);
        Assert.Equal(clean.Intervals.Count, bad.Intervals.Count);
        var nulls = bad.Intervals.Where(i => i.Channel == LandingContract.ElecActive && i.Value is null).Select(i => (int)i.SeqNo).ToList();
        Assert.InRange(nulls.Count, min, max);
        Assert.Equal(Enumerable.Range(nulls[0], nulls.Count), nulls); // one contiguous run
        Assert.Equal(nulls.Count, bad.Intervals.Count(i => i.Channel == LandingContract.ElecReactive && i.Value is null));
        Assert.Equal(clean.Registers, bad.Registers);
    }

    [Fact]
    public void Spike_multiplies_one_interval_by_20_to_60()
    {
        var (clean, bad) = this.Apply(this.Elec, DefectType.Spike);
        var diff = Diff(clean, bad);
        var (c, b) = Assert.Single(diff);
        Assert.InRange(b.Value!.Value / c.Value!.Value, 19.9m, 60.1m);
    }

    [Fact]
    public void Negative_makes_one_interval_negative()
    {
        var (clean, bad) = this.Apply(this.Water, DefectType.Negative);
        var (c, b) = Assert.Single(Diff(clean, bad));
        Assert.True(b.Value < 0);
        Assert.Equal(-Math.Abs(c.Value!.Value), b.Value);
    }

    [Fact]
    public void Zero_day_sets_every_interval_to_zero_and_holds_the_register()
    {
        var (_, bad) = this.Apply(this.Elec, DefectType.ZeroDay);
        Assert.All(bad.Intervals, i => Assert.Equal(0m, i.Value));
        Assert.Equal(Math.Round(this.ctx.Consumption.RegisterEnd(this.Elec, Day.AddDays(-1)), 6), bad.Registers[0].Value);
    }

    [Theory]
    [InlineData('E', "Wh")]
    [InlineData('W', "L")]
    public void Wrong_unit_sends_wh_or_litres_times_1000(char service, string uom)
    {
        var meter = service == 'E' ? this.Elec : this.Water;
        var (clean, bad) = this.Apply(meter, DefectType.WrongUnit);
        var main = Channels.MainChannel(service).Code;
        var cm = clean.Intervals.Where(i => i.Channel == main).ToList();
        var bm = bad.Intervals.Where(i => i.Channel == main).ToList();
        Assert.All(bm, i => Assert.Equal(uom, i.Uom));
        Assert.Equal(cm.Select(i => i.Value * 1000m), bm.Select(i => i.Value));
        Assert.Equal(clean.Registers, bad.Registers);
        Assert.Equal(clean.Intervals.Where(i => i.Channel != main), bad.Intervals.Where(i => i.Channel != main));
    }

    [Theory]
    [InlineData(DefectVariant.SameId)]
    [InlineData(DefectVariant.NewId)]
    public void Duplicate_sends_the_same_content_twice(DefectVariant variant)
    {
        var clean = this.ctx.Generator.Generate(this.Elec, Day, Sim.Now);
        var sent = DefectInjector.Apply(clean, this.Elec, DefectType.Duplicate, new DetRandom(1), 0m, variant);
        Assert.Equal(2, sent.Count);
        Assert.Equal(sent[0].PayloadHash(), sent[1].PayloadHash());
        Assert.NotEqual(sent[0].CorrId, sent[1].CorrId);
        Assert.Equal(sent[0].Intervals, sent[1].Intervals);
        if (variant == DefectVariant.SameId)
        {
            Assert.Equal(sent[0].BatchRef, sent[1].BatchRef);
        }
        else
        {
            Assert.NotEqual(sent[0].BatchRef, sent[1].BatchRef);
        }
    }

    [Fact]
    public void Malformed_truncates_the_interval_list()
    {
        var (clean, bad) = this.Apply(this.Elec, DefectType.Malformed, DefectVariant.Truncate);
        int n = clean.Intervals.Count(i => i.Channel == LandingContract.ElecActive);
        int m = bad.Intervals.Count(i => i.Channel == LandingContract.ElecActive);
        Assert.InRange(m, 1, n - 1);
        Assert.Equal(Enumerable.Range(1, m).Select(i => (short)i), bad.Intervals.Where(i => i.Channel == LandingContract.ElecActive).Select(i => i.SeqNo));
    }

    [Fact]
    public void Malformed_renames_a_channel()
    {
        var (_, bad) = this.Apply(this.Water, DefectType.Malformed, DefectVariant.RenameChannel);
        Assert.DoesNotContain(bad.Intervals, i => i.Channel == LandingContract.WaterVolume);
        Assert.Contains(bad.Intervals, i => i.Channel == "W_VOLX");
    }

    [Fact]
    public void Unknown_meter_uses_a_number_outside_the_fleet()
    {
        var (clean, bad) = this.Apply(this.Elec, DefectType.UnknownMeter);
        Assert.Matches("^EM9[0-9]{5}$", bad.MeterNo);
        Assert.Null(this.ctx.Fleet.Find(bad.MeterNo));
        Assert.Contains(bad.MeterNo, bad.BatchRef, StringComparison.Ordinal);
        Assert.Equal(clean.PayloadHash(), bad.PayloadHash());
    }

    [Fact]
    public void Register_decrease_goes_below_yesterday()
    {
        var (_, bad) = this.Apply(this.Elec, DefectType.RegisterDecrease);
        decimal yesterday = this.ctx.Consumption.RegisterEnd(this.Elec, Day.AddDays(-1));
        Assert.True(bad.Registers[0].Value < yesterday);
        Assert.True(yesterday < this.Elec.DialMax * 0.9m);
    }

    [Fact]
    public void Register_decrease_is_never_picked_for_rollover_meters()
    {
        var rollover = this.ctx.Fleet.BaseFleet.First(m => m.IsRollover);
        var rng = new DetRandom(5);
        for (int i = 0; i < 200; i++)
        {
            Assert.NotEqual(DefectType.RegisterDecrease, DefectInjector.Pick([DefectType.RegisterDecrease, DefectType.Spike], rollover, rng));
        }
    }

    [Fact]
    public void Register_mismatch_breaks_register_equals_previous_plus_sum()
    {
        var (clean, bad) = this.Apply(this.Elec, DefectType.RegisterMismatch);
        Assert.Equal(clean.Intervals, bad.Intervals);
        Assert.True(bad.Registers[0].Value > clean.Registers[0].Value);
    }

    [Fact]
    public void Factory_applies_defects_at_roughly_the_requested_share_and_corrections_are_resends()
    {
        var fleet = Sim.Context(new Options.SimulatorOptions());
        int defects = 0, corrections = 0;
        foreach (var m in fleet.Fleet.BaseFleet)
        {
            var p = fleet.Factory.Produce(m, Day, Sim.Now, 10, DefectInjector.All, 30, 0, false);
            defects += p.Defect is null ? 0 : 1;
            if (p.Correction is { } c)
            {
                corrections++;
                Assert.True(c.IsResend);
                Assert.Equal(p.Messages[0].BatchRef, c.BatchRef);
                Assert.NotEqual(p.Messages[0].PayloadHash(), c.PayloadHash());
            }
        }

        Assert.InRange(defects, 150, 250);
        Assert.InRange(corrections, 20, 90);
    }

    private static List<(IntervalValue Clean, IntervalValue Bad)> Diff(LandingMessage clean, LandingMessage bad) =>
        clean.Intervals.Zip(bad.Intervals).Where(p => p.First != p.Second).ToList();

    private (LandingMessage Clean, LandingMessage Bad) Apply(SimMeter meter, DefectType type, DefectVariant variant = DefectVariant.Any)
    {
        var clean = this.ctx.Generator.Generate(meter, Day, Sim.Now);
        var result = DefectInjector.Apply(clean, meter, type, new DetRandom(42, (long)type), this.ctx.Consumption.RegisterEnd(meter, Day.AddDays(-1)), variant);
        var bad = Assert.Single(result);
        Assert.StartsWith(type.ToString(), bad.Defect, StringComparison.Ordinal);
        return (clean, bad);
    }
}

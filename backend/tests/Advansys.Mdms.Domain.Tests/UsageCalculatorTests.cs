using Advansys.Mdms.Domain.Time;
using Advansys.Mdms.Domain.Usage;
using Advansys.Mdms.Domain.Vee;

namespace Advansys.Mdms.Domain.Tests;

/// <summary>Billing determinants and eligibility of <see cref="UsageCalculator"/> (eligibility PROPOSED, Q-06).</summary>
public sealed class UsageCalculatorTests
{
    private static readonly LocalCalendar Cairo = LocalCalendar.ForId("Africa/Cairo");
    private static readonly DateOnly Day = new(2026, 12, 10);

    private static List<UsageInterval> Intervals(DateOnly day, decimal value, string quality = Quality.Valid, int minutes = 15, int? count = null)
    {
        var (start, _) = Cairo.DayBoundsUtc(day);
        var n = count ?? Cairo.IntervalCount(day, minutes);
        return Enumerable.Range(0, n).Select(i => new UsageInterval(start.AddMinutes(i * minutes), minutes, value, quality)).ToList();
    }

    private static UsageDay Final(DateOnly day, int missing = 0, int estimated = 0, int edited = 0) => new(day, "FINAL", missing, estimated, edited);

    private static decimal? Qty(UsageResult r, string code, string? tou = null)
        => r.Determinants.Single(d => d.Code == code && d.TouPeriod == tou).Quantity;

    [Fact]
    public void Electricity_totals_demand_reactive_and_power_factor()
    {
        var input = new UsageInput("E", Day, Day, true, [Final(Day)], Intervals(Day, 0.25m), Intervals(Day, 0.1m), [], true);
        var r = UsageCalculator.Calculate(input, Cairo);

        Assert.True(r.Eligible);
        Assert.Empty(r.Issues);
        Assert.Equal(24m, Qty(r, "TOTAL_KWH"));
        Assert.Equal(1m, Qty(r, "MAX_DEMAND_KW")); // 0.25 kWh per quarter hour = 1 kW
        Assert.Equal(9.6m, Qty(r, "TOTAL_KVARH"));
        var expectedPf = Math.Round(24m / (decimal)Math.Sqrt((double)((24m * 24m) + (9.6m * 9.6m))), 4);
        Assert.Equal(expectedPf, Qty(r, "AVG_PF"));
        Assert.Equal("kWh", r.Determinants.Single(d => d.Code == "TOTAL_KWH").Uom);
    }

    [Fact]
    public void Water_has_only_total_cubic_metres()
    {
        var r = UsageCalculator.Calculate(new UsageInput("W", Day, Day, true, [Final(Day)], Intervals(Day, 0.01m, minutes: 60), [], [], true), Cairo);
        var d = Assert.Single(r.Determinants);
        Assert.Equal("TOTAL_M3", d.Code);
        Assert.Equal("m3", d.Uom);
        Assert.Equal(0.24m, d.Quantity);
    }

    [Fact]
    public void Time_of_use_splits_energy_by_local_time()
    {
        // Peak 18:00-22:00 local every day; Cairo is UTC+2 in December, so 16:00-20:00 UTC.
        var tou = new[] { new TouPeriod("PEAK", 18 * 60, 22 * 60, 0b1111111), new TouPeriod("OFFPEAK", 0, 18 * 60, 0b1111111), new TouPeriod("OFFPEAK", 22 * 60, 24 * 60, 0b1111111) };
        var r = UsageCalculator.Calculate(new UsageInput("E", Day, Day, true, [Final(Day)], Intervals(Day, 0.25m), [], tou, true), Cairo);
        Assert.Equal(4m, Qty(r, "KWH_TOU", "PEAK")); // 4 h x 1 kWh
        Assert.Equal(20m, Qty(r, "KWH_TOU", "OFFPEAK"));
    }

    [Fact]
    public void Rejected_and_pending_intervals_are_not_counted()
    {
        var values = Intervals(Day, 0.25m);
        values[0] = values[0] with { Quality = Quality.Rejected };
        values[1] = values[1] with { Quality = Quality.Pending };
        values[2] = values[2] with { Value = null };
        values[3] = values[3] with { Quality = Quality.Estimated };
        var r = UsageCalculator.Calculate(new UsageInput("E", Day, Day, true, [Final(Day, estimated: 1)], values, [], [], true), Cairo);
        Assert.Equal(23.25m, Qty(r, "TOTAL_KWH")); // 93 usable intervals x 0.25
        Assert.Equal(1, r.EstimatedCount);
    }

    [Fact]
    public void Maximum_demand_uses_the_interval_length()
    {
        var values = Intervals(Day, 0.5m, minutes: 30);
        var r = UsageCalculator.Calculate(new UsageInput("E", Day, Day, true, [Final(Day)], values, [], [], true), Cairo);
        Assert.Equal(1m, Qty(r, "MAX_DEMAND_KW")); // 0.5 kWh in 30 minutes = 1 kW
    }

    [Fact]
    public void Missing_day_pending_day_missing_intervals_and_no_meter_hold_the_result()
    {
        var r = UsageCalculator.Calculate(
            new UsageInput("E", Day, Day.AddDays(2), true, [new UsageDay(Day, "PENDING", 0, 0, 0), Final(Day.AddDays(1), missing: 3)], [], [], [], false),
            Cairo);
        Assert.False(r.Eligible);
        Assert.Contains(r.Issues, i => i.Code == "NO_METER");
        Assert.Contains(r.Issues, i => i.Code == "PENDING" && i.Date == Day);
        Assert.Contains(r.Issues, i => i.Code == "MISSING" && i.Date == Day.AddDays(1));
        Assert.Contains(r.Issues, i => i.Code == "NO_DATA" && i.Date == Day.AddDays(2));
        Assert.Equal(3, r.MissingCount);
    }

    [Fact]
    public void Estimated_intervals_are_held_only_when_not_allowed()
    {
        var days = new[] { Final(Day, estimated: 2, edited: 1) };
        var held = UsageCalculator.Calculate(new UsageInput("E", Day, Day, false, days, Intervals(Day, 0.25m), [], [], true), Cairo);
        var allowed = UsageCalculator.Calculate(new UsageInput("E", Day, Day, true, days, Intervals(Day, 0.25m), [], [], true), Cairo);
        Assert.False(held.Eligible);
        Assert.Contains(held.Issues, i => i.Code == "ESTIMATED");
        Assert.True(allowed.Eligible);
        Assert.Equal(2, allowed.EstimatedCount);
        Assert.Equal(1, allowed.EditedCount);
    }

    [Fact]
    public void No_intervals_gives_no_demand_and_no_power_factor()
    {
        var r = UsageCalculator.Calculate(new UsageInput("E", Day, Day, true, [Final(Day)], [], [], [], true), Cairo);
        Assert.Null(Qty(r, "MAX_DEMAND_KW"));
        Assert.Null(Qty(r, "AVG_PF"));
        Assert.Equal(0m, Qty(r, "TOTAL_KWH"));
    }

    [Fact]
    public void Daylight_saving_days_sum_every_interval()
    {
        var spring = new DateOnly(2026, 4, 24); // 23 hours, 92 quarter hours
        var autumn = new DateOnly(2026, 10, 29); // 25 hours, 100 quarter hours
        Assert.Equal(23m, Qty(UsageCalculator.Calculate(new UsageInput("E", spring, spring, true, [Final(spring)], Intervals(spring, 0.25m), [], [], true), Cairo), "TOTAL_KWH"));
        Assert.Equal(25m, Qty(UsageCalculator.Calculate(new UsageInput("E", autumn, autumn, true, [Final(autumn)], Intervals(autumn, 0.25m), [], [], true), Cairo), "TOTAL_KWH"));
    }
}

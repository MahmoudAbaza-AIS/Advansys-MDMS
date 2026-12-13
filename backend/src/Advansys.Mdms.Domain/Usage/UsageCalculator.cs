using Advansys.Mdms.Domain.Time;
using Advansys.Mdms.Domain.Vee;

namespace Advansys.Mdms.Domain.Usage;

/// <summary>One stored interval used for usage.</summary>
public sealed record UsageInterval(DateTime StartUtc, int Minutes, decimal? Value, string Quality);

/// <summary>A stored channel-day header used for eligibility.</summary>
public sealed record UsageDay(DateOnly Date, string Status, int MissingCount, int EstimatedCount, int EditedCount);

/// <summary>A time-of-use period in local minutes from midnight.</summary>
public sealed record TouPeriod(string Code, int StartMinute, int EndMinute, int DayMask);

/// <summary>Usage input for one service point and period (all meters installed in the period, concatenated).</summary>
public sealed record UsageInput(
    string ServiceType,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    bool AllowEstimated,
    IReadOnlyList<UsageDay> PrimaryDays,
    IReadOnlyList<UsageInterval> Primary,
    IReadOnlyList<UsageInterval> Reactive,
    IReadOnlyList<TouPeriod> Tou,
    bool HasMeter);

/// <summary>A calculated determinant.</summary>
public sealed record Determinant(string Code, string? Uom, decimal? Quantity, string? TouPeriod, int Sort);

/// <summary>A reason the result is held.</summary>
public sealed record UsageIssue(DateOnly? Date, string Code, string Message);

/// <summary>Result of a usage calculation.</summary>
public sealed record UsageResult(bool Eligible, IReadOnlyList<Determinant> Determinants, IReadOnlyList<UsageIssue> Issues, int EstimatedCount, int EditedCount, int MissingCount);

/// <summary>
/// Calculates billing determinants. Electricity: total kWh, kWh per TOU period, maximum demand (kW, highest interval
/// energy x 60 / interval minutes), total kvarh, average power factor. Water: total m3.
/// Eligibility (PROPOSED, Q-06): every local day of the period must have a FINAL day with no missing intervals;
/// estimated intervals are allowed only when <see cref="UsageInput.AllowEstimated"/> is true.
/// </summary>
public static class UsageCalculator
{
    /// <summary>Calculates usage.</summary>
    public static UsageResult Calculate(UsageInput input, LocalCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(calendar);
        var issues = new List<UsageIssue>();
        if (!input.HasMeter)
        {
            issues.Add(new(null, "NO_METER", "No meter installed at the service point in the period"));
        }

        var byDate = input.PrimaryDays.GroupBy(d => d.Date).ToDictionary(g => g.Key, g => g.ToList());
        for (var d = input.PeriodStart; d <= input.PeriodEnd; d = d.AddDays(1))
        {
            if (!byDate.TryGetValue(d, out var days))
            {
                issues.Add(new(d, "NO_DATA", "No validated data for the day"));
                continue;
            }

            if (days.Any(x => x.Status != "FINAL"))
            {
                issues.Add(new(d, "PENDING", "Day is held by an open exception"));
            }
            else if (days.Sum(x => x.MissingCount) > 0)
            {
                issues.Add(new(d, "MISSING", $"{days.Sum(x => x.MissingCount)} missing interval(s)"));
            }
            else if (!input.AllowEstimated && days.Sum(x => x.EstimatedCount) > 0)
            {
                issues.Add(new(d, "ESTIMATED", $"{days.Sum(x => x.EstimatedCount)} estimated interval(s) not allowed"));
            }
        }

        var usable = input.Primary.Where(i => i.Value is not null && i.Quality is not (Quality.Rejected or Quality.Pending)).ToList();
        var dets = new List<Determinant>();
        if (input.ServiceType == "E")
        {
            var total = usable.Sum(i => i.Value!.Value);
            dets.Add(new("TOTAL_KWH", "kWh", Math.Round(total, 3), null, 1));
            var sort = 2;
            foreach (var group in input.Tou.GroupBy(p => p.Code).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var sum = usable.Where(i => InPeriod(i.StartUtc, group, calendar)).Sum(i => i.Value!.Value);
                dets.Add(new("KWH_TOU", "kWh", Math.Round(sum, 3), group.Key, sort++));
            }

            var maxDemand = usable.Count == 0 ? (decimal?)null : usable.Max(i => i.Value!.Value * 60m / i.Minutes);
            dets.Add(new("MAX_DEMAND_KW", "kW", maxDemand is { } md ? Math.Round(md, 3) : null, null, 20));
            var reactive = input.Reactive.Where(i => i.Value is not null && i.Quality is not (Quality.Rejected or Quality.Pending)).Sum(i => i.Value!.Value);
            dets.Add(new("TOTAL_KVARH", "kvarh", Math.Round(reactive, 3), null, 21));
            var apparent = (decimal)Math.Sqrt((double)((total * total) + (reactive * reactive)));
            dets.Add(new("AVG_PF", null, apparent == 0 ? null : Math.Round(total / apparent, 4), null, 22));
        }
        else
        {
            dets.Add(new("TOTAL_M3", "m3", Math.Round(usable.Sum(i => i.Value!.Value), 3), null, 1));
        }

        return new UsageResult(
            issues.Count == 0,
            dets,
            issues,
            input.PrimaryDays.Sum(d => d.EstimatedCount),
            input.PrimaryDays.Sum(d => d.EditedCount),
            input.PrimaryDays.Sum(d => d.MissingCount));
    }

    private static bool InPeriod(DateTime startUtc, IEnumerable<TouPeriod> periods, LocalCalendar calendar)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(startUtc, DateTimeKind.Utc), calendar.Zone);
        var minute = (local.Hour * 60) + local.Minute;
        var dayBit = 1 << (int)local.DayOfWeek;
        return periods.Any(p => minute >= p.StartMinute && minute < p.EndMinute && (p.DayMask & dayBit) != 0);
    }
}

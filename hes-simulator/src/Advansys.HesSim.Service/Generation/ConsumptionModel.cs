using System.Collections.Concurrent;
using Advansys.Mdms.Domain.Time;

namespace Advansys.HesSim.Generation;

/// <summary>
/// Deterministic daily consumption of each meter. The register at the end of a day is the register base plus
/// every daily total from the anchor date, so <c>register(D) = register(D-1) + sum of intervals(D)</c>, wrapped
/// at the dial maximum.
/// </summary>
public sealed class ConsumptionModel
{
    private readonly ConcurrentDictionary<int, double> dayHours = new();
    private readonly ConcurrentDictionary<string, (int Day, decimal Cum)> lastCumulative = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="ConsumptionModel"/> class.</summary>
    public ConsumptionModel(int seed, LocalCalendar calendar)
    {
        this.Seed = seed;
        this.Calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
    }

    /// <summary>Gets the seed.</summary>
    public int Seed { get; }

    /// <summary>Gets the local calendar.</summary>
    public LocalCalendar Calendar { get; }

    /// <summary>Wraps a register value into [0, dialMax].</summary>
    public static decimal Wrap(decimal value, decimal dialMax)
    {
        decimal modulus = dialMax + 0.001m;
        decimal r = value % modulus;
        return r < 0 ? r + modulus : r;
    }

    /// <summary>Returns the length of a local day in hours (23, 24 or 25 around daylight saving).</summary>
    public double DayHours(DateOnly date) => this.dayHours.GetOrAdd(date.DayNumber, _ => this.Calendar.DayLength(date).TotalHours);

    /// <summary>Returns the consumption of a meter on a local day, rounded to 4 decimals and positive.</summary>
    public decimal DailyTotal(SimMeter meter, DateOnly date)
    {
        ArgumentNullException.ThrowIfNull(meter);
        var r = new DetRandom(this.Seed, meter.Key, date.DayNumber, DetRandom.Tag("day"));
        double season = 1 + (0.25 * Math.Cos(2 * Math.PI * (date.DayOfYear - 200) / 365.0));
        bool weekend = date.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday;
        double weekday = meter.CustomerClass == 'C' ? (weekend ? 0.6 : 1.1) : (weekend ? 1.1 : 0.97);
        double noise = 0.75 + (0.5 * r.NextDouble());
        double total = (double)meter.DailyMean * season * weekday * noise * this.DayHours(date) / 24.0;
        return Math.Max(0.01m, Math.Round((decimal)total, 4));
    }

    /// <summary>Sum of daily totals from the anchor date to <paramref name="date"/> (negative before the anchor).</summary>
    public decimal Cumulative(SimMeter meter, DateOnly date)
    {
        ArgumentNullException.ThrowIfNull(meter);
        int anchor = meter.AnchorDate.DayNumber;
        int target = date.DayNumber;
        string cacheKey = meter.MeterNo + "|" + meter.RegisterBase.ToString(System.Globalization.CultureInfo.InvariantCulture);
        int fromDay = anchor - 1;
        decimal cum = 0m;
        if (this.lastCumulative.TryGetValue(cacheKey, out var cached) && cached.Day >= anchor - 1 && cached.Day <= target && target >= anchor - 1)
        {
            fromDay = cached.Day;
            cum = cached.Cum;
        }

        if (target >= anchor - 1)
        {
            for (int d = fromDay + 1; d <= target; d++)
            {
                cum += this.DailyTotal(meter, DateOnly.FromDayNumber(d));
            }
        }
        else
        {
            // Before the anchor: register(anchor-1) = base, so register(D) = base - totals of (D, anchor).
            for (int d = target + 1; d <= anchor - 1; d++)
            {
                cum -= this.DailyTotal(meter, DateOnly.FromDayNumber(d));
            }
        }

        this.lastCumulative[cacheKey] = (target, cum);
        return cum;
    }

    /// <summary>Register value at the end of a local day (wrapped at the dial maximum).</summary>
    public decimal RegisterEnd(SimMeter meter, DateOnly date)
    {
        ArgumentNullException.ThrowIfNull(meter);
        return Wrap(meter.RegisterBase + this.Cumulative(meter, date), meter.DialMax);
    }
}

namespace Advansys.Mdms.Domain.Time;

/// <summary>
/// Maps local business dates of the configured time zone (default Africa/Cairo) to UTC instants.
/// Storage is always UTC; a local day may last 23, 24 or 25 hours around daylight-saving changes, so a
/// 15-minute channel has 92, 96 or 100 intervals. Local midnight that does not exist (spring-forward at
/// 00:00, as in Egypt) starts the day at the transition instant; an ambiguous midnight uses its first occurrence.
/// </summary>
public sealed class LocalCalendar
{
    /// <summary>Default business and display time zone (manager decision; see docs/project/requirements-traceability.md).</summary>
    public const string DefaultTimeZoneId = "Africa/Cairo";

    private readonly TimeZoneInfo zone;

    /// <summary>Initializes a new instance of the <see cref="LocalCalendar"/> class.</summary>
    public LocalCalendar(TimeZoneInfo zone) => this.zone = zone ?? throw new ArgumentNullException(nameof(zone));

    /// <summary>Gets the time zone.</summary>
    public TimeZoneInfo Zone => this.zone;

    /// <summary>Creates a calendar for an IANA (or Windows) time-zone id.</summary>
    public static LocalCalendar ForId(string timeZoneId) => new(TimeZoneInfo.FindSystemTimeZoneById(timeZoneId));

    /// <summary>Returns the UTC start of a local date.</summary>
    public DateTime StartUtc(DateOnly localDate)
    {
        var midnight = localDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        TimeSpan offset;
        if (this.zone.IsInvalidTime(midnight))
        {
            // Clocks jumped over midnight: the day starts at the transition, i.e. midnight in the old offset.
            offset = this.zone.GetUtcOffset(midnight.AddHours(-3));
        }
        else if (this.zone.IsAmbiguousTime(midnight))
        {
            offset = this.zone.GetAmbiguousTimeOffsets(midnight).Max();
        }
        else
        {
            offset = this.zone.GetUtcOffset(midnight);
        }

        return DateTime.SpecifyKind(midnight - offset, DateTimeKind.Utc);
    }

    /// <summary>Returns the UTC half-open range [start, end) of a local date.</summary>
    public (DateTime StartUtc, DateTime EndUtc) DayBoundsUtc(DateOnly localDate) => (this.StartUtc(localDate), this.StartUtc(localDate.AddDays(1)));

    /// <summary>Returns the length of a local date.</summary>
    public TimeSpan DayLength(DateOnly localDate)
    {
        var (start, end) = this.DayBoundsUtc(localDate);
        return end - start;
    }

    /// <summary>Returns the number of intervals of the given length in a local date.</summary>
    public int IntervalCount(DateOnly localDate, int intervalMinutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(intervalMinutes);
        return (int)(this.DayLength(localDate).TotalMinutes / intervalMinutes);
    }

    /// <summary>Returns the local business date that contains a UTC instant.</summary>
    public DateOnly LocalDateOf(DateTime utc)
    {
        if (utc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("A UTC DateTime is required.", nameof(utc));
        }

        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, this.zone));
    }

    /// <summary>Lists the dates of a year whose length is not 24 hours.</summary>
    public IReadOnlyList<(DateOnly Date, TimeSpan Length)> NonStandardDays(int year)
    {
        var list = new List<(DateOnly, TimeSpan)>();
        for (var d = new DateOnly(year, 1, 1); d.Year == year; d = d.AddDays(1))
        {
            var len = this.DayLength(d);
            if (len != TimeSpan.FromHours(24))
            {
                list.Add((d, len));
            }
        }

        return list;
    }
}

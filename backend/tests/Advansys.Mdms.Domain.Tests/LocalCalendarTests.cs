using Advansys.Mdms.Domain.Time;

namespace Advansys.Mdms.Domain.Tests;

/// <summary>
/// Local-day boundaries and daylight saving for Africa/Cairo. Expected transitions follow the IANA tz
/// rules for Egypt since 2023: DST starts on the last Friday of April at 00:00 (to 01:00) and ends on the
/// last Thursday of October at 24:00 (back to 23:00). If the host's time-zone data predates 2023 these
/// tests fail, which is itself a deployment finding (see docs/project/open-decisions.md, Q-10).
/// </summary>
public sealed class LocalCalendarTests
{
    private static readonly LocalCalendar Cairo = LocalCalendar.ForId(LocalCalendar.DefaultTimeZoneId);

    [Fact]
    public void Ordinary_winter_day_is_24_hours_starting_at_22_00_utc_previous_day()
    {
        var (start, end) = Cairo.DayBoundsUtc(new DateOnly(2026, 12, 10));
        Assert.Equal(new DateTime(2026, 12, 9, 22, 0, 0, DateTimeKind.Utc), start);
        Assert.Equal(new DateTime(2026, 12, 10, 22, 0, 0, DateTimeKind.Utc), end);
        Assert.Equal(96, Cairo.IntervalCount(new DateOnly(2026, 12, 10), 15));
        Assert.Equal(24, Cairo.IntervalCount(new DateOnly(2026, 12, 10), 60));
    }

    [Fact]
    public void Ordinary_summer_day_starts_at_21_00_utc_previous_day()
    {
        Assert.Equal(new DateTime(2026, 7, 14, 21, 0, 0, DateTimeKind.Utc), Cairo.StartUtc(new DateOnly(2026, 7, 15)));
        Assert.Equal(96, Cairo.IntervalCount(new DateOnly(2026, 7, 15), 15));
    }

    [Fact]
    public void Spring_forward_day_has_23_hours_and_92_quarter_hours()
    {
        var day = new DateOnly(2026, 4, 24); // last Friday of April 2026
        Assert.Equal(TimeSpan.FromHours(23), Cairo.DayLength(day));
        Assert.Equal(92, Cairo.IntervalCount(day, 15));
        Assert.Equal(23, Cairo.IntervalCount(day, 60));

        // Local 00:00 does not exist; the day starts at the transition, 22:00 UTC the evening before.
        Assert.Equal(new DateTime(2026, 4, 23, 22, 0, 0, DateTimeKind.Utc), Cairo.StartUtc(day));
    }

    [Fact]
    public void Fall_back_day_has_25_hours_and_100_quarter_hours()
    {
        var day = new DateOnly(2026, 10, 29); // last Thursday of October 2026
        Assert.Equal(TimeSpan.FromHours(25), Cairo.DayLength(day));
        Assert.Equal(100, Cairo.IntervalCount(day, 15));
    }

    [Fact]
    public void Year_2026_has_exactly_two_non_standard_days()
    {
        var days = Cairo.NonStandardDays(2026);
        Assert.Equal(
            [(new DateOnly(2026, 4, 24), TimeSpan.FromHours(23)), (new DateOnly(2026, 10, 29), TimeSpan.FromHours(25))],
            days);
    }

    [Theory]
    [InlineData("2026-12-09T21:59:59Z", "2026-12-09")]
    [InlineData("2026-12-09T22:00:00Z", "2026-12-10")]
    [InlineData("2026-12-10T21:59:59Z", "2026-12-10")]
    [InlineData("2026-10-29T21:30:00Z", "2026-10-29")] // repeated local hour 23:xx, still Thursday
    [InlineData("2026-10-29T22:00:00Z", "2026-10-30")]
    public void Local_date_of_utc_instant_respects_boundaries(string utc, string expected)
    {
        var instant = DateTime.Parse(utc, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal);
        Assert.Equal(DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), Cairo.LocalDateOf(instant));
    }

    [Fact]
    public void Utc_zone_days_are_always_24_hours()
    {
        var utc = new LocalCalendar(TimeZoneInfo.Utc);
        Assert.Empty(utc.NonStandardDays(2026));
    }

    [Fact]
    public void Local_date_of_rejects_non_utc_input()
    {
        Assert.Throws<ArgumentException>(() => Cairo.LocalDateOf(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Local)));
    }
}

using FleetManagement.Common;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Api.Tests.Common;

/// <summary>
/// The clock. Time is read from one place, and Dhaka time is UTC+6 with no daylight saving.
/// </summary>
public class ClockTests
{
    [Fact]
    public void dhaka_time_is_six_hours_ahead_of_utc()
    {
        var utc = new DateTime(2026, 12, 12, 18, 30, 0, DateTimeKind.Utc);

        SystemClock.ToDhakaTime(utc).Should().Be(new DateTime(2026, 12, 13, 0, 30, 0, DateTimeKind.Unspecified));
    }

    [Fact]
    public void the_dhaka_date_is_the_next_day_when_utc_is_still_the_previous_evening()
    {
        var utc = new DateTime(2026, 12, 12, 18, 30, 0, DateTimeKind.Utc);

        DateOnly.FromDateTime(SystemClock.ToDhakaTime(utc)).Should().Be(new DateOnly(2026, 12, 13));
    }

    [Fact]
    public void the_start_of_a_dhaka_day_is_the_previous_evening_in_utc()
    {
        var utc = SystemClock.DhakaDateToUtcStartOfDay(new DateOnly(2026, 12, 13));

        utc.Should().Be(new DateTime(2026, 12, 12, 18, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void the_clock_reports_the_current_dhaka_date()
    {
        var clock = new SystemClock();

        var expected = DateOnly.FromDateTime(SystemClock.ToDhakaTime(clock.UtcNow));

        clock.DhakaToday.Should().Be(expected);
    }
}

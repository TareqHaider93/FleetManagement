using Xunit;
using FleetManagement.Common;

namespace FleetManagement.Api.Tests;

/// <summary>
/// A clock fixed at an instant, so a boundary case is tested at a known moment rather than
/// by mocking the system time.
/// </summary>
public sealed class TestClock(DateTime utcNow) : IClock
{
    public TestClock()
        : this(new DateTime(2026, 12, 12, 6, 0, 0, DateTimeKind.Utc))
    {
    }

    public DateTime UtcNow { get; } = utcNow;

    public DateOnly DhakaToday => DateOnly.FromDateTime(SystemClock.ToDhakaTime(UtcNow));
}

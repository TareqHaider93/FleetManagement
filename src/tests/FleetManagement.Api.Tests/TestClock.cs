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

/// <summary>
/// A clock a test can move.
/// </summary>
/// <remarks>
/// Until a test pins a moment, the clock reads the real system time. That matters for the
/// tokens the API issues: a token stamped in the past is already expired by the time the
/// request carrying it arrives, and the request is answered 401 for a reason that has
/// nothing to do with the test.
/// </remarks>
public sealed class SettableClock : IClock
{
    private DateTime? _pinnedUtcNow;

    public DateTime UtcNow => _pinnedUtcNow ?? DateTime.UtcNow;

    public DateOnly DhakaToday => DateOnly.FromDateTime(SystemClock.ToDhakaTime(UtcNow));

    /// <summary>Moves the clock to a UTC instant.</summary>
    public void SetUtcNow(DateTime utcNow) => _pinnedUtcNow = utcNow;

    /// <summary>
    /// Returns the clock to the real system time. The fixture is shared by every test in a
    /// class, so a test that pins the clock must put it back — otherwise the next test
    /// signs in against a token stamped in a moment that has already passed.
    /// </summary>
    public void Reset() => _pinnedUtcNow = null;
}

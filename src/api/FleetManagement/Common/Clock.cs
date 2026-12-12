namespace FleetManagement.Common;

/// <summary>
/// The clock the whole application reads time from. Nothing calls <see cref="DateTime.UtcNow"/>
/// directly, so a Dhaka-time boundary case is tested at a fixed instant rather than by
/// mocking the system time.
/// </summary>
public interface IClock
{
    /// <summary>The current instant, in UTC.</summary>
    DateTime UtcNow { get; }

    /// <summary>The current date in Dhaka time, which is UTC+6 with no daylight saving.</summary>
    DateOnly DhakaToday { get; }
}

/// <inheritdoc />
public sealed class SystemClock : IClock
{
    private static readonly TimeZoneInfo DhakaTimeZone = ResolveDhakaTimeZone();

    /// <inheritdoc />
    public DateTime UtcNow => DateTime.UtcNow;

    /// <inheritdoc />
    public DateOnly DhakaToday => DateOnly.FromDateTime(ToDhakaTime(UtcNow));

    /// <summary>Converts a UTC instant to Dhaka local time.</summary>
    public static DateTime ToDhakaTime(DateTime utc)
    {
        var unspecified = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(unspecified, DhakaTimeZone);
    }

    /// <summary>Converts a Dhaka local date to the UTC instant at the start of that day.</summary>
    public static DateTime DhakaDateToUtcStartOfDay(DateOnly dhakaDate)
    {
        var unspecified = DateTime.SpecifyKind(dhakaDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(unspecified, DhakaTimeZone);
    }

    private static TimeZoneInfo ResolveDhakaTimeZone()
    {
        // Windows ships the zone under its IANA-compatible id only on recent builds, so the
        // invariant "+06:00" fallback keeps the API runnable everywhere.
        foreach (var id in new[] { "Asia/Dhaka", "Bangladesh Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
                // Try the next id.
            }
            catch (InvalidTimeZoneException)
            {
                // Try the next id.
            }
        }

        return TimeZoneInfo.CreateCustomTimeZone("Asia/Dhaka", TimeSpan.FromHours(6), "Dhaka", "Dhaka");
    }
}

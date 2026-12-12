using FleetManagement.Common;
using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Trips;

namespace FleetManagement.Contracts;

/// <summary>Assign a truck and a driver to a trip.</summary>
public sealed class CreateTripRequest
{
    /// <summary>The truck making the movement.</summary>
    public required int TruckId { get; init; }

    /// <summary>The driver making it.</summary>
    public required int DriverId { get; init; }

    /// <summary>Where the trip starts.</summary>
    public required string Origin { get; init; }

    /// <summary>Where the trip ends.</summary>
    public required string Destination { get; init; }
}

/// <summary>A trip, as the caller sees it.</summary>
public sealed class TripResponse
{
    public required int Id { get; init; }

    public required int TruckId { get; init; }

    public required int DriverId { get; init; }

    public required string Origin { get; init; }

    public required string Destination { get; init; }

    public required TripStatus Status { get; init; }

    /// <summary>The key the phone sent, echoed so the app can match its own request.</summary>
    public required string IdempotencyKey { get; init; }

    /// <summary>When the trip was assigned, in UTC.</summary>
    public required DateTime CreatedAtUtc { get; init; }

    /// <summary>When the trip started, in UTC. Null until it does.</summary>
    public DateTime? StartedAtUtc { get; init; }
}

/// <summary>A driver, as the caller sees it.</summary>
public sealed class DriverResponse
{
    public required int Id { get; init; }

    public required string Name { get; init; }

    public required string NameBn { get; init; }

    /// <summary>The driver's contact number.</summary>
    public required string Phone { get; init; }

    public required PreferredLanguage PreferredLanguage { get; init; }

    /// <summary>The truck the driver is normally assigned to, when there is one.</summary>
    public int? TruckId { get; init; }

    public required bool IsActive { get; init; }
}

/// <summary>The drivers of the caller's own company.</summary>
/// <remarks>
/// The list shape is <see cref="PageResult{T}"/>, which every list in the API uses.
/// </remarks>
public sealed class DriverListResponse : PageResult<DriverResponse>
{
    /// <summary>Builds a page of drivers.</summary>
    public static DriverListResponse From(
        IReadOnlyList<DriverResponse> items,
        int page,
        int pageSize,
        int totalCount) => new()
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = pageSize <= 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
}

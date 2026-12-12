using FleetManagement.Common;

namespace FleetManagement.Domain.Trips;

/// <summary>
/// A movement of a truck with a driver.
/// </summary>
/// <remarks>
/// The company comes from the token, never from the request body. A caller that could name its
/// own company would own the whole system, and a trip filed under another company would make
/// the letter log lie about who owns what.
/// </remarks>
public class Trip : ITenantOwned, IDriverOwned
{
    public int Id { get; set; }

    public int ClientCompanyId { get; set; }

    /// <summary>The truck making the movement.</summary>
    public int TruckId { get; set; }

    /// <summary>The driver making it.</summary>
    public int DriverId { get; set; }

    /// <summary>
    /// The key the phone sent, so a retry is harmless. Unique per company, enforced by the
    /// database.
    /// </summary>
    public required string IdempotencyKey { get; set; }

    /// <summary>Where the trip starts.</summary>
    public required string Origin { get; set; }

    /// <summary>Where the trip ends.</summary>
    public required string Destination { get; set; }

    public TripStatus Status { get; set; } = TripStatus.Assigned;

    /// <summary>When the trip was assigned. Stored in UTC.</summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>When the trip started. Null until it does.</summary>
    public DateTime? StartedAtUtc { get; set; }
}

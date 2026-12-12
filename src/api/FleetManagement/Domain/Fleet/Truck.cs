using FleetManagement.Common;

namespace FleetManagement.Domain.Fleet;

/// <summary>
/// A vehicle in a client company's fleet.
/// </summary>
public class Truck : ITenantOwned
{
    public int Id { get; set; }

    public int ClientCompanyId { get; set; }

    /// <summary>The registration plate. Unique across the system.</summary>
    public required string PlateNumber { get; set; }

    /// <summary>The plate in Bangla — the module rule that names work in Bangla.</summary>
    public required string PlateNumberBn { get; set; }

    /// <summary>The vehicle model. Free text.</summary>
    public required string Model { get; set; }

    /// <summary>
    /// An inactive truck is not assignable, but its documents stay, because the letter history
    /// needs to know what the truck held.
    /// </summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }
}

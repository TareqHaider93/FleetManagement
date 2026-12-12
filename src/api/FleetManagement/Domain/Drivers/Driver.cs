using FleetManagement.Common;

namespace FleetManagement.Domain.Drivers;

/// <summary>
/// A person who drives. Exists in the fleet records whether or not they have a login.
/// </summary>
/// <remarks>
/// The brief has 110 drivers and a handful of logins, so the login is optional. Making it
/// required would mean inventing 107 accounts, and the letter unit needs the driver record
/// either way — the language and the name live here, not on the login.
/// </remarks>
public class Driver : ITenantOwned
{
    public int Id { get; set; }

    public int ClientCompanyId { get; set; }

    /// <summary>
    /// The login, when the driver has one. Optional: a driver exists in the fleet records
    /// whether or not they have an account.
    /// </summary>
    public string? UserId { get; set; }

    /// <summary>The driver's name.</summary>
    public required string Name { get; set; }

    /// <summary>The name in Bangla — the module rule that names work in Bangla.</summary>
    public required string NameBn { get; set; }

    /// <summary>The driver's contact number. Personal data: it never reaches a log.</summary>
    public required string Phone { get; set; }

    /// <summary>The language this driver's letters are written in.</summary>
    public PreferredLanguage PreferredLanguage { get; set; } = PreferredLanguage.En;

    /// <summary>The truck the driver is normally assigned to. Optional.</summary>
    public int? TruckId { get; set; }

    /// <summary>An inactive driver cannot be assigned to a trip.</summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }
}

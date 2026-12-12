using FleetManagement.Common;
using Microsoft.AspNetCore.Identity;

namespace FleetManagement.Domain.Tenancy;

/// <summary>
/// A person who signs in — a driver, a fleet manager, an HR officer or an operations director.
/// Extends ASP.NET Core Identity, so the password hash, the security stamp and the role links
/// live on the Identity tables in the same context as the fleet data.
/// </summary>
public class ApplicationUser : IdentityUser, ITenantOwned
{
    public int ClientCompanyId { get; set; }

    public ClientCompany? ClientCompany { get; set; }

    /// <summary>Set only for a driver. The <c>Drivers</c> table arrives in unit 003.</summary>
    public int? DriverId { get; set; }

    /// <summary>An inactive user is refused at sign-in, even with the right password.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>The language the driver's letters are written in — <c>en</c> or <c>bn</c>.</summary>
    public string Language { get; set; } = "en";

    public DateTime CreatedAtUtc { get; set; }
}

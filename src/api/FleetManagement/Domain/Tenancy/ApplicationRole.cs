using Microsoft.AspNetCore.Identity;

namespace FleetManagement.Domain.Tenancy;

/// <summary>
/// A role. Identity's role store, on the same EF Core model as the users.
/// </summary>
public class ApplicationRole : IdentityRole
{
}

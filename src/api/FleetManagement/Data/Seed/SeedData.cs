namespace FleetManagement.Data.Seed;

/// <summary>
/// The development seed: three client companies, four roles, and the users in them.
/// </summary>
/// <remarks>
/// The seed is idempotent — a row is inserted only when it is not already there, so a restart
/// does not duplicate it. The password is dev-only, documented in the README, and never
/// written to a log.
/// </remarks>
public static class SeedData
{
    /// <summary>The development-only password every seeded user shares.</summary>
    public const string DevelopmentPassword = "Fleet@2026";

    public static readonly ClientCompanySeed[] Companies =
    [
        new(1, "Acme Logistics Ltd", "অ্যাকমি লজিস্টিকস লিঃ"),
        new(2, "Blue Ocean Transport", "ব্লু ওশান ট্রান্সপোর্ট"),
        new(3, "Green Valley Cargo", "গ্রিন ভ্যালি কার্গো")
    ];

    public static readonly UserSeed[] Users =
    [
        new("acme.admin", 1, Auth.Roles.OperationsDirector, "en"),
        new("acme.manager", 1, Auth.Roles.FleetManager, "en"),
        new("acme.hr", 1, Auth.Roles.HrOfficer, "en"),
        new("acme.driver1", 1, Auth.Roles.Driver, "en"),
        new("acme.driver2", 1, Auth.Roles.Driver, "bn"),
        new("blue.admin", 2, Auth.Roles.OperationsDirector, "en"),
        new("blue.driver1", 2, Auth.Roles.Driver, "en"),
        new("green.manager", 3, Auth.Roles.FleetManager, "en"),
        new("green.driver1", 3, Auth.Roles.Driver, "bn")
    ];
}

public sealed record ClientCompanySeed(int Id, string Name, string NameBn);

public sealed record UserSeed(string UserName, int ClientCompanyId, string Role, string Language);

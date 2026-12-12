namespace FleetManagement.Auth;

/// <summary>
/// The four roles the brief asks for. The names live in one place so a policy and a seed
/// cannot drift apart.
/// </summary>
public static class Roles
{
    public const string FleetManager = "FleetManager";
    public const string HrOfficer = "HrOfficer";
    public const string OperationsDirector = "OperationsDirector";
    public const string Driver = "Driver";

    /// <summary>Every role that may see the whole company rather than only their own rows.</summary>
    public static readonly string[] CompanyWide =
    [
        FleetManager,
        HrOfficer,
        OperationsDirector
    ];

    public static readonly string[] All =
    [
        FleetManager,
        HrOfficer,
        OperationsDirector,
        Driver
    ];
}

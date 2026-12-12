namespace FleetManagement.Auth;

/// <summary>
/// The claim names, in one place, so a typo cannot silently change the scope a token carries.
/// </summary>
public static class TokenClaims
{
    public const string ClientCompanyId = "client_company_id";
    public const string Role = "role";
    public const string DriverId = "driver_id";
    public const string TokenId = "jti";
}

using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FleetManagement.Auth;
using FleetManagement.Common;

namespace FleetManagement.Tenancy;

/// <summary>
/// Raised when a validated token carries no client company. The request is answered 401
/// rather than being served unscoped.
/// </summary>
public sealed class ScopeNotFoundException : Exception
{
    public ScopeNotFoundException(string message)
        : base(message)
    {
    }
}

/// <summary>
/// Turns an authenticated principal into a <see cref="TenantScope"/>.
/// </summary>
public static class ScopeResolver
{
    /// <summary>
    /// Reads the scope from the token's claims. The scope is never built from a request body,
    /// a query string or a caller-controlled header — a caller that could name its own company
    /// would own the whole system.
    /// </summary>
    public static TenantScope Resolve(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ScopeNotFoundException("The token carries no user id.");
        }

        var companyClaim = principal.FindFirstValue(TokenClaims.ClientCompanyId);
        if (!int.TryParse(companyClaim, NumberStyles.Integer, CultureInfo.InvariantCulture, out var clientCompanyId))
        {
            throw new ScopeNotFoundException("The token carries no client company.");
        }

        var role = principal.FindFirstValue(TokenClaims.Role)
            ?? principal.FindFirst(ClaimTypes.Role)?.Value;

        if (string.IsNullOrWhiteSpace(role))
        {
            throw new ScopeNotFoundException("The token carries no role.");
        }

        var driverIdClaim = principal.FindFirstValue(TokenClaims.DriverId);
        int? driverId = int.TryParse(driverIdClaim, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedDriverId)
            ? parsedDriverId
            : null;

        return new TenantScope
        {
            ClientCompanyId = clientCompanyId,
            UserId = userId,
            Role = role,
            DriverId = driverId
        };
    }
}

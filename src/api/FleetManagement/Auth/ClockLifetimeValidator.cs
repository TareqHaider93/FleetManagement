using FleetManagement.Common;
using Microsoft.IdentityModel.Tokens;

namespace FleetManagement.Auth;

/// <summary>
/// Judges a bearer token's lifetime against the injected clock.
/// </summary>
/// <remarks>
/// The framework's own lifetime check reads the system clock, while the token was issued
/// against the injected one. Left alone the two disagree, and a token issued against a
/// pinned clock is refused for a lifetime that was never real. This validator reads the same
/// clock the application reads, so a token is valid for exactly as long as the application
/// says it is.
/// </remarks>
public static class ClockLifetimeValidator
{
    /// <summary>
    /// The same tolerance the framework allows: a token that has just expired is accepted
    /// for a few more seconds, so a request that arrives on the boundary is not refused for
    /// a clock tick.
    /// </summary>
    private static readonly TimeSpan Tolerance = TimeSpan.FromSeconds(30);

    /// <summary>The lifetime check, bound to the given clock.</summary>
    public static LifetimeValidator For(IClock clock) =>
        (notBefore, expires, token, parameters) => IsValid(clock, notBefore, expires);

    private static bool IsValid(IClock clock, DateTime? notBefore, DateTime? expires)
    {
        var now = clock.UtcNow;

        if (notBefore.HasValue && now + Tolerance < notBefore.Value)
        {
            return false;
        }

        if (expires.HasValue && now - Tolerance >= expires.Value)
        {
            return false;
        }

        return true;
    }
}

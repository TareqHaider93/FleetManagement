using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using FleetManagement.Common;
using FleetManagement.Domain.Tenancy;
using Microsoft.IdentityModel.Tokens;

namespace FleetManagement.Auth;

/// <summary>
/// Issues and validates the bearer token. The scope travels in the token, so a request reads
/// its company from the claims rather than looking it up per request.
/// </summary>
public sealed class JwtTokenService
{
    private readonly IClock _clock;
    private readonly JwtOptions _options;

    public JwtTokenService(IClock clock, JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(options);
        _clock = clock;
        _options = options;
    }

    /// <summary>
    /// Turns a verified user into a token. The expiry comes from the injected clock, so a test
    /// can issue a token that has already expired.
    /// </summary>
    public IssuedToken Issue(ApplicationUser user, string role)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(role);

        var issuedAt = _clock.UtcNow;
        var expiresAt = issuedAt.AddMinutes(_options.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(TokenClaims.ClientCompanyId, user.ClientCompanyId.ToString()),
            new(TokenClaims.Role, role),
            new(TokenClaims.TokenId, Guid.NewGuid().ToString("N"))
        };

        if (user.DriverId.HasValue)
        {
            claims.Add(new Claim(TokenClaims.DriverId, user.DriverId.Value.ToString()));
        }

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: issuedAt,
            expires: expiresAt,
            signingCredentials: credentials);

        return new IssuedToken(
            new JwtSecurityTokenHandler().WriteToken(token),
            expiresAt,
            SystemClock.ToDhakaTime(expiresAt));
    }
}

/// <summary>The token and the moment it stops being valid.</summary>
public sealed record IssuedToken(string Token, DateTime ExpiresAtUtc, DateTime ExpiresAt)
{
    public string TokenType => "Bearer";
}

/// <summary>The JWT settings, read from configuration at startup.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>The smallest key HMAC-SHA256 will accept. Anything shorter is refused at startup.</summary>
    public const int MinimumKeyLengthBytes = 32;

    public string Key { get; set; } = string.Empty;

    public string Issuer { get; set; } = "FleetManagement";

    public string Audience { get; set; } = "FleetManagement";

    public int AccessTokenMinutes { get; set; } = 60;

    /// <summary>
    /// Refuses a key that is too short to be safe. Called once at startup, so a misconfigured
    /// deployment fails immediately rather than issuing weak tokens.
    /// </summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Key))
        {
            throw new InvalidOperationException("Jwt:Key is required.");
        }

        if (Encoding.UTF8.GetByteCount(Key) < MinimumKeyLengthBytes)
        {
            throw new InvalidOperationException(
                $"Jwt:Key must be at least {MinimumKeyLengthBytes} bytes; it is {Encoding.UTF8.GetByteCount(Key)}.");
        }

        if (AccessTokenMinutes <= 0)
        {
            throw new InvalidOperationException("Jwt:AccessTokenMinutes must be greater than zero.");
        }
    }
}

/// <summary>
/// A cryptographically random key, for a development default that is not committed.
/// </summary>
public static class DevelopmentKey
{
    public static string Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(JwtOptions.MinimumKeyLengthBytes);
        return Convert.ToBase64String(bytes);
    }
}

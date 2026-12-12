using Xunit;
using System.IdentityModel.Tokens.Jwt;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Domain.Tenancy;
using FluentAssertions;

namespace FleetManagement.Api.Tests.Auth;

public class JwtTokenServiceTests
{
    private const string Key = "a-development-signing-key-of-at-least-32-bytes";

    private static JwtTokenService Service(IClock? clock = null) =>
        new(clock ?? new TestClock(), new JwtOptions { Key = Key, AccessTokenMinutes = 60 });

    private static ApplicationUser Driver(string id = "user-1", int companyId = 1, int? driverId = null) => new()
    {
        Id = id,
        UserName = "acme.driver1",
        ClientCompanyId = companyId,
        DriverId = driverId,
        IsActive = true
    };

    // AC1.1 — the token carries the user id, the client-company scope and the role.
    [Fact]
    public void issued_token_carries_the_user_id_the_company_and_the_role()
    {
        var token = Service().Issue(Driver(), Roles.Driver);

        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token.Token);

        parsed.Subject.Should().Be("user-1");
        parsed.Claims.Should().Contain(claim => claim.Type == TokenClaims.ClientCompanyId && claim.Value == "1");
        parsed.Claims.Should().Contain(claim => claim.Type == TokenClaims.Role && claim.Value == Roles.Driver);
    }

    // AC1.1 — the driver id travels with the token, so a driver is scoped to themselves.
    [Fact]
    public void issued_token_carries_the_driver_id_when_there_is_one()
    {
        var token = Service().Issue(Driver(driverId: 42), Roles.Driver);

        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token.Token);

        parsed.Claims.Should().Contain(claim => claim.Type == TokenClaims.DriverId && claim.Value == "42");
    }

    [Fact]
    public void issued_token_carries_no_driver_id_for_a_user_who_is_not_a_driver()
    {
        var token = Service().Issue(Driver(), Roles.FleetManager);

        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token.Token);

        parsed.Claims.Should().NotContain(claim => claim.Type == TokenClaims.DriverId);
    }

    // The expiry comes from the injected clock, so an expired token is testable.
    [Fact]
    public void issued_token_expires_at_the_configured_lifetime_from_the_injected_clock()
    {
        var clock = new TestClock(new DateTime(2026, 12, 12, 6, 0, 0, DateTimeKind.Utc));

        var token = Service(clock).Issue(Driver(), Roles.Driver);

        token.ExpiresAtUtc.Should().Be(new DateTime(2026, 12, 12, 7, 0, 0, DateTimeKind.Utc));
        token.TokenType.Should().Be("Bearer");
    }

    [Fact]
    public void issued_token_expiry_is_also_reported_in_dhaka_time()
    {
        var clock = new TestClock(new DateTime(2026, 12, 12, 6, 0, 0, DateTimeKind.Utc));

        var token = Service(clock).Issue(Driver(), Roles.Driver);

        token.ExpiresAt.Should().Be(new DateTime(2026, 12, 12, 13, 0, 0, DateTimeKind.Unspecified));
    }

    // A key that is too short must be refused at startup, not at signing time.
    [Fact]
    public void jwt_options_refuse_a_key_shorter_than_thirty_two_bytes()
    {
        var options = new JwtOptions { Key = "too-short" };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*32 bytes*");
    }

    [Fact]
    public void jwt_options_refuse_an_empty_key()
    {
        var options = new JwtOptions { Key = string.Empty };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*Jwt:Key is required*");
    }

    [Fact]
    public void jwt_options_refuse_a_zero_lifetime()
    {
        var options = new JwtOptions { Key = Key, AccessTokenMinutes = 0 };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*AccessTokenMinutes*");
    }

    [Fact]
    public void development_key_is_long_enough_to_be_accepted()
    {
        var key = DevelopmentKey.Generate();

        var options = new JwtOptions { Key = key };
        var act = () => options.Validate();

        act.Should().NotThrow();
    }
}

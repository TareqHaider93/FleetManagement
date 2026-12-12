using Xunit;
using System.Security.Claims;
using FleetManagement.Auth;
using FleetManagement.Tenancy;
using FluentAssertions;

namespace FleetManagement.Api.Tests.Auth;

public class ScopeResolverTests
{
    private static ClaimsPrincipal Principal(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, "Bearer"));

    // AC1.1 — the token carries the user id, the client-company scope and the role.
    [Fact]
    public void scope_resolver_reads_the_user_company_and_role_from_the_token()
    {
        var principal = Principal(
            new Claim(ClaimTypes.NameIdentifier, "user-1"),
            new Claim(TokenClaims.ClientCompanyId, "3"),
            new Claim(TokenClaims.Role, Roles.FleetManager));

        var scope = ScopeResolver.Resolve(principal);

        scope.UserId.Should().Be("user-1");
        scope.ClientCompanyId.Should().Be(3);
        scope.Role.Should().Be(Roles.FleetManager);
        scope.IsDriver.Should().BeFalse();
        scope.DriverId.Should().BeNull();
    }

    [Fact]
    public void scope_resolver_reads_the_driver_id_when_the_caller_is_a_driver()
    {
        var principal = Principal(
            new Claim(ClaimTypes.NameIdentifier, "user-2"),
            new Claim(TokenClaims.ClientCompanyId, "1"),
            new Claim(TokenClaims.Role, Roles.Driver),
            new Claim(TokenClaims.DriverId, "17"));

        var scope = ScopeResolver.Resolve(principal);

        scope.DriverId.Should().Be(17);
        scope.IsDriver.Should().BeTrue();
    }

    // A token with no company claim must never serve an unscoped request.
    [Fact]
    public void scope_resolver_refuses_a_token_with_no_client_company()
    {
        var principal = Principal(
            new Claim(ClaimTypes.NameIdentifier, "user-3"),
            new Claim(TokenClaims.Role, Roles.Driver));

        var act = () => ScopeResolver.Resolve(principal);

        act.Should().Throw<ScopeNotFoundException>();
    }

    [Fact]
    public void scope_resolver_refuses_a_token_with_no_role()
    {
        var principal = Principal(
            new Claim(ClaimTypes.NameIdentifier, "user-4"),
            new Claim(TokenClaims.ClientCompanyId, "1"));

        var act = () => ScopeResolver.Resolve(principal);

        act.Should().Throw<ScopeNotFoundException>();
    }

    [Fact]
    public void scope_resolver_refuses_a_token_with_no_user_id()
    {
        var principal = Principal(
            new Claim(TokenClaims.ClientCompanyId, "1"),
            new Claim(TokenClaims.Role, Roles.Driver));

        var act = () => ScopeResolver.Resolve(principal);

        act.Should().Throw<ScopeNotFoundException>();
    }
}

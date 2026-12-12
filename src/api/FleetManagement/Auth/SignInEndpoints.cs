using System.Security.Claims;
using FleetManagement.Common;
using FleetManagement.Data;
using FleetManagement.Domain.Tenancy;
using FleetManagement.Tenancy;
using Microsoft.AspNetCore.Identity;

namespace FleetManagement.Auth;

/// <summary>
/// The sign-in endpoint. A wrong password, an unknown user and an inactive user give the
/// same answer, so the endpoint does not reveal which user names exist.
/// </summary>
public static class SignInEndpoints
{
    public static IEndpointRouteBuilder MapSignInEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Auth");

        group.MapPost("/login", SignInAsync)
            .AllowAnonymous()
            .WithName("SignIn")
            .WithSummary("Sign in with a user name and a password, and receive a token.")
            .Produces<SignInResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status422UnprocessableEntity);

        return app;
    }

    private static async Task<IResult> SignInAsync(
        SignInRequest request,
        UserManager<ApplicationUser> userManager,
        JwtTokenService tokenService,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.UserName) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Results.UnprocessableEntity(ApiErrors.Required(
                string.IsNullOrWhiteSpace(request.UserName) ? "userName" : "password",
                string.IsNullOrWhiteSpace(request.UserName)
                    ? "The user name is required."
                    : "The password is required."));
        }

        var user = await userManager.FindByNameAsync(request.UserName);

        // The password is never logged, and neither is the reason the attempt failed beyond
        // the fact that it failed.
        if (user is null || !user.IsActive || !await userManager.CheckPasswordAsync(user, request.Password))
        {
            loggerFactory.CreateLogger("FleetManagement.Auth")
                .LogWarning("Sign-in refused for {UserName}", request.UserName);
            return Results.Json(ApiErrors.Unauthorized(), statusCode: StatusCodes.Status401Unauthorized);
        }

        var roles = await userManager.GetRolesAsync(user);
        var role = roles.FirstOrDefault() ?? Roles.Driver;

        var token = tokenService.Issue(user, role);

        loggerFactory.CreateLogger("FleetManagement.Auth")
            .LogInformation(
                "Sign-in succeeded for {UserName} in company {ClientCompanyId} as {Role}",
                user.UserName,
                user.ClientCompanyId,
                role);

        return Results.Ok(new SignInResponse
        {
            Token = token.Token,
            TokenType = token.TokenType,
            ExpiresAtUtc = SystemClock.AsUtc(token.ExpiresAtUtc),
            ExpiresAt = SystemClock.AsUtc(token.ExpiresAt),
            UserId = user.Id,
            ClientCompanyId = user.ClientCompanyId,
            Role = role
        });
    }
}

/// <summary>
/// Reads the caller's scope from the authenticated principal. Available to endpoints as a
/// scoped service, so a scope is never built from the request.
/// </summary>
public interface IScopeAccessor
{
    TenantScope Scope { get; }
}

/// <inheritdoc />
public sealed class ScopeAccessor : IScopeAccessor
{
    private readonly Lazy<TenantScope> _scope;

    public ScopeAccessor(IHttpContextAccessor httpContextAccessor)
    {
        _scope = new Lazy<TenantScope>(() =>
            ScopeResolver.Resolve(httpContextAccessor.HttpContext?.User ?? new ClaimsPrincipal()));
    }

    public TenantScope Scope => _scope.Value;
}

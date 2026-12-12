using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Endpoints;

/// <summary>
/// The users of the caller's own company. A user of another company is invisible here, and
/// reading one by id answers 404 — not 403, because 403 would confirm it exists.
/// </summary>
public static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/users")
            .WithTags("Users")
            .RequireAuthorization();

        group.MapGet("/", ListAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.FleetManager, Roles.HrOfficer, Roles.OperationsDirector))
            .WithName("ListUsers")
            .WithSummary("The users of the caller's own company.")
            .Produces<UserListResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden);

        group.MapGet("/{id}", GetByIdAsync)
            .RequireAuthorization()
            .WithName("GetUserById")
            .WithSummary("One user of the caller's own company. A driver may read only their own record.")
            .Produces<UserResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> ListAsync(
        IScopeAccessor scopeAccessor,
        FleetDbContext db,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var users = await db.Users
            .InScope(scope)
            .OrderBy(user => user.UserName)
            .ToListAsync(cancellationToken);

        var roles = await db.UserRoles
            .Where(userRole => users.Select(user => user.Id).Contains(userRole.UserId))
            .ToDictionaryAsync(userRole => userRole.UserId, userRole => userRole.RoleId, cancellationToken);

        var roleNames = await db.Roles
            .Where(role => roles.Values.Contains(role.Id))
            .ToDictionaryAsync(role => role.Id, role => role.Name!, cancellationToken);

        var items = users
            .Select(user => new UserResponse
            {
                Id = user.Id,
                UserName = user.UserName ?? string.Empty,
                Role = roles.TryGetValue(user.Id, out var roleId) && roleNames.TryGetValue(roleId, out var name)
                    ? name
                    : Roles.Driver,
                ClientCompanyId = user.ClientCompanyId,
                Language = user.Language,
                IsActive = user.IsActive
            })
            .ToList();

        return Results.Ok(new UserListResponse { Items = items });
    }

    private static async Task<IResult> GetByIdAsync(
        string id,
        IScopeAccessor scopeAccessor,
        FleetDbContext db,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        // A driver may read their own record and no other. The rule is checked here because it
        // is about the caller's role, not about the tenant; the tenant filter below is what
        // turns another company's record into a 404.
        if (scope.IsDriver && !string.Equals(scope.UserId, id, StringComparison.Ordinal))
        {
            return Results.NotFound(ApiErrors.NotFound("id"));
        }

        // The scope is applied in the data-access layer, so a user of another company is
        // simply not found. The endpoint never sees it to reject it specially, which is why
        // the 404 body cannot distinguish "not there" from "not yours".
        var user = await db.Users
            .InScope(scope)
            .FirstOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);

        if (user is null)
        {
            return Results.NotFound(ApiErrors.NotFound("id"));
        }

        var role = await ResolveRoleAsync(db, user.Id, cancellationToken);

        return Results.Ok(new UserResponse
        {
            Id = user.Id,
            UserName = user.UserName ?? string.Empty,
            Role = role,
            ClientCompanyId = user.ClientCompanyId,
            Language = user.Language,
            IsActive = user.IsActive
        });
    }

    private static async Task<string> ResolveRoleAsync(FleetDbContext db, string userId, CancellationToken cancellationToken)
    {
        var roleName = await db.UserRoles
            .Where(userRole => userRole.UserId == userId)
            .Join(db.Roles, userRole => userRole.RoleId, role => role.Id, (_, role) => role.Name)
            .FirstOrDefaultAsync(cancellationToken);

        return roleName ?? Roles.Driver;
    }
}

/// <summary>
/// The Identity context, exposed for the endpoints that read the role links.
/// </summary>
public static class IdentityContextExtensions
{
    public static IQueryable<Microsoft.AspNetCore.Identity.IdentityUserRole<string>> UserRoles(this FleetDbContext db)
        => db.Set<Microsoft.AspNetCore.Identity.IdentityUserRole<string>>();

    public static IQueryable<Microsoft.AspNetCore.Identity.IdentityRole> Roles(this FleetDbContext db)
        => db.Set<Microsoft.AspNetCore.Identity.IdentityRole>();
}

using System.Linq.Expressions;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Data;
using FleetManagement.Domain.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Endpoints;

/// <summary>
/// The users of the caller's own company. A user of another company is invisible here, and
/// reading one by id answers 404 — not 403, because 403 would confirm it exists.
/// </summary>
public static class UserEndpoints
{
    /// <summary>The columns the user list may be sorted on.</summary>
    private static readonly SortMap<ApplicationUser> UserSorts = new(
        new Dictionary<string, Expression<Func<ApplicationUser, object?>>>
        {
            ["userName"] = user => user.UserName,
            ["createdAt"] = user => user.CreatedAtUtc,
            ["id"] = user => user.Id
        });

    /// <summary>The filters the user list accepts.</summary>
    private static readonly FilterMap<ApplicationUser> UserFilters = new(
        new Dictionary<string, FilterSpec<ApplicationUser>>
        {
            ["isActive"] = FilterSpec<ApplicationUser>.Of(
                "isActive",
                value => bool.TryParse(value, out var parsed)
                    ? (Parsed: true, Value: parsed)
                    : (Parsed: false, Value: false),
                parsed => user => user.IsActive == parsed),
            ["language"] = FilterSpec<ApplicationUser>.Of(
                "language",
                value => value.Trim() is { Length: > 0 } trimmed
                    ? (Parsed: true, Value: trimmed)
                    : (Parsed: false, Value: string.Empty),
                language => user => user.Language == language)
        });

    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/users")
            .WithTags("Users")
            .RequireAuthorization();

        group.MapGet("/", ListAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.FleetManager, Roles.HrOfficer, Roles.OperationsDirector))
            .WithName("ListUsers")
            .WithSummary("The users of the caller's own company. Paged, sortable and filterable.")
            .Produces<UserListResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status422UnprocessableEntity);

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
        HttpContext httpContext,
        int? page,
        int? pageSize,
        string? sortBy,
        string? direction,
        string? isActive,
        string? language,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        PageQuery.RefuseUnknownQuery(
            httpContext.Request.Query,
            ["page", "pageSize", "sortBy", "direction", "isActive", "language"]);

        var request = PageQuery.Read(page, pageSize, sortBy, direction, UserSorts.Names);

        var filters = new Dictionary<string, string?>
        {
            ["isActive"] = isActive,
            ["language"] = language
        };

        // The scope is applied in the data-access layer, before the filter narrows the query,
        // so a filter can only ever subtract from what the scope allows.
        var query = db.Users
            .InScope(scope)
            .ApplyFilters(filters, UserFilters);

        var paged = await query.ToPageAsync(
            request,
            UserSorts,
            user => user.Id,
            cancellationToken);

        var roles = await db.UserRoles
            .Where(userRole => paged.Items.Select(user => user.Id).Contains(userRole.UserId))
            .ToDictionaryAsync(userRole => userRole.UserId, userRole => userRole.RoleId, cancellationToken);

        var roleNames = await db.Roles
            .Where(role => roles.Values.Contains(role.Id))
            .ToDictionaryAsync(role => role.Id, role => role.Name!, cancellationToken);

        var items = paged.Items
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

        return Results.Ok(UserListResponse.From(items, paged.Page, paged.PageSize, paged.TotalCount));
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

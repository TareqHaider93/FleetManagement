using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Data;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Endpoints;

/// <summary>
/// The caller's own company. The scope decides which row is returned, so there is no company
/// id in the route for a caller to tamper with.
/// </summary>
public static class CompanyEndpoints
{
    public static IEndpointRouteBuilder MapCompanyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/companies")
            .WithTags("Companies")
            .RequireAuthorization();

        group.MapGet("/current", GetCurrentAsync)
            .WithName("GetCurrentCompany")
            .WithSummary("The caller's own client company.")
            .Produces<ClientCompanyResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static async Task<IResult> GetCurrentAsync(
        IScopeAccessor scopeAccessor,
        FleetDbContext db,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var company = await db.ClientCompanies
            .InScopeCompany(scope)
            .FirstOrDefaultAsync(cancellationToken);

        if (company is null)
        {
            return Results.NotFound(ApiErrors.NotFound("company"));
        }

        return Results.Ok(new ClientCompanyResponse
        {
            Id = company.Id,
            Name = company.Name,
            NameBn = company.NameBn
        });
    }
}

/// <summary>
/// Scopes a query to the caller's company. The extension lives in the data-access layer, so
/// the endpoint cannot forget it.
/// </summary>
public static class CompanyScopeExtensions
{
    public static IQueryable<FleetManagement.Domain.Tenancy.ClientCompany> InScopeCompany(
        this IQueryable<FleetManagement.Domain.Tenancy.ClientCompany> query,
        TenantScope scope)
        => query.Where(company => company.Id == scope.ClientCompanyId);
}

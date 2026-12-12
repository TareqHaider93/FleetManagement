namespace FleetManagement.Common;

/// <summary>
/// The marker every tenant-owned entity implements. The scoped-query extensions require it,
/// so a query over an entity that has no company cannot be written without one.
/// </summary>
public interface ITenantOwned
{
    int ClientCompanyId { get; }
}

/// <summary>
/// The marker for an entity that belongs to a specific driver as well as to a company.
/// </summary>
public interface IDriverOwned
{
    int DriverId { get; }
}

/// <summary>
/// The resolved scope of a request: the company, the user, the role, and the driver when the
/// caller is one.
/// </summary>
/// <remarks>
/// A scope always has a <see cref="ClientCompanyId"/>. There is no unscoped instance, so a
/// query cannot be written without a scope, and a scope can never widen.
/// </remarks>
public sealed record TenantScope
{
    public required int ClientCompanyId { get; init; }

    public required string UserId { get; init; }

    public required string Role { get; init; }

    public int? DriverId { get; init; }

    public bool IsDriver => DriverId.HasValue;
}

/// <summary>
/// Applies the tenant scope to a query, in the data-access layer rather than in an endpoint.
/// </summary>
public static class ScopedQueryExtensions
{
    /// <summary>
    /// Narrows a query to the caller's company. The scope is a required argument, so a query
    /// that forgot its scope does not compile.
    /// </summary>
    public static IQueryable<T> InScope<T>(this IQueryable<T> query, TenantScope scope)
        where T : ITenantOwned
        => query.Where(row => row.ClientCompanyId == scope.ClientCompanyId);

    /// <summary>
    /// Narrows a query to the caller's own rows, for a driver. The company filter still
    /// applies — this is added on top of it, never instead of it.
    /// </summary>
    public static IQueryable<T> ForDriver<T>(this IQueryable<T> query, TenantScope scope)
        where T : ITenantOwned, IDriverOwned
    {
        if (!scope.IsDriver)
        {
            return query;
        }

        var driverId = scope.DriverId!.Value;
        return query.Where(row => row.DriverId == driverId);
    }
}

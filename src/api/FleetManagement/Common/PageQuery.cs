using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Common;

/// <summary>
/// Reads a page out of the query string and applies it to a query.
/// </summary>
/// <remarks>
/// <para>
/// There is **one** reader and **one** applier, so a bad page is refused the same way
/// everywhere and a handler that returns the wrong shape does not compile. The helper is
/// opt-in rather than magic: a middleware cannot add paging to a handler that returns a list,
/// so the handler has to call the helper — and the way to make that reliable is to have
/// exactly one list shape in the system.
/// </para>
/// <para>
/// The order of operations is fixed: scope, then filter, then sort, then count, then page.
/// The scope is applied in the data-access layer before any of this, so a filter can only ever
/// subtract from what the scope allows. The count runs against the scoped and filtered query,
/// so it counts the rows the caller may see and no more.
/// </para>
/// </remarks>
public static class PageQuery
{
    /// <summary>
    /// Reads the page from the query string.
    /// </summary>
    /// <remarks>
    /// Every failure names the field it is about and is refused with a `422`, because the
    /// module's rule is that a validation error names the bad field.
    /// </remarks>
    /// <param name="page">The page, one-based.</param>
    /// <param name="pageSize">How many rows a page holds.</param>
    /// <param name="sortBy">The column to order by. Null means the endpoint's own order.</param>
    /// <param name="direction">The direction, as the caller wrote it.</param>
    /// <param name="allowedSorts">The columns this endpoint may be sorted on.</param>
    public static PageRequest Read(
        int? page,
        int? pageSize,
        string? sortBy,
        string? direction,
        IReadOnlyCollection<string> allowedSorts)
    {
        var resolvedPage = page ?? 1;
        if (resolvedPage < 1)
        {
            throw Invalid("page", "The page starts at 1.");
        }

        var resolvedPageSize = pageSize ?? PageRequest.DefaultPageSize;
        if (resolvedPageSize < 1 || resolvedPageSize > PageRequest.MaxPageSize)
        {
            throw Invalid(
                "pageSize",
                $"The page size is between 1 and {PageRequest.MaxPageSize}.");
        }

        var resolvedSort = sortBy?.Trim();
        if (!string.IsNullOrEmpty(resolvedSort) && !allowedSorts.Contains(resolvedSort, StringComparer.Ordinal))
        {
            throw Invalid(
                "sortBy",
                $"The sort field '{resolvedSort}' is not one this list accepts. It must be one of {Quote(allowedSorts)}.");
        }

        return new PageRequest
        {
            Page = resolvedPage,
            PageSize = resolvedPageSize,
            SortBy = string.IsNullOrEmpty(resolvedSort) ? null : resolvedSort,
            Direction = ReadDirection(direction)
        };
    }

    /// <summary>
    /// Reads the sort direction. An absent or blank direction is ascending.
    /// </summary>
    /// <remarks>
    /// A direction that is neither ascending nor descending is refused rather than folded
    /// into ascending, because a caller who asked for descending and got ascending would not
    /// know the data was ordered the wrong way.
    /// </remarks>
    public static SortDirection ReadDirection(string? direction)
    {
        if (string.IsNullOrWhiteSpace(direction))
        {
            return SortDirection.Ascending;
        }

        var trimmed = direction.Trim().ToLowerInvariant();

        return trimmed switch
        {
            "asc" or "ascending" => SortDirection.Ascending,
            "desc" or "descending" => SortDirection.Descending,
            _ => throw Invalid("direction", "The sort direction must be 'asc' or 'desc'.")
        };
    }

    /// <summary>
    /// Narrows the query by the filters the caller asked for.
    /// </summary>
    /// <remarks>
    /// The filters are applied to an **already scoped** query, so there is no shape of filter
    /// expression that can widen the scope.
    /// </remarks>
    /// <param name="query">The scoped query.</param>
    /// <param name="filters">The raw query-string values, by filter name.</param>
    /// <param name="map">The filters this endpoint accepts.</param>
    public static IQueryable<T> ApplyFilters<T>(
        this IQueryable<T> query,
        IReadOnlyDictionary<string, string?> filters,
        FilterMap<T> map)
    {
        foreach (var (name, raw) in filters)
        {
            if (raw is null)
            {
                continue;
            }

            var spec = map.For(name)
                ?? throw Invalid(name, $"The filter '{name}' is not one this list accepts.");

            if (!spec.CanParse(raw))
            {
                throw Invalid(name, $"The filter '{name}' was not a value this list can read.");
            }

            query = query.Where(spec.Narrow(raw));
        }

        return query;
    }

    /// <summary>
    /// Orders the query by the requested column.
    /// </summary>
    /// <remarks>
    /// The expression comes from the endpoint's allow-list, never from the caller's string.
    /// The order is always made total by the primary key, so a page is stable — two rows with
    /// the same sort value must not swap places between one page and the next.
    /// </remarks>
    public static IQueryable<T> ApplySorting<T>(
        this IQueryable<T> query,
        PageRequest request,
        SortMap<T> sorts,
        Expression<Func<T, object?>> tieBreaker)
    {
        IOrderedQueryable<T>? ordered = null;

        if (request.SortBy is not null && sorts.For(request.SortBy) is { } expression)
        {
            ordered = request.Direction == SortDirection.Descending
                ? query.OrderByDescending(expression)
                : query.OrderBy(expression);
        }

        // The tie-breaker makes the order total. Without it, two rows with the same sort value
        // could appear on two different pages, or on neither.
        ordered = ordered is null
            ? query.OrderBy(tieBreaker)
            : request.Direction == SortDirection.Descending
                ? ordered.ThenByDescending(tieBreaker)
                : ordered.ThenBy(tieBreaker);

        return ordered;
    }

    /// <summary>
    /// Takes the page out of the query and counts the whole thing.
    /// </summary>
    /// <remarks>
    /// The count runs against the scoped and filtered query, so it is the number of rows the
    /// caller may see. The page is `Skip` and `Take` in SQL, so a page of twenty out of eighty
    /// thousand rows reads twenty rows.
    /// </remarks>
    public static async Task<PageResult<T>> ToPageAsync<T>(
        this IQueryable<T> query,
        PageRequest request,
        SortMap<T> sorts,
        Expression<Func<T, object?>> tieBreaker,
        CancellationToken cancellationToken)
    {
        var totalCount = await query.CountAsync(cancellationToken);

        var ordered = query.ApplySorting(request, sorts, tieBreaker);

        var items = await ordered
            .Skip(request.Skip)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return PageResult<T>.Of(items, request.Page, request.PageSize, totalCount);
    }

    /// <summary>
    /// Refuses a query parameter the endpoint does not declare.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A list endpoint binds the parameters it declares and ignores the rest. That is a
    /// reasonable default for a framework and a poor one for a contract: a caller who
    /// writes <c>?nickname=Rahim</c> and gets a list of everybody has been told a lie by
    /// omission, and cannot tell it apart from a filter that matched nothing.
    /// </para>
    /// <para>
    /// So an undeclared parameter is refused and **named**, in the same shape as every other
    /// validation failure. "No results" and "your filter was garbage" are different answers,
    /// and only one of them is true.
    /// </para>
    /// </remarks>
    /// <param name="query">The request's query parameters.</param>
    /// <param name="declared">The names the endpoint accepts.</param>
    public static void RefuseUnknownQuery(
        IEnumerable<KeyValuePair<string, Microsoft.Extensions.Primitives.StringValues>> query,
        IReadOnlyCollection<string> declared)
    {
        foreach (var (name, _) in query)
        {
            if (!declared.Contains(name, StringComparer.Ordinal))
            {
                throw Invalid(
                    name,
                    $"The parameter '{name}' is not one this endpoint accepts.");
            }
        }
    }

    private static ApiException Invalid(string field, string message)
        => new(
            StatusCodes.Status422UnprocessableEntity,
            new ApiErrorResponse
            {
                Errors = [new ApiError { Field = field, Code = ErrorCodes.Invalid, Message = message }]
            });

    private static string Quote(IReadOnlyCollection<string> names)
        => string.Join(", ", names.Select(name => $"'{name}'"));
}

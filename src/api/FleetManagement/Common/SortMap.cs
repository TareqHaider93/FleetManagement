using System.Linq.Expressions;

namespace FleetManagement.Common;

/// <summary>
/// The columns one endpoint may be sorted on, and the expression each one orders by.
/// </summary>
/// <remarks>
/// <para>
/// The allow-list is not optional. Sorting on an arbitrary column is an unindexed scan at
/// best, and at worst a way to order by a column the caller guessed the name of. Each
/// endpoint declares its sortable columns, and a request for an unknown one is a `422` naming
/// it — not a silent no-op, and not a query against an arbitrary column.
/// </para>
/// <para>
/// The map is keyed by **name** rather than by expression, because a name can be compared
/// against the list and listed in the OpenAPI document. A lambda can be neither.
/// </para>
/// </remarks>
/// <typeparam name="T">The entity the map sorts.</typeparam>
public sealed record SortMap<T>(IReadOnlyDictionary<string, Expression<Func<T, object?>>> Columns)
{
    /// <summary>The names a caller may sort on, in the order the endpoint declares them.</summary>
    public IReadOnlyList<string> Names => Columns.Keys.ToList();

    /// <summary>
    /// The expression for a sort name, or null when the name is not on the list.
    /// </summary>
    public Expression<Func<T, object?>>? For(string name)
        => Columns.TryGetValue(name, out var expression) ? expression : null;
}

/// <summary>
/// One filter an endpoint accepts: the name, and the way it narrows the query.
/// </summary>
/// <remarks>
/// <para>
/// The narrowing is an expression over the entity, so the filter is applied **in the
/// database** rather than in memory. A filter that matched in memory would read the whole
/// table and then throw most of it away, which is the opposite of the paging rule.
/// </para>
/// <para>
/// The value is parsed before the query is built, so a value that cannot be read is a `422`
/// naming the filter — not a filter that silently matches nothing, because "no results" and
/// "your filter was garbage" are different answers and the caller cannot tell them apart.
/// </para>
/// </remarks>
/// <typeparam name="T">The entity the map filters.</typeparam>
public sealed record FilterSpec<T>(
    string Name,
    Func<string, bool> CanParse,
    Func<string, Expression<Func<T, bool>>> Narrow)
{
    /// <summary>
    /// A filter over a value the caller supplies, parsed into a typed value.
    /// </summary>
    /// <remarks>
    /// The parse reports failure separately from the value, because the value's own type
    /// cannot carry "not a value of this kind": a <c>bool</c> has no null, and a nullable
    /// <c>bool</c> would make every caller unwrap a second nullability.
    /// </remarks>
    /// <typeparam name="TValue">The parsed value's type.</typeparam>
    /// <param name="name">The filter's name, and the query parameter it comes from.</param>
    /// <param name="parse">Reads the raw value, and says whether it could be read.</param>
    /// <param name="matches">Builds the predicate from the parsed value.</param>
    public static FilterSpec<T> Of<TValue>(
        string name,
        Func<string, (bool Parsed, TValue Value)> parse,
        Func<TValue, Expression<Func<T, bool>>> matches)
        => new(
            name,
            value => parse(value).Parsed,
            raw =>
            {
                var (parsed, value) = parse(raw);

                // The caller checks `CanParse` before the filter is used, so the parse cannot
                // fail here. It is checked anyway rather than trusted, because a filter that
                // threw would take the whole request down.
                if (!parsed)
                {
                    return _ => false;
                }

                return matches(value);
            });
}

/// <summary>
/// The filters one endpoint accepts.
/// </summary>
/// <typeparam name="T">The entity the map filters.</typeparam>
public sealed record FilterMap<T>(IReadOnlyDictionary<string, FilterSpec<T>> Filters)
{
    /// <summary>An empty map, for an endpoint with no filters.</summary>
    public static FilterMap<T> None { get; } = new(new Dictionary<string, FilterSpec<T>>());

    /// <summary>The names a caller may filter on.</summary>
    public IReadOnlyList<string> Names => Filters.Keys.ToList();

    /// <summary>
    /// The filter for a name, or null when the name is not on the list.
    /// </summary>
    public FilterSpec<T>? For(string name)
        => Filters.TryGetValue(name, out var spec) ? spec : null;
}

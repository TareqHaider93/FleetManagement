namespace FleetManagement.Common;

/// <summary>
/// The order a list is returned in.
/// </summary>
/// <remarks>
/// A closed set of two. A direction that is neither is refused rather than folded into
/// ascending, because a caller who asked for descending and got ascending would not know the
/// data was ordered the wrong way.
/// </remarks>
public enum SortDirection
{
    Ascending = 0,
    Descending = 1
}

/// <summary>
/// What the caller asked for: the page, the size, the sort and the direction.
/// </summary>
/// <remarks>
/// A value. It holds no query, no scope and no connection — the reader in
/// <see cref="PageQuery"/> parses it from the query string, and the applier uses it against a
/// query. Every list endpoint reads its page this way, so a bad page is refused the same way
/// everywhere.
/// </remarks>
public sealed record PageRequest
{
    /// <summary>How many rows a page holds when the caller does not say.</summary>
    public const int DefaultPageSize = 20;

    /// <summary>The largest page the API will return.</summary>
    public const int MaxPageSize = 100;

    /// <summary>The page, one-based.</summary>
    public int Page { get; init; } = 1;

    /// <summary>How many rows a page holds.</summary>
    public int PageSize { get; init; } = DefaultPageSize;

    /// <summary>The column to order by, from the endpoint's allow-list. Null means the
    /// endpoint's own default order.</summary>
    public string? SortBy { get; init; }

    /// <summary>Which way to order.</summary>
    public SortDirection Direction { get; init; } = SortDirection.Ascending;

    /// <summary>The number of rows to skip, for the page's offset.</summary>
    public int Skip => (Page - 1) * PageSize;
}

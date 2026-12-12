namespace FleetManagement.Common;

/// <summary>
/// One page of results, with the total.
/// </summary>
/// <remarks>
/// This is **the** list shape. Every list endpoint returns one of these, so there is exactly
/// one shape in the system and a handler that returns the wrong type does not compile.
/// </remarks>
/// <typeparam name="T">The item type. It differs per endpoint, so the document still
/// describes each endpoint's items correctly even though the property name is shared.</typeparam>
public class PageResult<T>
{
    /// <summary>The rows of this page.</summary>
    public required IReadOnlyList<T> Items { get; init; }

    /// <summary>The page, one-based.</summary>
    public required int Page { get; init; }

    /// <summary>How many rows a page holds.</summary>
    public required int PageSize { get; init; }

    /// <summary>How many rows the filters matched, across every page.</summary>
    public required int TotalCount { get; init; }

    /// <summary>How many pages that is.</summary>
    public required int TotalPages { get; init; }

    /// <summary>Builds a page from the items and the count.</summary>
    /// <remarks>
    /// The total pages are computed here rather than by each caller, so a list that is empty
    /// reports zero pages rather than one empty page — which is the answer a caller paging to
    /// the end wants.
    ///
    /// The name is <c>Of</c> rather than <c>From</c>, because a derived list response names
    /// its own <c>From</c> — and a derived <c>From</c> that hid this one would make the
    /// compiler warn on every list the API has.
    /// </remarks>
    public static PageResult<T> Of(IReadOnlyList<T> items, int page, int pageSize, int totalCount)
    {
        var totalPages = pageSize <= 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);

        return new PageResult<T>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        };
    }
}

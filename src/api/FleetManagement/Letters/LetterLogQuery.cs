using FleetManagement.Common;
using FleetManagement.Domain.Letters;

namespace FleetManagement.Letters;

/// <summary>
/// The log's filters. Every one is optional, and they compose with AND.
/// </summary>
/// <remarks>
/// The three filters answer the questions HR actually asks: "what did we send driver X, and
/// when?", "what did this rule send?", and "which ones were suppressed, and why?".
///
/// The status filter accepts the API's own spelling — lower case. A value outside the closed
/// set is refused by the endpoint rather than silently ignored, because a client that typos a
/// status deserves to be told rather than handed an answer that looks like "there were none".
/// </remarks>
public sealed record LetterLogQuery
{
    /// <summary>Which driver.</summary>
    public int? DriverId { get; init; }

    /// <summary>Which rule.</summary>
    public int? RuleId { get; init; }

    /// <summary>Which outcome.</summary>
    public LetterStatus? Status { get; init; }

    /// <summary>The page, one-based.</summary>
    public int Page { get; init; } = 1;

    /// <summary>How many letters per page.</summary>
    public int PageSize { get; init; } = 20;

    /// <summary>The column to order by. Null means the log's own order, newest first.</summary>
    public string? SortBy { get; init; }

    /// <summary>The direction of that order.</summary>
    public SortDirection Direction { get; init; } = SortDirection.Ascending;
}

/// <summary>
/// One page of the log.
/// </summary>
public sealed record LetterLogPage
{
    public required IReadOnlyList<Letter> Letters { get; init; }

    public required int Page { get; init; }

    public required int PageSize { get; init; }

    /// <summary>How many letters the filters matched in total, across every page.</summary>
    public required int TotalCount { get; init; }

    /// <summary>How many pages that is.</summary>
    public required int TotalPages { get; init; }
}

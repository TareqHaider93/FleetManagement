using FleetManagement.Common;

namespace FleetManagement.Contracts;

/// <summary>
/// Create or replace a letter template. The whole template is replaced — there is no partial
/// edit, because a merge rule for each of the five fields would be a decision nobody asked
/// for.
/// </summary>
public sealed class LetterTemplateRequest
{
    /// <summary>The human key, unique within the company.</summary>
    public required string Name { get; init; }

    /// <summary>The English subject.</summary>
    public required string SubjectEn { get; init; }

    /// <summary>The Bangla subject.</summary>
    public required string SubjectBn { get; init; }

    /// <summary>The English body.</summary>
    public required string BodyEn { get; init; }

    /// <summary>The Bangla body.</summary>
    public required string BodyBn { get; init; }
}

/// <summary>One template, as stored.</summary>
public sealed class LetterTemplateResponse
{
    public required int Id { get; init; }

    public required string Name { get; init; }

    public required string SubjectEn { get; init; }

    public required string SubjectBn { get; init; }

    public required string BodyEn { get; init; }

    public required string BodyBn { get; init; }

    public required DateTime CreatedAtUtc { get; init; }

    /// <summary>When the template was last edited. Null until it is.</summary>
    public DateTime? UpdatedAtUtc { get; init; }
}

/// <summary>A company's templates.</summary>
/// <remarks>
/// The list shape is <see cref="PageResult{T}"/>, which every list in the API uses.
/// </remarks>
public sealed class LetterTemplateListResponse : PageResult<LetterTemplateResponse>
{
    /// <summary>Builds a page of templates.</summary>
    public static LetterTemplateListResponse From(
        IReadOnlyList<LetterTemplateResponse> items,
        int page,
        int pageSize,
        int totalCount) => new()
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = pageSize <= 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
}

using System.Text.Json;
using System.Text.Json.Serialization;
using FleetManagement.Common;

namespace FleetManagement.Contracts;

/// <summary>
/// Create a letter rule. The rule is created as a **draft**; activation is a separate, explicit
/// act.
/// </summary>
public sealed class LetterRuleRequest
{
    /// <summary>The human key, unique within the company.</summary>
    public string? Name { get; init; }

    /// <summary>What fires the rule. One of the six trigger names.</summary>
    public string? TriggerType { get; init; }

    /// <summary>How many days ahead of the event the rule fires. Zero means "on the day".</summary>
    public int ThresholdDays { get; init; }

    /// <summary>How serious the warning is. One of the three severity names.</summary>
    public string? Severity { get; init; }

    /// <summary>
    /// The gap between two letters to the same driver under this rule, in whole days. Zero
    /// means no suppression.
    /// </summary>
    public int CoolDownDays { get; init; }

    /// <summary>
    /// The whitelisted condition object. An empty object matches on the trigger alone.
    /// </summary>
    public JsonElement Condition { get; init; }

    /// <summary>The template this rule sends.</summary>
    public int TemplateId { get; init; }
}

/// <summary>One rule, as stored.</summary>
public sealed class LetterRuleResponse
{
    public required int Id { get; init; }

    public required string Name { get; init; }

    public required string TriggerType { get; init; }

    public required int ThresholdDays { get; init; }

    public required string Severity { get; init; }

    public required int CoolDownDays { get; init; }

    /// <summary>The condition object, as it was stored.</summary>
    public required JsonElement Condition { get; init; }

    public required int TemplateId { get; init; }

    /// <summary>The template's name, so the rule can be read without a second call.</summary>
    public required string TemplateName { get; init; }

    /// <summary>Where the rule is in its lifecycle: draft, active or retired.</summary>
    public required string Status { get; init; }

    public required DateTime CreatedAtUtc { get; init; }

    /// <summary>When the rule became active. Null while it is a draft.</summary>
    public DateTime? ActivatedAtUtc { get; init; }

    /// <summary>When the rule was retired. Null until it is.</summary>
    public DateTime? RetiredAtUtc { get; init; }
}

/// <summary>A company's rules.</summary>
/// <remarks>
/// The list shape is <see cref="PageResult{T}"/>, which every list in the API uses.
/// </remarks>
public sealed class LetterRuleListResponse : PageResult<LetterRuleResponse>
{
    /// <summary>Builds a page of rules.</summary>
    public static LetterRuleListResponse From(
        IReadOnlyList<LetterRuleResponse> items,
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

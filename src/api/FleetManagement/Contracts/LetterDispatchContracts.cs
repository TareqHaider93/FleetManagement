using System.Text.Json.Serialization;
using FleetManagement.Common;
using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Letters;

namespace FleetManagement.Contracts;

/// <summary>
/// The result of running a rule.
/// </summary>
public sealed record LetterRunResponse
{
    /// <summary>The rule that was run.</summary>
    public required int RuleId { get; init; }

    /// <summary>Which kind of run this was. Always "live" on this response.</summary>
    public required string Mode { get; init; }

    /// <summary>How many drivers the rule matched.</summary>
    public required int MatchedDrivers { get; init; }

    /// <summary>How many letters were sent.</summary>
    public required int Sent { get; init; }

    /// <summary>How many letters were suppressed by a cool-down.</summary>
    public required int Suppressed { get; init; }

    /// <summary>How many letters failed every attempt.</summary>
    public required int Failed { get; init; }

    /// <summary>What happened to each letter.</summary>
    public required IReadOnlyList<LetterRunItemResponse> Letters { get; init; }
}

/// <summary>
/// One letter of a run.
/// </summary>
public sealed record LetterRunItemResponse
{
    public required int Id { get; init; }

    public required int DriverId { get; init; }

    /// <summary>
    /// The driver's name. HR is about to write to these people, so the name is the one thing a
    /// run's response carries that the log does not.
    /// </summary>
    public required string DriverName { get; init; }

    public required int TemplateId { get; init; }

    /// <summary>The language the letter was written in.</summary>
    public required string Language { get; init; }

    /// <summary>Where the letter ended up.</summary>
    public required string Status { get; init; }

    /// <summary>Why the letter was not sent, when it was suppressed.</summary>
    public string? SuppressionReason { get; init; }

    /// <summary>When the transport confirmed the delivery.</summary>
    public DateTime? SentAtUtc { get; init; }
}

/// <summary>
/// The result of a dry run: what a live run would have done, and the text it would have sent.
/// </summary>
/// <remarks>
/// This is a **different contract** from <see cref="LetterRunResponse"/>, and deliberately so.
/// A live run answers "what happened"; a dry run answers "what would happen, and here is the
/// text you are about to send".
/// </remarks>
public sealed record DryRunResponse
{
    /// <summary>The rule that was dry run.</summary>
    public required int RuleId { get; init; }

    /// <summary>Which kind of run this was. Always "dry" on this response.</summary>
    public required string Mode { get; init; }

    /// <summary>How many drivers the rule matched.</summary>
    public required int MatchedDrivers { get; init; }

    /// <summary>How many letters were sent. Always zero in a dry run.</summary>
    public required int Sent { get; init; }

    /// <summary>How many letters a live run would have suppressed by a cool-down.</summary>
    public required int Suppressed { get; init; }

    /// <summary>How many letters failed. Always zero in a dry run — the transport was never called.</summary>
    public required int Failed { get; init; }

    /// <summary>What each letter would have been.</summary>
    public required IReadOnlyList<DryRunLetterResponse> Letters { get; init; }
}

/// <summary>
/// One letter of a dry run.
/// </summary>
/// <remarks>
/// The statuses are <c>wouldSend</c> and <c>wouldSuppress</c> — deliberately not the letter
/// statuses, because no letter row exists for a dry run. The subject and the body are carried
/// here, and not in the log: the dry run is a preview for the person who asked for it.
/// </remarks>
public sealed record DryRunLetterResponse
{
    public required int DriverId { get; init; }

    /// <summary>The driver's name, in the language of the letter.</summary>
    public required string DriverName { get; init; }

    public required int TemplateId { get; init; }

    /// <summary>The language the letter would be written in.</summary>
    public required string Language { get; init; }

    /// <summary>What a live run would have done: "wouldSend" or "wouldSuppress".</summary>
    public required string Status { get; init; }

    /// <summary>The rendered subject, when the letter would have been sent.</summary>
    public string? Subject { get; init; }

    /// <summary>The rendered body, when the letter would have been sent.</summary>
    public string? Body { get; init; }

    /// <summary>Why a live run would have held the letter back, when it would have.</summary>
    public string? SuppressionReason { get; init; }
}

/// <summary>
/// The letters of the caller's own company.
/// </summary>
/// <remarks>
/// The list shape is <see cref="PageResult{T}"/>, which every list in the API uses.
/// </remarks>
public sealed class LetterListResponse : PageResult<LetterResponse>
{
    /// <summary>Builds a page of letters.</summary>
    public static LetterListResponse From(
        IReadOnlyList<LetterResponse> items,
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

/// <summary>
/// One letter in the log.
/// </summary>
/// <remarks>
/// The log carries no subject and no body. A letter's text is the driver's business, and the
/// log is read over a shoulder.
/// </remarks>
public sealed record LetterResponse
{
    public required int Id { get; init; }

    public required int DriverId { get; init; }

    public required int RuleId { get; init; }

    public required int TemplateId { get; init; }

    /// <summary>The language the letter was written in.</summary>
    public required string Language { get; init; }

    /// <summary>Where the letter ended up.</summary>
    public required string Status { get; init; }

    /// <summary>Why the letter was not sent, when it was suppressed.</summary>
    public string? SuppressionReason { get; init; }

    /// <summary>When the transport confirmed the delivery.</summary>
    public DateTime? SentAtUtc { get; init; }

    /// <summary>When the run produced the letter.</summary>
    public DateTime CreatedAtUtc { get; init; }
}

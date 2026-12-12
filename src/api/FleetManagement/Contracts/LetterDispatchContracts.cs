using System.Text.Json.Serialization;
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
/// The letters of the caller's own company.
/// </summary>
public sealed record LetterListResponse
{
    public required IReadOnlyList<LetterResponse> Letters { get; init; }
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

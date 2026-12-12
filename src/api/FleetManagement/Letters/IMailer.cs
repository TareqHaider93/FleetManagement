using FleetManagement.Domain.Drivers;

namespace FleetManagement.Letters;

/// <summary>
/// The letter to hand to the transport.
/// </summary>
/// <remarks>
/// The recipient's address and name are here because a letter cannot be delivered without them.
/// They never reach a log — the transport's own logging writes the letter id and the outcome
/// only.
/// </remarks>
public sealed record MailMessage
{
    /// <summary>The letter this message carries.</summary>
    public required int LetterId { get; init; }

    /// <summary>The recipient's name.</summary>
    public required string RecipientName { get; init; }

    /// <summary>The recipient's address.</summary>
    public required string RecipientAddress { get; init; }

    /// <summary>The rendered subject.</summary>
    public required string Subject { get; init; }

    /// <summary>The rendered body.</summary>
    public required string Body { get; init; }

    /// <summary>The language the letter was written in.</summary>
    public required PreferredLanguage Language { get; init; }
}

/// <summary>
/// What the transport said about one delivery.
/// </summary>
public sealed record MailResult
{
    /// <summary>Whether the transport confirmed the delivery.</summary>
    public required bool Succeeded { get; init; }

    /// <summary>Why the delivery failed. Never carries personal data.</summary>
    public string? ErrorMessage { get; init; }

    public static MailResult Success() => new() { Succeeded = true };

    public static MailResult Failure(string errorMessage) => new() { Succeeded = false, ErrorMessage = errorMessage };
}

/// <summary>
/// The transport that carries a letter to its driver.
/// </summary>
/// <remarks>
/// The seam exists so the system runs and is testable with no external service, and so a test
/// can substitute a transport that fails on demand. The console transport is the development
/// default; a real SMTP transport is one class and one registration away.
///
/// The transport may **throw** rather than return a failure. The caller treats an exception as a
/// failed attempt, not a crash — the transport is outside the application's control.
/// </remarks>
public interface IMailer
{
    /// <summary>
    /// Hands one letter to the transport.
    /// </summary>
    /// <returns>Whether the delivery was confirmed, and why not when it was not.</returns>
    Task<MailResult> SendAsync(MailMessage message, CancellationToken cancellationToken);
}

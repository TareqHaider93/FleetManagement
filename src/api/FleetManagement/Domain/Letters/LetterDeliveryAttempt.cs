namespace FleetManagement.Domain.Letters;

/// <summary>
/// One attempt to deliver one letter. A letter has many.
/// </summary>
/// <remarks>
/// The attempt row is not a nicety. A letter that failed twice and succeeded on the third has
/// three attempt rows and **one** successful send date. The history survives the retry, and
/// that is the difference between "we tried three times" and "we tried once and it worked".
///
/// The row is written **before** the transport is called, so an attempt that crashes the
/// process is still visible as a started-but-not-completed attempt. "We never tried" and "we
/// tried and the process died" are different facts, and only a row written up front tells them
/// apart.
/// </remarks>
public class LetterDeliveryAttempt
{
    public int Id { get; set; }

    /// <summary>The letter this attempt belongs to.</summary>
    public int LetterId { get; set; }

    /// <summary>The attempt number: 1, 2, 3.</summary>
    public int AttemptNumber { get; set; }

    public DateTime StartedAtUtc { get; set; }

    /// <summary>Null while the attempt is in flight.</summary>
    public DateTime? CompletedAtUtc { get; set; }

    public DeliveryOutcome Outcome { get; set; } = DeliveryOutcome.InFlight;

    /// <summary>
    /// Why the attempt failed. Never carries personal data — no recipient, no subject, no body.
    /// </summary>
    public string? ErrorMessage { get; set; }
}

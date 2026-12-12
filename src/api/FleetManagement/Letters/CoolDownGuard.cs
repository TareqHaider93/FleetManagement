namespace FleetManagement.Letters;

/// <summary>
/// The answer to "is this letter due, or is it inside its cool-down?".
/// </summary>
/// <remarks>
/// The decision is either "send" or "suppress, with this reason". The reason is not decoration:
/// it is what the letter row records, and it is what HR reads when they ask why a driver was
/// not warned.
/// </remarks>
public sealed record CoolDownDecision
{
    /// <summary>Whether the letter may be sent now.</summary>
    public required bool MaySend { get; init; }

    /// <summary>Why the letter was suppressed. Null when it may be sent.</summary>
    public string? SuppressionReason { get; init; }

    /// <summary>The send the window was measured from. Null when there has never been one.</summary>
    public DateTime? LastSuccessfulSendUtc { get; init; }

    /// <summary>The instant the window closes.</summary>
    public DateTime? WindowClosesAtUtc { get; init; }

    public static CoolDownDecision Send(DateTime? lastSuccessfulSendUtc) => new()
    {
        MaySend = true,
        LastSuccessfulSendUtc = lastSuccessfulSendUtc
    };

    public static CoolDownDecision Suppress(string reason, DateTime lastSuccessfulSendUtc, DateTime windowClosesAtUtc) => new()
    {
        MaySend = false,
        SuppressionReason = reason,
        LastSuccessfulSendUtc = lastSuccessfulSendUtc,
        WindowClosesAtUtc = windowClosesAtUtc
    };
}

/// <summary>
/// The cool-down rule. One comparison against a send time.
/// </summary>
/// <remarks>
/// The rule is a **pure function**. It never touches the database, never reads a clock and
/// never reads configuration — the last send and the current instant are passed in. That is
/// what makes the window's edges testable without a database or a frozen clock.
///
/// The window opens at the last **successful** send and at nothing else. A failed send
/// consumes nothing, so the letter is still due on the next run. See ADR 0009.
/// </remarks>
public static class CoolDownGuard
{
    /// <summary>
    /// Whether the letter may be sent now.
    /// </summary>
    /// <param name="coolDownDays">
    /// The rule's cool-down in whole days. Zero means every run sends, which is a legitimate
    /// policy rather than a disabled feature.
    /// </param>
    /// <param name="lastSuccessfulSendUtc">
    /// When the same letter was last sent successfully, or null when it never was.
    /// </param>
    /// <param name="nowUtc">The current instant.</param>
    public static CoolDownDecision Check(
        int coolDownDays,
        DateTime? lastSuccessfulSendUtc,
        DateTime nowUtc)
    {
        if (lastSuccessfulSendUtc is null)
        {
            // The letter has never been sent, so the window has never opened.
            return CoolDownDecision.Send(null);
        }

        var windowClosesAt = lastSuccessfulSendUtc.Value.AddDays(coolDownDays);

        if (nowUtc < windowClosesAt)
        {
            return CoolDownDecision.Suppress(
                $"The same letter was sent on {lastSuccessfulSendUtc.Value:yyyy-MM-dd} and the cool-down of {coolDownDays} day(s) has not passed.",
                lastSuccessfulSendUtc.Value,
                windowClosesAt);
        }

        return CoolDownDecision.Send(lastSuccessfulSendUtc.Value);
    }
}

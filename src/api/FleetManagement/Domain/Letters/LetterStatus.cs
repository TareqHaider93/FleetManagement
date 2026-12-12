namespace FleetManagement.Domain.Letters;

/// <summary>
/// Where a letter is in its life.
/// </summary>
/// <remarks>
/// The ordinals are load-bearing: the cool-down index filters on the ordinal of
/// <see cref="Sent"/>, because the column holds an integer. A filter written against the
/// wrong ordinal would match nothing, and the cool-down would silently stop suppressing —
/// in the dangerous direction, where every driver is warned on every run.
/// </remarks>
public enum LetterStatus
{
    /// <summary>The letter exists and has not been handed to the transport.</summary>
    Pending = 0,

    /// <summary>An attempt is in flight.</summary>
    Sending = 1,

    /// <summary>The transport confirmed the delivery. The only state the cool-down reads.</summary>
    Sent = 2,

    /// <summary>The letter was due but inside its cool-down, so it was not sent.</summary>
    Suppressed = 3,

    /// <summary>Every attempt failed. The cool-down is untouched.</summary>
    Failed = 4
}

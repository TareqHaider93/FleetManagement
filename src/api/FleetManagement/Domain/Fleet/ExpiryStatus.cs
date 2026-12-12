namespace FleetManagement.Domain.Fleet;

/// <summary>
/// The state of one document on one Dhaka date. Computed on read, never stored — a stored
/// verdict drifts the moment the date changes.
/// </summary>
public sealed record ExpiryStatus
{
    public required int DocumentId { get; init; }

    public required DocumentType DocumentType { get; init; }

    /// <summary>The stored civil date, unchanged.</summary>
    public DateOnly? ExpiryDate { get; init; }

    /// <summary>Whether the document has expired on the judged date.</summary>
    public required bool IsExpired { get; init; }

    /// <summary>Whether the document has no expiry date at all.</summary>
    public required bool IsNonExpiring { get; init; }
}

/// <summary>
/// What the refusal names, so a fleet manager knows what to fix.
/// </summary>
public sealed record ExpiredDocumentSummary
{
    public required DocumentType DocumentType { get; init; }

    /// <summary>The document's number. Never logged.</summary>
    public required string Number { get; init; }

    /// <summary>The day the document expired.</summary>
    public required DateOnly ExpiryDate { get; init; }
}

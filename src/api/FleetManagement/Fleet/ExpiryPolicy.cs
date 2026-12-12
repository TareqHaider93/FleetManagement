using FleetManagement.Domain.Fleet;

namespace FleetManagement.Fleet;

/// <summary>
/// The expiry rule. One comparison against a Dhaka date.
/// </summary>
/// <remarks>
/// The rule is a pure function. It never touches the database, never reads a clock and never
/// reads configuration — the Dhaka date is passed in. That is what makes the midnight
/// boundary testable without a database or a frozen clock.
/// </remarks>
public static class ExpiryPolicy
{
    /// <summary>
    /// Whether a document has expired on the given Dhaka date.
    /// </summary>
    /// <remarks>
    /// The comparison is <c>expiry_date &lt; dhakaToday</c>. The expiry date itself is still
    /// valid, for the whole of that day. The naive reading — expired when the expiry date is
    /// in the past — blocks a truck at 00:01 on the expiry date, stopping a fleet that was
    /// compliant the previous minute.
    /// </remarks>
    public static bool IsExpiredOn(DateOnly? expiryDate, DateOnly dhakaToday)
        => expiryDate.HasValue && expiryDate.Value < dhakaToday;

    /// <summary>The status of one document on the given Dhaka date.</summary>
    public static ExpiryStatus StatusOf(TruckDocument document, DateOnly dhakaToday)
    {
        var isExpired = IsExpiredOn(document.ExpiryDate, dhakaToday);

        return new ExpiryStatus
        {
            DocumentId = document.Id,
            DocumentType = document.DocumentType,
            ExpiryDate = document.ExpiryDate,
            IsExpired = isExpired,
            IsNonExpiring = !document.ExpiryDate.HasValue
        };
    }

    /// <summary>
    /// The expired documents of a truck, in the order they were given. This is what the
    /// refusal names.
    /// </summary>
    public static IReadOnlyList<ExpiredDocumentSummary> ExpiredDocumentsOf(
        IEnumerable<TruckDocument> documents,
        DateOnly dhakaToday)
        => documents
            .Where(document => IsExpiredOn(document.ExpiryDate, dhakaToday))
            .Select(document => new ExpiredDocumentSummary
            {
                DocumentType = document.DocumentType,
                Number = document.Number,
                ExpiryDate = document.ExpiryDate!.Value
            })
            .ToList();
}

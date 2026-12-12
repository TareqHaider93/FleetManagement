using FleetManagement.Common;

namespace FleetManagement.Domain.Fleet;

/// <summary>
/// One of a truck's three legal documents.
/// </summary>
public class TruckDocument : ITenantOwned
{
    public int Id { get; set; }

    public int ClientCompanyId { get; set; }

    /// <summary>The truck the document belongs to.</summary>
    public int TruckId { get; set; }

    public DocumentType DocumentType { get; set; }

    /// <summary>The document's own number. Never logged.</summary>
    public required string Number { get; set; }

    /// <summary>
    /// The last civil day the document is valid. A <see cref="DateOnly"/>, not a timestamp —
    /// a <c>datetime</c> would drag a timezone into a value that is a civil day.
    /// </summary>
    /// <remarks>
    /// Null means the document never expires, not that it has expired. The two are different
    /// facts and the difference decides whether a truck can move.
    /// </remarks>
    public DateOnly? ExpiryDate { get; set; }

    /// <summary>Who issued the document. Never logged.</summary>
    public required string IssuedBy { get; set; }

    /// <summary>
    /// A superseded document is deactivated, not deleted. A licence that expired and was renewed
    /// is two records, so the letter history keeps the fact that the truck was ever out of date.
    /// </summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }
}

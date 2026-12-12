using FleetManagement.Common;
using FleetManagement.Domain.Fleet;

namespace FleetManagement.Contracts;

/// <summary>Record a document against a truck.</summary>
public sealed class RecordDocumentRequest
{
    /// <summary>Which of the three legal documents this is.</summary>
    public required DocumentType DocumentType { get; init; }

    /// <summary>The document's own number.</summary>
    public required string Number { get; init; }

    /// <summary>
    /// The last civil day the document is valid. Omit it for a document that never expires.
    /// </summary>
    public DateOnly? ExpiryDate { get; init; }

    /// <summary>Who issued the document.</summary>
    public required string IssuedBy { get; init; }
}

/// <summary>One document, with its expiry status.</summary>
public sealed class TruckDocumentResponse
{
    public required int Id { get; init; }

    public required DocumentType DocumentType { get; init; }

    public required string Number { get; init; }

    public DateOnly? ExpiryDate { get; init; }

    /// <summary>Whether the document has expired on the judged date.</summary>
    public required bool IsExpired { get; init; }

    /// <summary>Whether the document has no expiry date at all.</summary>
    public required bool IsNonExpiring { get; init; }

    public required string IssuedBy { get; init; }
}

/// <summary>An expired document, named.</summary>
public sealed class ExpiredDocumentResponse
{
    public required DocumentType DocumentType { get; init; }

    public required string Number { get; init; }

    public required DateOnly ExpiryDate { get; init; }
}

/// <summary>
/// A truck's documents and their expiry status.
/// </summary>
/// <remarks>
/// The paging block is the same one every list carries — <see cref="PageResult{T}"/> — so a
/// list with context is still one list shape. The three extra fields ride alongside it.
/// </remarks>
public sealed class TruckDocumentsResponse : PageResult<TruckDocumentResponse>
{
    public required int TruckId { get; init; }

    public required string PlateNumber { get; init; }

    /// <summary>
    /// The date the verdict was made against, so a reader can see it without having to know
    /// the server's timezone.
    /// </summary>
    public required DateOnly TodayInDhaka { get; init; }

    /// <summary>The expired documents, named.</summary>
    public required IReadOnlyList<ExpiredDocumentResponse> ExpiredDocuments { get; init; }
}

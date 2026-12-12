using FleetManagement.Common;
using FleetManagement.Domain.Fleet;

namespace FleetManagement.Fleet;

/// <summary>
/// The refusal for a truck whose documents have expired. It names every expired document.
/// </summary>
/// <remarks>
/// The shape is built here and the blocking lands in unit 003, where the assignment and the
/// start live. Both callers use this one, so the refusal cannot drift between them.
/// </remarks>
public static class ExpiredDocumentException
{
    /// <summary>The machine code a client branches on.</summary>
    public const string Code = "expired_document";

    /// <summary>
    /// Builds the refusal for a set of expired documents.
    /// </summary>
    /// <remarks>
    /// The status is 409: the request is well-formed and the caller is allowed to make it,
    /// but the truck's current state forbids it. 422 would blame the request and 403 would say
    /// the caller may not do this at all — neither is true.
    /// </remarks>
    public static ApiException Build(IReadOnlyList<ExpiredDocumentSummary> expired)
    {
        if (expired.Count == 0)
        {
            throw new ArgumentException("A refusal must name at least one expired document.", nameof(expired));
        }

        var details = string.Join(
            ", ",
            expired.Select(document =>
                $"{document.DocumentType} ({document.Number}, expired on {document.ExpiryDate:yyyy-MM-dd})"));

        var count = expired.Count == 1 ? "1 expired document" : $"{expired.Count} expired documents";

        return new ApiException(
            StatusCodes.Status409Conflict,
            new ApiErrorResponse
            {
                Errors =
                [
                    new ApiError
                    {
                        Field = "documents",
                        Code = Code,
                        Message = $"The truck has {count}: {details}."
                    }
                ]
            });
    }
}

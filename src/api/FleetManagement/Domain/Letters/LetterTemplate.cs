using FleetManagement.Common;

namespace FleetManagement.Domain.Letters;

/// <summary>
/// The text of one warning letter, in English and in Bangla.
/// </summary>
/// <remarks>
/// The text is plain and is never interpreted. It is stored as written and rendered by a
/// literal scan for <c>{{name}}</c>, so nothing in this entity's text can ever be evaluated.
/// The renderer lives in <c>Letters/LetterRenderer.cs</c> and has no interpreter in it.
/// </remarks>
public class LetterTemplate : ITenantOwned
{
    public int Id { get; set; }

    public int ClientCompanyId { get; set; }

    /// <summary>
    /// The human key, unique within the company. A rule points at a template by id; this is
    /// what HR reads.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>The English subject. Required — a template with no subject cannot be sent.</summary>
    public required string SubjectEn { get; set; }

    /// <summary>The Bangla subject.</summary>
    public required string SubjectBn { get; set; }

    /// <summary>The English body.</summary>
    public required string BodyEn { get; set; }

    /// <summary>The Bangla body.</summary>
    public required string BodyBn { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    /// <summary>
    /// When the template was last edited. Null until it is.
    /// </summary>
    /// <remarks>
    /// There is no version history: an edit replaces the text in place. The history that does
    /// exist — what a driver was actually told — lives in the letters that were sent.
    /// </remarks>
    public DateTime? UpdatedAtUtc { get; set; }
}

using FleetManagement.Common;

namespace FleetManagement.Domain.Letters;

/// <summary>
/// One warning letter, addressed to one driver, produced by one rule run.
/// </summary>
/// <remarks>
/// Two decisions are load-bearing here.
///
/// The letter stores the **rendered** subject and body, not a reference to the template. A
/// template can be edited tomorrow; the letter that was sent yesterday must still say what was
/// sent. The letter log reads this row, and a log that re-rendered would show a letter nobody
/// received.
///
/// <see cref="SentAtUtc"/> is null until the send **succeeds**. The naive implementation sets
/// it when the letter is handed to the transport, and then a mail outage means every driver
/// silently loses their warning letter for thirty days — and nobody notices, because the
/// letters look like they were sent. The null is what makes the cool-down measure from a
/// success. See ADR 0009.
/// </remarks>
public class Letter : ITenantOwned, IDriverOwned
{
    public int Id { get; set; }

    public int ClientCompanyId { get; set; }

    /// <summary>Who the letter is for.</summary>
    public int DriverId { get; set; }

    /// <summary>The rule that produced the letter.</summary>
    public int RuleId { get; set; }

    /// <summary>The template the letter was rendered from.</summary>
    public int TemplateId { get; set; }

    /// <summary>
    /// The language the letter was written in — the driver's own language, never the caller's.
    /// </summary>
    public Domain.Drivers.PreferredLanguage Language { get; set; }

    /// <summary>The rendered subject. The text that was sent.</summary>
    public required string Subject { get; set; }

    /// <summary>The rendered body.</summary>
    public required string Body { get; set; }

    public LetterStatus Status { get; set; } = LetterStatus.Pending;

    /// <summary>
    /// Why the letter was not sent, when it was suppressed. Null unless the status is
    /// <see cref="LetterStatus.Suppressed"/>.
    /// </summary>
    public string? SuppressionReason { get; set; }

    /// <summary>
    /// When the transport confirmed the delivery. Null until then, and null forever if every
    /// attempt failed.
    /// </summary>
    public DateTime? SentAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

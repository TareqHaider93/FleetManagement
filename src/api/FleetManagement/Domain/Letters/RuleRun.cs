using FleetManagement.Common;

namespace FleetManagement.Domain.Letters;

/// <summary>
/// The trace of one execution of a rule — live or dry.
/// </summary>
/// <remarks>
/// A dry run that leaves no trace is a claim; a dry run that leaves a trace is evidence. "We
/// only tested it" has to be an evidenced statement, not an assertion.
///
/// The row is written when the run **starts**, so a run that crashes the process leaves a row
/// with a start and no end — which is exactly the run most worth knowing about. The
/// alternative, writing the row only at the end, loses precisely that run.
///
/// The trace holds **counts, not content**. No driver names, no subjects, no bodies. The
/// detail lives in the letters, and the letters belong to the driver.
/// </remarks>
public class RuleRun : ITenantOwned
{
    public int Id { get; set; }

    public int ClientCompanyId { get; set; }

    /// <summary>The rule that was run.</summary>
    public int RuleId { get; set; }

    /// <summary>Which kind of run this was.</summary>
    public RunMode Mode { get; set; }

    /// <summary>When the run began.</summary>
    public DateTime StartedAtUtc { get; set; }

    /// <summary>
    /// When the run ended. Null while it is still going, and null forever if it did not finish.
    /// </summary>
    public DateTime? CompletedAtUtc { get; set; }

    /// <summary>How many drivers the rule matched.</summary>
    public int MatchedCount { get; set; }

    /// <summary>How many letters went out. Zero in a dry run, because nothing was sent.</summary>
    public int SentCount { get; set; }

    /// <summary>
    /// How many the cool-down held back. In a dry run it is how many a live run would have held
    /// back.
    /// </summary>
    public int SuppressedCount { get; set; }

    /// <summary>
    /// How many failed every attempt. Zero in a dry run, because the transport was never called.
    /// </summary>
    public int FailedCount { get; set; }
}

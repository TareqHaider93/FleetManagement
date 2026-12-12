using FleetManagement.Common;

namespace FleetManagement.Domain.Rules;

/// <summary>
/// One warning policy, owned by one client company.
/// </summary>
/// <remarks>
/// A rule is **data**, never code. It is a row the evaluator reads; nothing in it is
/// interpreted. The trigger is a value from a closed set, the condition object is a whitelisted
/// set of keys, and the numbers are bounded — so everything a rule can say was enumerable at
/// design time.
///
/// The rule points at a template by **id**, not by key. A key can dangle when the template it
/// names is renamed; an id cannot. The template's own name stays the human key, and it is what
/// HR reads.
/// </remarks>
public class LetterRule : ITenantOwned
{
    public int Id { get; set; }

    public int ClientCompanyId { get; set; }

    /// <summary>
    /// The human key, unique within the company.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>What fires the rule. A value from the closed trigger set.</summary>
    public TriggerType TriggerType { get; set; }

    /// <summary>
    /// How many days ahead of the event the rule fires. Zero means "on the day".
    /// </summary>
    /// <remarks>
    /// The threshold is **not** part of the clash key — at most one rule per company and trigger
    /// is active at a time. Changing the threshold is a policy change, made by activating a
    /// replacement. See ADR 0008.
    /// </remarks>
    public int ThresholdDays { get; set; }

    /// <summary>How serious the warning is. Recorded, not yet acted on.</summary>
    public RuleSeverity Severity { get; set; }

    /// <summary>
    /// The gap between two letters to the same driver under this rule, in whole days. Zero
    /// means no suppression.
    /// </summary>
    public int CoolDownDays { get; set; }

    /// <summary>
    /// The whitelisted condition object, as JSON. An empty object matches on the trigger alone.
    /// </summary>
    /// <remarks>
    /// The object is parsed and checked against a whitelist; it is never interpreted. Its shape
    /// is closed in code, so an unknown key is refused when the rule is saved.
    /// </remarks>
    public required string ConditionJson { get; set; }

    /// <summary>The template this rule sends.</summary>
    public int LetterTemplateId { get; set; }

    /// <summary>Where the rule is in its lifecycle.</summary>
    public RuleStatus Status { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    /// <summary>When the rule became active. Null while it is a draft.</summary>
    public DateTime? ActivatedAtUtc { get; set; }

    /// <summary>
    /// When the rule was retired. Null until it is.
    /// </summary>
    /// <remarks>
    /// A retired rule is kept, not deleted. The rule table is the evidence that the policy
    /// changed and when — which is the answer to "why did this driver get a letter on the 3rd
    /// and not on the 17th?".
    /// </remarks>
    public DateTime? RetiredAtUtc { get; set; }
}

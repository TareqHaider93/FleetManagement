namespace FleetManagement.Domain.Rules;

/// <summary>
/// How serious a warning letter is.
/// </summary>
/// <remarks>
/// The severity is **recorded**, not interpreted. Nothing in this system changes its behaviour
/// based on severity yet, and inventing a behaviour nobody asked for would be speculation. It is
/// here because it is in the brief and because it is what a human reads first.
///
/// When a behaviour is needed — a different template for a critical warning, a different
/// channel — it is added then, with the same discipline the trigger set has: the set of
/// behaviours stays closed and lives in code.
/// </remarks>
public enum RuleSeverity
{
    /// <summary>A notice.</summary>
    Info = 0,

    /// <summary>The default.</summary>
    Warning = 1,

    /// <summary>The most serious.</summary>
    Critical = 2
}

namespace FleetManagement.Domain.Rules;

/// <summary>
/// The lifecycle of a letter rule.
/// </summary>
/// <remarks>
/// The draft/active split is the point of story 014. A rule HR is still working on cannot fire,
/// so a rule is created as a draft and activation is a separate, explicit act.
///
/// The ordinals matter: the filtered unique index filters on `Status = 1`, which is `active`.
/// Changing the order of these values would silently change what the index filters on, so the
/// ordinals are fixed. The API test that activates two rules for one trigger covers it.
/// </remarks>
public enum RuleStatus
{
    /// <summary>Being worked on. Cannot fire.</summary>
    Draft = 0,

    /// <summary>In force. Exactly one per (company, trigger).</summary>
    Active = 1,

    /// <summary>Superseded. Kept with its retirement date.</summary>
    Retired = 2
}

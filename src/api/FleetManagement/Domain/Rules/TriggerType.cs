namespace FleetManagement.Domain.Rules;

/// <summary>
/// What can fire a letter rule.
/// </summary>
/// <remarks>
/// The set is **closed** and it lives in code. HR cannot invent a trigger, and a rule naming a
/// trigger the evaluator does not know is refused when the rule is saved.
///
/// The alternative — a configurable trigger the evaluator interprets — is the "stored text gets
/// executed" failure the template unit exists to prevent, in a different costume. Adding a
/// trigger means adding a case to the evaluator, which means a release. That is the trade.
///
/// The names are PascalCase in the API and are stored as their ordinal. The ordinal is a
/// faithful, compact representation because the set can never hold a value outside it.
/// </remarks>
public enum TriggerType
{
    /// <summary>A truck licence is within the rule's threshold of expiry.</summary>
    LicenceExpiring = 0,

    /// <summary>A truck licence has expired.</summary>
    LicenceExpired = 1,

    /// <summary>A truck registration is within the rule's threshold of expiry.</summary>
    RegistrationExpiring = 2,

    /// <summary>A truck registration has expired.</summary>
    RegistrationExpired = 3,

    /// <summary>Truck insurance is within the rule's threshold of expiry.</summary>
    InsuranceExpiring = 4,

    /// <summary>Truck insurance has expired.</summary>
    InsuranceExpired = 5
}

namespace FleetManagement.Domain.Fleet;

/// <summary>
/// The three legal documents a truck holds. All three block a trip — decision O6.
/// </summary>
public enum DocumentType
{
    /// <summary>The driving licence.</summary>
    Licence = 1,

    /// <summary>The vehicle registration certificate.</summary>
    Registration = 2,

    /// <summary>The insurance certificate.</summary>
    Insurance = 3
}

namespace FleetManagement.Domain.Drivers;

/// <summary>
/// The language a driver's letters are written in.
/// </summary>
/// <remarks>
/// The enum has two values because a third would be a language nobody has a template for, and
/// the renderer would have to guess. The language is the driver's own — never the caller's and
/// never the request's.
/// </remarks>
public enum PreferredLanguage
{
    /// <summary>English.</summary>
    En = 0,

    /// <summary>Bangla.</summary>
    Bn = 1
}

namespace FleetManagement.Domain.Letters;

/// <summary>
/// Which kind of rule run this is.
/// </summary>
/// <remarks>
/// The mode decides two things and nothing else: whether the transport is called, and whether a
/// <see cref="Letter"/> row is written. Everything else — the matching, the cool-down check,
/// the rendering — is the same code, called the same way, in both modes.
///
/// The set is closed. A mode that is neither live nor dry does not exist, so a client that asks
/// for one is refused rather than given the nearest thing.
/// </remarks>
public enum RunMode
{
    /// <summary>Renders, records and sends.</summary>
    Live = 0,

    /// <summary>Renders and reports. Sends nothing, records no letter, and moves no cool-down.</summary>
    Dry = 1
}

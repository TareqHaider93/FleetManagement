namespace FleetManagement.Domain.Letters;

/// <summary>
/// What a dry run *would* have done with a letter.
/// </summary>
/// <remarks>
/// This is deliberately **not** <see cref="LetterStatus"/>. A dry run writes no letter row, so
/// there is no letter whose status could be reported — only a decision a live run would have
/// taken. Reusing `sent` would be a lie in the field name, and reusing `suppressed` would
/// suggest a letter that existed and was held back, when in fact nothing was ever recorded.
///
/// The set is closed. Two values, and a third is not a thing that can happen.
/// </remarks>
public enum DryRunStatus
{
    /// <summary>A live run would have sent this letter.</summary>
    WouldSend = 0,

    /// <summary>
    /// A live run would have held this letter back, and the reason is given. The letter that
    /// held it back was the cool-down.
    /// </summary>
    WouldSuppress = 1
}

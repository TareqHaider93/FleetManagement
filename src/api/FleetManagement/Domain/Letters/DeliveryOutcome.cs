namespace FleetManagement.Domain.Letters;

/// <summary>
/// How one delivery attempt ended.
/// </summary>
public enum DeliveryOutcome
{
    /// <summary>The attempt has started and has not finished.</summary>
    InFlight = 0,

    /// <summary>The transport confirmed the delivery.</summary>
    Succeeded = 1,

    /// <summary>The transport refused the delivery, or failed.</summary>
    Failed = 2
}

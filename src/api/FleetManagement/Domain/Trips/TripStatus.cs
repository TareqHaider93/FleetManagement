namespace FleetManagement.Domain.Trips;

/// <summary>
/// The states of a trip.
/// </summary>
/// <remarks>
/// The states move forward and never back. <see cref="Completed"/> is modelled but not
/// reachable in this unit: the brief asks for assignment and start, and a completion endpoint
/// with no stated requirement would be inventing scope. The state is there for the next unit
/// to use.
/// </remarks>
public enum TripStatus
{
    /// <summary>The truck and the driver are named, and the trip has not moved.</summary>
    Assigned = 0,

    /// <summary>The trip is under way.</summary>
    Started = 1,

    /// <summary>The trip has finished.</summary>
    Completed = 2
}

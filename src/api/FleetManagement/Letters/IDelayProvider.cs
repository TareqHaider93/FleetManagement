namespace FleetManagement.Letters;

/// <summary>
/// The wait between two delivery attempts.
/// </summary>
/// <remarks>
/// The seam exists so the tests do not actually sleep. The production implementation waits; the
/// test implementation returns immediately, and the retry behaviour — the number of attempts,
/// the order, the outcome of each — is the same either way.
///
/// The wait happens **outside** any database transaction. A transaction held across a sleep is
/// a transaction held across a slow external call, which is how a connection pool runs out.
/// </remarks>
public interface IDelayProvider
{
    /// <summary>Waits for the given duration.</summary>
    Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken);
}

/// <summary>
/// The real wait.
/// </summary>
public sealed class TaskDelayProvider : IDelayProvider
{
    /// <inheritdoc />
    public Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken)
        => Task.Delay(duration, cancellationToken);
}

using FleetManagement.Letters;
using Microsoft.Extensions.Logging;

namespace FleetManagement.Api.Tests.Infrastructure;

/// <summary>
/// A transport the test controls: it can be told to fail, and it records what it was asked to
/// send.
/// </summary>
/// <remarks>
/// The transport is a seam, so a failed send is simulated rather than waited for. The test
/// project never sleeps — the delay provider is replaced too — so the retry path is exercised
/// in milliseconds rather than in seconds.
/// </remarks>
public sealed class ControllableMailer(ILogger<ControllableMailer> logger) : IMailer
{
    private readonly List<MailMessage> _sent = [];
    private readonly Lock _gate = new();

    /// <summary>How many of the next calls succeed before the transport starts failing.</summary>
    public int SucceedsBeforeFailing { get; set; } = int.MaxValue;

    /// <summary>How many calls the transport has been asked to make.</summary>
    public int CallCount { get; private set; }

    /// <summary>Whether the transport throws instead of returning a failure.</summary>
    public bool Throws { get; set; }

    /// <summary>The messages the transport was handed, in order.</summary>
    public IReadOnlyList<MailMessage> Sent
    {
        get
        {
            lock (_gate)
            {
                return _sent.ToList();
            }
        }
    }

    /// <inheritdoc />
    public Task<MailResult> SendAsync(MailMessage message, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            CallCount++;

            if (CallCount <= SucceedsBeforeFailing)
            {
                _sent.Add(message);
                logger.LogInformation("Controllable mailer delivered letter {LetterId}", message.LetterId);
                return Task.FromResult(MailResult.Success());
            }
        }

        if (Throws)
        {
            // The transport is outside the application's control, and an exception from it is a
            // failed send rather than a crash.
            throw new InvalidOperationException("The mail transport is unavailable.");
        }

        logger.LogWarning("Controllable mailer refused letter {LetterId}", message.LetterId);
        return Task.FromResult(MailResult.Failure("The mail transport refused the message."));
    }
}

/// <summary>
/// A delay provider that does not wait.
/// </summary>
/// <remarks>
/// The retry behaviour — the number of attempts, the order, the outcome of each — is the same
/// whether the wait is real or not. The production path is the one that reads the clock.
/// </remarks>
public sealed class InstantDelayProvider : IDelayProvider
{
    /// <summary>How many delays were requested.</summary>
    public int DelayCount { get; private set; }

    /// <summary>The durations that were asked for, in order.</summary>
    public List<TimeSpan> Durations { get; } = [];

    /// <inheritdoc />
    public Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken)
    {
        DelayCount++;
        Durations.Add(duration);
        return Task.CompletedTask;
    }
}

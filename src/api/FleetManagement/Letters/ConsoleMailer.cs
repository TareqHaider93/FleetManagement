using Microsoft.Extensions.Logging;

namespace FleetManagement.Letters;

/// <summary>
/// The development transport. It writes the letter to the log and succeeds.
/// </summary>
/// <remarks>
/// It writes **nothing personal**. The line carries the letter id, the language and the
/// outcome — not the recipient, not the subject, not the body. The console is a development
/// convenience, and a developer who pastes a console into a ticket should not paste a driver's
/// name into it.
/// </remarks>
public sealed class ConsoleMailer(ILogger<ConsoleMailer> logger) : IMailer
{
    /// <inheritdoc />
    public Task<MailResult> SendAsync(MailMessage message, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Delivered letter {LetterId} in language {Language}",
            message.LetterId,
            message.Language);

        return Task.FromResult(MailResult.Success());
    }
}

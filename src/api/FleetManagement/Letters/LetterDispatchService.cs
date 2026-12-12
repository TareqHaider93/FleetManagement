using System.Linq.Expressions;
using FleetManagement.Common;
using FleetManagement.Data;
using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Letters;
using FleetManagement.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Letters;

/// <summary>
/// The outcome of running one rule.
/// </summary>
/// <remarks>
/// The summary is the whole answer. A run where one letter failed and forty succeeded is a
/// **successful run with one failure in it** — the other letters went out, and answering an
/// error would tell HR that nothing was sent, which is the worst possible lie.
/// </remarks>
public sealed record LetterRunResult
{
    public required int RuleId { get; init; }

    /// <summary>Which kind of run this was.</summary>
    public required RunMode Mode { get; init; }

    public required int MatchedDrivers { get; init; }

    public required int Sent { get; init; }

    public required int Suppressed { get; init; }

    public required int Failed { get; init; }

    public required IReadOnlyList<LetterOutcome> Letters { get; init; }
}

/// <summary>
/// What happened to one letter.
/// </summary>
public sealed record LetterOutcome
{
    public required int LetterId { get; init; }

    public required int DriverId { get; init; }

    public required string DriverName { get; init; }

    public required int TemplateId { get; init; }

    public required PreferredLanguage Language { get; init; }

    public required LetterStatus Status { get; init; }

    public string? SuppressionReason { get; init; }

    public DateTime? SentAtUtc { get; init; }
}

/// <summary>
/// What a dry run *would* have done with one letter.
/// </summary>
/// <remarks>
/// This is a **different vocabulary** from <see cref="LetterStatus"/>, and deliberately so.
/// No letter row exists for a dry run, so `sent` would be a lie and `suppressed` would suggest
/// a letter that existed and was held back. `wouldSend` and `wouldSuppress` are honest about
/// the fact that nothing was recorded.
/// </remarks>
public sealed record DryRunLetter
{
    public required int DriverId { get; init; }

    public required string DriverName { get; init; }

    public required int TemplateId { get; init; }

    public required PreferredLanguage Language { get; init; }

    /// <summary>Either <see cref="DryRunStatus.WouldSend"/> or <see cref="DryRunStatus.WouldSuppress"/>.</summary>
    public required DryRunStatus Status { get; init; }

    /// <summary>The rendered subject, when the letter would have been sent.</summary>
    public string? Subject { get; init; }

    /// <summary>The rendered body, when the letter would have been sent.</summary>
    public string? Body { get; init; }

    /// <summary>Why a live run would have held the letter back, when it would have.</summary>
    public string? SuppressionReason { get; init; }
}

/// <summary>
/// The outcome of a dry run.
/// </summary>
/// <remarks>
/// A dry run's counts are honest. `Sent` is zero because nothing was sent, and `Failed` is
/// zero because the transport was never called — not because anything failed.
/// </remarks>
public sealed record DryRunResult
{
    public required int RuleId { get; init; }

    public required int MatchedDrivers { get; init; }

    public required int Sent { get; init; }

    public required int Suppressed { get; init; }

    public required int Failed { get; init; }

    public required IReadOnlyList<DryRunLetter> Letters { get; init; }
}

/// <summary>
/// Runs a rule: matches the drivers, suppresses the letters inside their cool-down, renders the
/// rest in each driver's own language, and sends them.
/// </summary>
/// <remarks>
/// The decisions live in the pure services — <see cref="RuleEvaluator"/> and
/// <see cref="CoolDownGuard"/>. This class is the orchestration and the transaction, because a
/// transaction is the application's unit of work rather than the entity's.
///
/// The order of the writes matters. A letter is recorded as pending and saved **before** the
/// transport is called, so an attempt that crashes the process is still visible as a
/// started-but-not-completed attempt. The send time is set only when the transport confirms.
/// See ADR 0009.
/// </remarks>
public sealed class LetterDispatchService(
    FleetDbContext db,
    IClock clock,
    IMailer mailer,
    IDelayProvider delayProvider,
    ILogger<LetterDispatchService> logger)
{
    /// <summary>
    /// How many times a failed send is tried before the letter is recorded as failed.
    /// </summary>
    /// <remarks>
    /// Three attempts, with the delay between them doubling. The total wait is three seconds,
    /// which is inside the request's patience, and short enough that a transient outage recovers
    /// inside the same run.
    /// </remarks>
    public const int MaxAttempts = 3;

    /// <summary>The columns the letter log may be sorted on.</summary>
    /// <remarks>
    /// The log's own order is newest first, which is what a reader wants. The allow-list
    /// makes that order explicit rather than implicit, so a caller asking for
    /// <c>sortBy=sentAt</c> gets it and a caller asking for a column the log does not have
    /// gets a <c>422</c> naming it.
    /// </remarks>
    private static readonly SortMap<Letter> LetterSorts = new(
        new Dictionary<string, Expression<Func<Letter, object?>>>
        {
            ["createdAt"] = letter => letter.CreatedAtUtc,
            ["sentAt"] = letter => letter.SentAtUtc,
            ["status"] = letter => letter.Status,
            ["id"] = letter => letter.Id
        });

    /// <summary>The names the letter log may be sorted on.</summary>
    public static IReadOnlyList<string> SortNames => LetterSorts.Names;

    /// <summary>The filters the letter log accepts.</summary>
    private static readonly FilterMap<Letter> LetterFilters = new(
        new Dictionary<string, FilterSpec<Letter>>
        {
            ["driverId"] = FilterSpec<Letter>.Of(
                "driverId",
                value => int.TryParse(value, out var parsed)
                    ? (Parsed: true, Value: parsed)
                    : (Parsed: false, Value: 0),
                driverId => letter => letter.DriverId == driverId),
            ["ruleId"] = FilterSpec<Letter>.Of(
                "ruleId",
                value => int.TryParse(value, out var parsed)
                    ? (Parsed: true, Value: parsed)
                    : (Parsed: false, Value: 0),
                ruleId => letter => letter.RuleId == ruleId),
            ["status"] = FilterSpec<Letter>.Of(
                "status",
                value => ParseStatus(value) is { } status
                    ? (Parsed: true, Value: status)
                    : (Parsed: false, Value: default(LetterStatus)),
                status => letter => letter.Status == status)
        });

    /// <summary>
    /// The outcome filter, read in the API's own spelling: lower case.
    /// </summary>
    /// <remarks>
    /// The set is closed. A value outside it cannot be read, and a filter that cannot be read
    /// is a <c>422</c> naming the filter — not a filter that silently matches nothing.
    /// </remarks>
    private static LetterStatus? ParseStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim().ToLowerInvariant() switch
        {
            "pending" => LetterStatus.Pending,
            "sending" => LetterStatus.Sending,
            "sent" => LetterStatus.Sent,
            "suppressed" => LetterStatus.Suppressed,
            "failed" => LetterStatus.Failed,
            _ => null
        };
    }

    /// <summary>
    /// Runs the rule and sends the letters it produces.
    /// </summary>
    /// <remarks>
    /// The rule is read in scope, so another company's rule is a <c>404</c> before anything else
    /// happens. The endpoint never sees it to reject it specially, which is why the body cannot
    /// reveal that the rule exists elsewhere.
    /// </remarks>
    public async Task<LetterRunResult> RunAsync(
        TenantScope scope,
        int ruleId,
        CancellationToken cancellationToken)
    {
        var prepared = await PrepareAsync(scope, ruleId, RunMode.Live, cancellationToken);

        var outcomes = new List<LetterOutcome>(prepared.Matches.Count);

        foreach (var match in prepared.Matches)
        {
            outcomes.Add(await DispatchOneAsync(scope, prepared.Rule, prepared.Template, match, cancellationToken));
        }

        var result = new LetterRunResult
        {
            RuleId = prepared.Rule.Id,
            Mode = RunMode.Live,
            MatchedDrivers = prepared.Matches.Count,
            Sent = outcomes.Count(outcome => outcome.Status == LetterStatus.Sent),
            Suppressed = outcomes.Count(outcome => outcome.Status == LetterStatus.Suppressed),
            Failed = outcomes.Count(outcome => outcome.Status == LetterStatus.Failed),
            Letters = outcomes
        };

        await CompleteTraceAsync(scope, prepared.RunId, result.MatchedDrivers, result.Sent, result.Suppressed, result.Failed, cancellationToken);

        // The identifiers and the counts are logged. The driver's name, the subject and the body
        // are not — a log is read over a shoulder.
        logger.LogInformation(
            "Ran letter rule {RuleId}: {MatchedDrivers} matched, {SentCount} sent, {SuppressedCount} suppressed, {FailedCount} failed",
            result.RuleId,
            result.MatchedDrivers,
            result.Sent,
            result.Suppressed,
            result.Failed);

        return result;
    }

    /// <summary>
    /// Runs the rule and reports what it would have done, without sending anything.
    /// </summary>
    /// <remarks>
    /// The dry run is **the same code path with a mode**. The evaluator, the cool-down guard and
    /// the renderer are called identically in both modes, so the preview cannot drift from the
    /// run it is previewing — and the preview is exactly what HR trusts.
    ///
    /// Three things do not happen here, and all three are the point:
    ///
    /// - The transport is **never reached**. Not disabled, not stubbed — the branch returns
    ///   before the send.
    /// - No <see cref="Letter"/> row is written. A letter row is a statement that a letter
    ///   existed, and a dry run produces no such letter.
    /// - The cool-down window does not move. The window opens only on a successful send, and a
    ///   dry run has no successful send. It *reads* the window and reports what it would have
    ///   suppressed.
    /// </remarks>
    public async Task<DryRunResult> DryRunAsync(
        TenantScope scope,
        int ruleId,
        CancellationToken cancellationToken)
    {
        var prepared = await PrepareAsync(scope, ruleId, RunMode.Dry, cancellationToken);

        var letters = new List<DryRunLetter>(prepared.Matches.Count);

        foreach (var match in prepared.Matches)
        {
            letters.Add(await PreviewOneAsync(scope, prepared.Rule, prepared.Template, match, cancellationToken));
        }

        var result = new DryRunResult
        {
            RuleId = prepared.Rule.Id,
            MatchedDrivers = prepared.Matches.Count,
            // Nothing was sent and nothing could fail, so both counts are zero — because they
            // are zero, not because anything went wrong.
            Sent = 0,
            Suppressed = letters.Count(letter => letter.Status == DryRunStatus.WouldSuppress),
            Failed = 0,
            Letters = letters
        };

        await CompleteTraceAsync(scope, prepared.RunId, result.MatchedDrivers, result.Sent, result.Suppressed, result.Failed, cancellationToken);

        logger.LogInformation(
            "Dry ran letter rule {RuleId}: {MatchedDrivers} matched, {WouldSend} would be sent, {WouldSuppress} would be suppressed",
            result.RuleId,
            result.MatchedDrivers,
            letters.Count(letter => letter.Status == DryRunStatus.WouldSend),
            result.Suppressed);

        return result;
    }

    /// <summary>
    /// Reads the rule, the template and the matches, and opens the trace.
    /// </summary>
    /// <remarks>
    /// The trace row is written **before** the work starts, so a run that crashes the process
    /// leaves a row with a start and no end. No transaction is held across the run: a run over
    /// fifty drivers may take a second or two, and a transaction held across that is a
    /// transaction held across a stall.
    /// </remarks>
    private async Task<PreparedRun> PrepareAsync(
        TenantScope scope,
        int ruleId,
        RunMode mode,
        CancellationToken cancellationToken)
    {
        var rule = await db.LetterRules
            .InScope(scope)
            .FirstOrDefaultAsync(candidate => candidate.Id == ruleId, cancellationToken);

        if (rule is null)
        {
            throw ApiException.NotFound("ruleId");
        }

        if (rule.Status != RuleStatus.Active)
        {
            throw new ApiException(
                StatusCodes.Status409Conflict,
                new ApiErrorResponse
                {
                    Errors =
                    [
                        new ApiError
                        {
                            Field = "status",
                            Code = ErrorCodes.Conflict,
                            Message = $"The rule is {rule.Status.ToString().ToLowerInvariant()} and cannot be run. Only an active rule sends letters."
                        }
                    ]
                });
        }

        var template = await db.LetterTemplates
            .InScope(scope)
            .FirstOrDefaultAsync(candidate => candidate.Id == rule.LetterTemplateId, cancellationToken);

        if (template is null)
        {
            throw new ApiException(
                StatusCodes.Status422UnprocessableEntity,
                new ApiErrorResponse
                {
                    Errors =
                    [
                        new ApiError
                        {
                            Field = "templateId",
                            Code = ErrorCodes.Invalid,
                            Message = "The template the rule points at does not exist in this company."
                        }
                    ]
                });
        }

        var drivers = await db.Drivers.InScope(scope).ToListAsync(cancellationToken);
        var trucks = await db.Trucks.InScope(scope).ToListAsync(cancellationToken);
        var documents = await db.TruckDocuments
            .InScope(scope)
            .Where(document => document.IsActive)
            .ToListAsync(cancellationToken);

        var matches = RuleEvaluator.Match(rule, drivers, trucks, documents, clock.DhakaToday);

        var runId = await StartTraceAsync(scope, rule.Id, mode, cancellationToken);

        return new PreparedRun
        {
            Rule = rule,
            Template = template,
            Matches = matches,
            RunId = runId
        };
    }

    /// <summary>
    /// Writes the trace row, at the start of the run.
    /// </summary>
    private async Task<int> StartTraceAsync(
        TenantScope scope,
        int ruleId,
        RunMode mode,
        CancellationToken cancellationToken)
    {
        var run = new RuleRun
        {
            ClientCompanyId = scope.ClientCompanyId,
            RuleId = ruleId,
            Mode = mode,
            StartedAtUtc = clock.UtcNow
        };

        db.RuleRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken);

        return run.Id;
    }

    /// <summary>
    /// Completes the trace row with the counts.
    /// </summary>
    private async Task CompleteTraceAsync(
        TenantScope scope,
        int runId,
        int matched,
        int sent,
        int suppressed,
        int failed,
        CancellationToken cancellationToken)
    {
        var run = await db.RuleRuns
            .InScope(scope)
            .FirstOrDefaultAsync(candidate => candidate.Id == runId, cancellationToken);

        if (run is null)
        {
            return;
        }

        run.CompletedAtUtc = clock.UtcNow;
        run.MatchedCount = matched;
        run.SentCount = sent;
        run.SuppressedCount = suppressed;
        run.FailedCount = failed;

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// What one matched driver would have got, had this been a live run.
    /// </summary>
    /// <remarks>
    /// The cool-down is read with the **same** arguments as a live run, so the same
    /// <see cref="CoolDownGuard"/> decision comes back and the same reason is reported. The
    /// difference is that nothing is written and nothing moves.
    /// </remarks>
    private async Task<DryRunLetter> PreviewOneAsync(
        TenantScope scope,
        LetterRule rule,
        Domain.Letters.LetterTemplate template,
        DriverMatch match,
        CancellationToken cancellationToken)
    {
        var language = match.Driver.PreferredLanguage;

        var lastSend = await LastSuccessfulSendAsync(scope, rule, match.Driver.Id, template.Id, language, cancellationToken);

        var decision = CoolDownGuard.Check(rule.CoolDownDays, lastSend, clock.UtcNow);

        if (!decision.MaySend)
        {
            return new DryRunLetter
            {
                DriverId = match.Driver.Id,
                DriverName = match.Driver.Name,
                TemplateId = template.Id,
                Language = language,
                Status = DryRunStatus.WouldSuppress,
                SuppressionReason = decision.SuppressionReason
            };
        }

        var rendered = LetterRenderer.Render(
            template,
            language,
            LetterPlaceholders.Known,
            LetterPlaceholders.ValuesFor(match.Driver, match.Truck, match.Document, language));

        return new DryRunLetter
        {
            DriverId = match.Driver.Id,
            DriverName = language == PreferredLanguage.Bn ? match.Driver.NameBn : match.Driver.Name,
            TemplateId = template.Id,
            Language = language,
            Status = DryRunStatus.WouldSend,
            Subject = rendered.Subject,
            Body = rendered.Body
        };
    }

    /// <summary>
    /// The letters of the caller's own company, newest first.
    /// </summary>
    /// <summary>
    /// The letters of the caller's own company, filtered and paged, newest first.
    /// </summary>
    /// <remarks>
    /// The scope is applied in the data-access layer, so a query that forgot it could not be
    /// written outside the scoped extension. The filters are applied on top of it and compose
    /// with AND.
    ///
    /// The ordering is newest first, then by id descending. A log that returned letters in
    /// insertion order would put today's letter last, which is the opposite of what a reader
    /// wants.
    /// </remarks>
    public async Task<LetterLogPage> ListAsync(
        TenantScope scope,
        LetterLogQuery query,
        CancellationToken cancellationToken)
    {
        var filters = new Dictionary<string, string?>
        {
            ["driverId"] = query.DriverId?.ToString(),
            ["ruleId"] = query.RuleId?.ToString(),
            ["status"] = query.Status?.ToString()
        };

        // The scope is applied in the data-access layer before the filter narrows the query,
        // so a filter can only ever subtract from what the scope allows.
        var letters = db.Letters
            .InScope(scope)
            .ApplyFilters(filters, LetterFilters);

        var request = new PageRequest
        {
            Page = query.Page,
            PageSize = query.PageSize,
            SortBy = query.SortBy,
            Direction = query.Direction
        };

        var paged = await letters.ToPageAsync(
            request,
            LetterSorts,
            letter => letter.Id,
            cancellationToken);

        return new LetterLogPage
        {
            Letters = paged.Items,
            Page = paged.Page,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages
        };
    }

    /// <summary>
    /// Handles one matched driver: the cool-down, then the render and the send.
    /// </summary>
    private async Task<LetterOutcome> DispatchOneAsync(
        TenantScope scope,
        LetterRule rule,
        Domain.Letters.LetterTemplate template,
        DriverMatch match,
        CancellationToken cancellationToken)
    {
        var language = match.Driver.PreferredLanguage;

        var lastSend = await LastSuccessfulSendAsync(scope, rule, match.Driver.Id, template.Id, language, cancellationToken);

        var decision = CoolDownGuard.Check(rule.CoolDownDays, lastSend, clock.UtcNow);

        if (!decision.MaySend)
        {
            return await RecordSuppressionAsync(scope, rule, template, match, decision, cancellationToken);
        }

        var rendered = LetterRenderer.Render(
            template,
            language,
            LetterPlaceholders.Known,
            LetterPlaceholders.ValuesFor(match.Driver, match.Truck, match.Document, language));

        var letter = new Letter
        {
            ClientCompanyId = scope.ClientCompanyId,
            DriverId = match.Driver.Id,
            RuleId = rule.Id,
            TemplateId = template.Id,
            Language = language,
            Subject = rendered.Subject,
            Body = rendered.Body,
            Status = LetterStatus.Pending,
            CreatedAtUtc = clock.UtcNow
        };

        db.Letters.Add(letter);
        await db.SaveChangesAsync(cancellationToken);

        var message = new MailMessage
        {
            LetterId = letter.Id,
            RecipientName = language == PreferredLanguage.Bn ? match.Driver.NameBn : match.Driver.Name,
            RecipientAddress = match.Driver.Phone,
            Subject = rendered.Subject,
            Body = rendered.Body,
            Language = language
        };

        var outcome = await SendWithRetriesAsync(letter, message, cancellationToken);

        return new LetterOutcome
        {
            LetterId = letter.Id,
            DriverId = match.Driver.Id,
            DriverName = message.RecipientName,
            TemplateId = template.Id,
            Language = language,
            Status = outcome.Status,
            SuppressionReason = outcome.SuppressionReason,
            SentAtUtc = outcome.SentAtUtc
        };
    }

    /// <summary>
    /// Records a letter that was due but inside its cool-down.
    /// </summary>
    /// <remarks>
    /// The letter is **recorded, not dropped**. A silent skip is indistinguishable from a bug,
    /// and HR asking "why did driver X not get the licence letter?" needs an answer — and the
    /// answer is a row.
    /// </remarks>
    private async Task<LetterOutcome> RecordSuppressionAsync(
        TenantScope scope,
        LetterRule rule,
        Domain.Letters.LetterTemplate template,
        DriverMatch match,
        CoolDownDecision decision,
        CancellationToken cancellationToken)
    {
        var letter = new Letter
        {
            ClientCompanyId = scope.ClientCompanyId,
            DriverId = match.Driver.Id,
            RuleId = rule.Id,
            TemplateId = template.Id,
            Language = match.Driver.PreferredLanguage,
            Subject = string.Empty,
            Body = string.Empty,
            Status = LetterStatus.Suppressed,
            SuppressionReason = decision.SuppressionReason,
            CreatedAtUtc = clock.UtcNow
        };

        db.Letters.Add(letter);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Suppressed letter {LetterId} for driver {DriverId}: the cool-down has not passed",
            letter.Id,
            match.Driver.Id);

        return new LetterOutcome
        {
            LetterId = letter.Id,
            DriverId = match.Driver.Id,
            DriverName = match.Driver.Name,
            TemplateId = template.Id,
            Language = match.Driver.PreferredLanguage,
            Status = LetterStatus.Suppressed,
            SuppressionReason = decision.SuppressionReason
        };
    }

    /// <summary>
    /// Sends the letter, retrying with backoff, and records each attempt.
    /// </summary>
    /// <remarks>
    /// Three properties of this loop matter.
    ///
    /// The attempt row is written **before** the transport is called, so an attempt that crashes
    /// the process is visible as a started-but-not-completed attempt.
    ///
    /// **No transaction is held** across the transport call or across the backoff. Each write is
    /// its own short transaction.
    ///
    /// The transport's **exception** is caught and recorded as a failed attempt. The transport is
    /// outside the application's control, and an exception from it is a failed send, not a
    /// crash.
    /// </remarks>
    private async Task<LetterOutcome> SendWithRetriesAsync(
        Letter letter,
        MailMessage message,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var row = new LetterDeliveryAttempt
            {
                LetterId = letter.Id,
                AttemptNumber = attempt,
                StartedAtUtc = clock.UtcNow,
                Outcome = DeliveryOutcome.InFlight
            };

            db.LetterDeliveryAttempts.Add(row);
            await db.SaveChangesAsync(cancellationToken);

            var result = await TrySendAsync(message, cancellationToken);

            row.CompletedAtUtc = clock.UtcNow;
            row.Outcome = result.Succeeded ? DeliveryOutcome.Succeeded : DeliveryOutcome.Failed;
            row.ErrorMessage = result.ErrorMessage;

            if (result.Succeeded)
            {
                // The send time is set here and nowhere else. The window opens only now.
                letter.Status = LetterStatus.Sent;
                letter.SentAtUtc = row.CompletedAtUtc;

                await db.SaveChangesAsync(cancellationToken);

                logger.LogInformation(
                    "Sent letter {LetterId} on attempt {AttemptNumber}",
                    letter.Id,
                    attempt);

                return new LetterOutcome
                {
                    LetterId = letter.Id,
                    DriverId = letter.DriverId,
                    DriverName = message.RecipientName,
                    TemplateId = letter.TemplateId,
                    Language = letter.Language,
                    Status = LetterStatus.Sent,
                    SentAtUtc = letter.SentAtUtc
                };
            }

            await db.SaveChangesAsync(cancellationToken);

            if (attempt < MaxAttempts)
            {
                // The backoff doubles: one second, then two.
                var backoff = TimeSpan.FromSeconds(Math.Pow(2, attempt - 1));
                await delayProvider.DelayAsync(backoff, cancellationToken);
            }
        }

        // Every attempt failed. The letter is recorded as failed, never left pending, and the
        // send time stays null — so the cool-down is untouched and the letter is still due.
        letter.Status = LetterStatus.Failed;
        await db.SaveChangesAsync(cancellationToken);

        logger.LogError(
            "Letter {LetterId} failed after {AttemptCount} attempts and is still due",
            letter.Id,
            MaxAttempts);

        return new LetterOutcome
        {
            LetterId = letter.Id,
            DriverId = letter.DriverId,
            DriverName = message.RecipientName,
            TemplateId = letter.TemplateId,
            Language = letter.Language,
            Status = LetterStatus.Failed
        };
    }

    /// <summary>
    /// Calls the transport, turning an exception into a failed attempt.
    /// </summary>
    private async Task<MailResult> TrySendAsync(MailMessage message, CancellationToken cancellationToken)
    {
        try
        {
            return await mailer.SendAsync(message, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The transport is outside the application's control. A transport that throws is a
            // failed send, not a crash — and the failure must not consume the cool-down.
            return MailResult.Failure(exception.Message);
        }
    }

    /// <summary>
    /// When the same letter was last sent successfully.
    /// </summary>
    /// <remarks>
    /// The query reads **only the successful sends**, over the filtered index on
    /// `(ClientCompanyId, DriverId, RuleId, TemplateId, Language)`. A failed letter is not sent,
    /// so it is invisible here, and the window it would have opened never opens.
    ///
    /// The filter is on the ordinal of <see cref="LetterStatus.Sent"/>, because the column holds
    /// an integer. See ADR 0009.
    /// </remarks>
    private async Task<DateTime?> LastSuccessfulSendAsync(
        TenantScope scope,
        LetterRule rule,
        int driverId,
        int templateId,
        PreferredLanguage language,
        CancellationToken cancellationToken) =>
        await db.Letters
            .InScope(scope)
            .Where(letter => letter.DriverId == driverId
                && letter.RuleId == rule.Id
                && letter.TemplateId == templateId
                && letter.Language == language
                && letter.Status == LetterStatus.Sent)
            .OrderByDescending(letter => letter.SentAtUtc)
            .Select(letter => letter.SentAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Everything a run needs, read once and shared by both modes.
    /// </summary>
    private sealed class PreparedRun
    {
        public required LetterRule Rule { get; init; }

        public required Domain.Letters.LetterTemplate Template { get; init; }

        public required IReadOnlyList<DriverMatch> Matches { get; init; }

        /// <summary>The trace row's id, so the run can be completed when it is done.</summary>
        public required int RunId { get; init; }
    }
}

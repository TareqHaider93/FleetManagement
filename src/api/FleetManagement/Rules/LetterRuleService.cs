using System.Text.Json;
using FleetManagement.Common;
using FleetManagement.Data;
using FleetManagement.Domain.Letters;
using FleetManagement.Domain.Rules;
using FleetManagement.Trips;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Rules;

/// <summary>
/// Creates, activates and reads the letter rules of the caller's own company.
/// </summary>
/// <remarks>
/// The service is where the transaction lives, because a transaction is the application's unit
/// of work rather than the entity's. Everything that decides *whether* a rule may exist is in
/// the pure <see cref="RuleValidator"/>; everything that decides *when* it exists is here.
/// </remarks>
public sealed class LetterRuleService(
    FleetDbContext db,
    IClock clock,
    IUniqueViolationDetector uniqueViolationDetector,
    ILogger<LetterRuleService> logger)
{
    /// <summary>
    /// Creates a draft rule, after checking that the rule may exist at all.
    /// </summary>
    /// <remarks>
    /// The rule is created as a draft, so a rule HR is still working on cannot chase every
    /// driver in the company. The name is trimmed and compared as trimmed, so "warn" and
    /// "warn " are the same name and cannot both exist.
    /// </remarks>
    public async Task<LetterRule> CreateAsync(
        TenantScope scope,
        string? name,
        string? triggerType,
        int thresholdDays,
        string? severity,
        int coolDownDays,
        string? conditionJson,
        int templateId,
        CancellationToken cancellationToken)
    {
        var template = await db.LetterTemplates
            .InScope(scope)
            .FirstOrDefaultAsync(candidate => candidate.Id == templateId, cancellationToken);

        var failure = RuleValidator.Validate(
            name,
            triggerType,
            thresholdDays,
            severity,
            coolDownDays,
            conditionJson,
            template);

        if (failure is not null)
        {
            throw new ApiException(
                StatusCodes.Status422UnprocessableEntity,
                new ApiErrorResponse
                {
                    Errors =
                    [
                        new ApiError
                        {
                            Field = failure.Field,
                            Code = ErrorCodes.Invalid,
                            Message = failure.Message
                        }
                    ]
                });
        }

        var trimmedName = name!.Trim();

        var taken = await db.LetterRules
            .InScope(scope)
            .AnyAsync(rule => rule.Name == trimmedName, cancellationToken);

        if (taken)
        {
            throw new ApiException(
                StatusCodes.Status409Conflict,
                new ApiErrorResponse
                {
                    Errors =
                    [
                        new ApiError
                        {
                            Field = "name",
                            Code = ErrorCodes.Conflict,
                            Message = "A rule with that name already exists in this company."
                        }
                    ]
                });
        }

        RuleValidator.TryParseTrigger(triggerType!, out var parsedTrigger);
        RuleValidator.TryParseSeverity(severity!, out var parsedSeverity);

        var rule = new LetterRule
        {
            ClientCompanyId = scope.ClientCompanyId,
            Name = trimmedName,
            TriggerType = parsedTrigger,
            ThresholdDays = thresholdDays,
            Severity = parsedSeverity,
            CoolDownDays = coolDownDays,
            ConditionJson = conditionJson ?? "{}",
            LetterTemplateId = templateId,
            Status = RuleStatus.Draft,
            CreatedAtUtc = clock.UtcNow
        };

        db.LetterRules.Add(rule);
        await db.SaveChangesAsync(cancellationToken);

        // The rule's condition object is never logged in full. It is policy rather than
        // personal data, but a driver id inside it is a personal datum, and the name is HR's
        // wording.
        logger.LogInformation(
            "Created letter rule {RuleId} for trigger {TriggerType}",
            rule.Id,
            rule.TriggerType);

        return rule;
    }

    /// <summary>
    /// Activates a draft rule and retires the previous active rule for the same trigger, in one
    /// transaction.
    /// </summary>
    /// <remarks>
    /// Two things are load-bearing here.
    ///
    /// The **re-validation**. The template can be edited between creation and activation, so a
    /// rule that pointed at a good template may now point at a broken one. A rule that would
    /// render an empty Bangla letter must not become active, so activation checks what creation
    /// checked.
    ///
    /// The **single transaction**. A half-done activation is not a state the system can be in:
    /// either the old rule is retired and the new one is active, or nothing changed.
    ///
    /// The filtered unique index is the safety net rather than the primary mechanism. The
    /// primary mechanism is the retire-then-activate order. The index catches the case where
    /// two activations arrive at the same instant and both retire before either activates: the
    /// second write violates the index, the transaction rolls back, and the caller gets a
    /// conflict rather than a second active rule.
    /// </remarks>
    public async Task<LetterRule> ActivateAsync(
        TenantScope scope,
        int ruleId,
        CancellationToken cancellationToken)
    {
        var rule = await db.LetterRules
            .InScope(scope)
            .FirstOrDefaultAsync(candidate => candidate.Id == ruleId, cancellationToken);

        if (rule is null)
        {
            throw ApiException.NotFound("ruleId");
        }

        if (rule.Status != RuleStatus.Draft)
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
                            Message = $"The rule is already {rule.Status.ToString().ToLowerInvariant()}."
                        }
                    ]
                });
        }

        var template = await db.LetterTemplates
            .InScope(scope)
            .FirstOrDefaultAsync(candidate => candidate.Id == rule.LetterTemplateId, cancellationToken);

        var failure = RuleValidator.Validate(
            rule.Name,
            rule.TriggerType.ToString(),
            rule.ThresholdDays,
            rule.Severity.ToString(),
            rule.CoolDownDays,
            rule.ConditionJson,
            template);

        if (failure is not null)
        {
            throw new ApiException(
                StatusCodes.Status422UnprocessableEntity,
                new ApiErrorResponse
                {
                    Errors =
                    [
                        new ApiError
                        {
                            Field = failure.Field,
                            Code = ErrorCodes.Invalid,
                            Message = failure.Message
                        }
                    ]
                });
        }

        var now = clock.UtcNow;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var previous = await db.LetterRules
            .InScope(scope)
            .FirstOrDefaultAsync(
                candidate => candidate.TriggerType == rule.TriggerType
                    && candidate.Status == RuleStatus.Active
                    && candidate.Id != rule.Id,
                cancellationToken);

        if (previous is not null)
        {
            previous.Status = RuleStatus.Retired;
            previous.RetiredAtUtc = now;
        }

        rule.Status = RuleStatus.Active;
        rule.ActivatedAtUtc = now;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (uniqueViolationDetector.IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);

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
                            Message = "Another rule for this trigger was activated first."
                        }
                    ]
                });
        }

        logger.LogInformation(
            "Activated letter rule {RuleId} for trigger {TriggerType}",
            rule.Id,
            rule.TriggerType);

        return rule;
    }

    /// <summary>The rules of the caller's own company, ordered by name.</summary>
    public async Task<IReadOnlyList<LetterRule>> ListAsync(
        TenantScope scope,
        CancellationToken cancellationToken) =>
        await db.LetterRules
            .InScope(scope)
            .OrderBy(rule => rule.Name)
            .ToListAsync(cancellationToken);

    /// <summary>
    /// One rule of the caller's own company, with the name of the template it points at.
    /// </summary>
    /// <remarks>
    /// The template is joined rather than fetched separately, because the list needs the name
    /// for every rule and one query is better than one per row.
    /// </remarks>
    public async Task<(LetterRule Rule, string TemplateName)?> GetAsync(
        TenantScope scope,
        int ruleId,
        CancellationToken cancellationToken)
    {
        var row = await db.LetterRules
            .InScope(scope)
            .Where(rule => rule.Id == ruleId)
            .Select(rule => new { Rule = rule, TemplateName = rule.LetterTemplateId })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        var templateName = await db.LetterTemplates
            .Where(template => template.Id == row.TemplateName)
            .Select(template => template.Name)
            .FirstOrDefaultAsync(cancellationToken);

        return (row.Rule, templateName ?? string.Empty);
    }

    /// <summary>
    /// The names of the templates the company's rules point at, keyed by template id.
    /// </summary>
    /// <remarks>
    /// The list shows the template's name for every rule, so the names are fetched in one query
    /// rather than one per rule.
    /// </remarks>
    public async Task<IReadOnlyDictionary<int, string>> TemplateNamesAsync(
        IEnumerable<int> templateIds,
        CancellationToken cancellationToken)
    {
        var ids = templateIds.Distinct().ToList();

        if (ids.Count == 0)
        {
            return new Dictionary<int, string>();
        }

        var rows = await db.LetterTemplates
            .Where(template => ids.Contains(template.Id))
            .Select(template => new { template.Id, template.Name })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(row => row.Id, row => row.Name);
    }

    /// <summary>Reads a stored condition object back as JSON, for the response.</summary>
    public static JsonElement ConditionOf(LetterRule rule)
    {
        try
        {
            using var document = JsonDocument.Parse(rule.ConditionJson);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            // A stored condition that will not parse cannot be written by the application, but a
            // hand-edited row could hold one. The rule is still readable without it.
            using var empty = JsonDocument.Parse("{}");
            return empty.RootElement.Clone();
        }
    }
}

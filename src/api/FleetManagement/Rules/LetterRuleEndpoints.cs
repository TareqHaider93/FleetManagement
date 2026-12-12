using System.Text.Json;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Rules;

/// <summary>
/// The letter rules of the caller's own company — HR's warning policy, held as data.
/// </summary>
/// <remarks>
/// The scope is applied in the data-access layer, so a rule of another company is a
/// <c>404</c> — the endpoint never sees it to reject it specially, which is why the body
/// cannot distinguish "not there" from "not yours".
///
/// The endpoints map routes and hold no business logic. The rules live in
/// <see cref="LetterRuleService"/>, and the field-level checks live in the pure
/// <see cref="RuleValidator"/>.
/// </remarks>
public static class LetterRuleEndpoints
{
    public static IEndpointRouteBuilder MapLetterRuleEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/letter-rules")
            .WithTags("Letter rules")
            .RequireAuthorization();

        group.MapPost("/", CreateRuleAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.HrOfficer))
            .WithName("CreateLetterRule")
            .WithSummary("Create a letter rule as a draft. The rule cannot fire until it is activated.")
            .Produces<LetterRuleResponse>(StatusCodes.Status201Created)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status409Conflict)
            .Produces<ApiErrorResponse>(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{ruleId:int}/activate", ActivateRuleAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.HrOfficer))
            .WithName("ActivateLetterRule")
            .WithSummary("Activate a draft rule. The previous active rule for the same trigger is retired in the same operation.")
            .Produces<LetterRuleResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status404NotFound)
            .Produces<ApiErrorResponse>(StatusCodes.Status409Conflict)
            .Produces<ApiErrorResponse>(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/", ListRulesAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.HrOfficer, Roles.OperationsDirector, Roles.FleetManager))
            .WithName("ListLetterRules")
            .WithSummary("The letter rules of the caller's own company.")
            .Produces<LetterRuleListResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden);

        group.MapGet("/{ruleId:int}", GetRuleAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.HrOfficer, Roles.OperationsDirector, Roles.FleetManager))
            .WithName("GetLetterRule")
            .WithSummary("One letter rule of the caller's own company.")
            .Produces<LetterRuleResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> CreateRuleAsync(
        LetterRuleRequest request,
        IScopeAccessor scopeAccessor,
        LetterRuleService service,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var rule = await service.CreateAsync(
            scope,
            request.Name,
            request.TriggerType,
            request.ThresholdDays,
            request.Severity,
            request.CoolDownDays,
            ConditionText(request.Condition),
            request.TemplateId,
            cancellationToken);

        var templateName = await TemplateNameAsync(service, scope, rule.LetterTemplateId, cancellationToken);

        return Results.Created($"/api/v1/letter-rules/{rule.Id}", ToResponse(rule, templateName));
    }

    private static async Task<IResult> ActivateRuleAsync(
        int ruleId,
        IScopeAccessor scopeAccessor,
        LetterRuleService service,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var rule = await service.ActivateAsync(scope, ruleId, cancellationToken);

        var templateName = await TemplateNameAsync(service, scope, rule.LetterTemplateId, cancellationToken);

        return Results.Ok(ToResponse(rule, templateName));
    }

    private static async Task<IResult> ListRulesAsync(
        int? page,
        int? pageSize,
        string? sortBy,
        string? direction,
        string? status,
        string? triggerType,
        HttpContext httpContext,
        IScopeAccessor scopeAccessor,
        LetterRuleService service,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        PageQuery.RefuseUnknownQuery(
            httpContext.Request.Query,
            ["page", "pageSize", "sortBy", "direction", "status", "triggerType"]);

        var request = PageQuery.Read(page, pageSize, sortBy, direction, LetterRuleService.SortNames);

        var filters = new Dictionary<string, string?>
        {
            ["status"] = status,
            ["triggerType"] = triggerType
        };

        var paged = await service.ListAsync(scope, request, filters, cancellationToken);

        var names = await service.TemplateNamesAsync(
            paged.Items.Select(rule => rule.LetterTemplateId),
            cancellationToken);

        var items = paged.Items
            .Select(rule => ToResponse(rule, names.GetValueOrDefault(rule.LetterTemplateId, string.Empty)))
            .ToList();

        return Results.Ok(LetterRuleListResponse.From(items, paged.Page, paged.PageSize, paged.TotalCount));
    }

    private static async Task<IResult> GetRuleAsync(
        int ruleId,
        IScopeAccessor scopeAccessor,
        LetterRuleService service,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var found = await service.GetAsync(scope, ruleId, cancellationToken);

        if (found is null)
        {
            return Results.NotFound(ApiErrors.NotFound("ruleId"));
        }

        return Results.Ok(ToResponse(found.Value.Rule, found.Value.TemplateName));
    }

    private static async Task<string> TemplateNameAsync(
        LetterRuleService service,
        TenantScope scope,
        int templateId,
        CancellationToken cancellationToken)
    {
        var names = await service.TemplateNamesAsync([templateId], cancellationToken);
        return names.GetValueOrDefault(templateId, string.Empty);
    }

    /// <summary>
    /// The condition object as text, so the validator can check its shape.
    /// </summary>
    /// <remarks>
    /// A request that omits the condition carries no condition at all, which matches on the
    /// trigger alone — the same as an empty object.
    /// </remarks>
    private static string ConditionText(JsonElement condition) =>
        condition.ValueKind == JsonValueKind.Undefined ? "{}" : condition.GetRawText();

    private static LetterRuleResponse ToResponse(LetterRule rule, string templateName) => new()
    {
        Id = rule.Id,
        Name = rule.Name,
        TriggerType = rule.TriggerType.ToString(),
        ThresholdDays = rule.ThresholdDays,
        Severity = rule.Severity.ToString(),
        CoolDownDays = rule.CoolDownDays,
        Condition = LetterRuleService.ConditionOf(rule),
        TemplateId = rule.LetterTemplateId,
        TemplateName = templateName,
        Status = StatusName(rule.Status),
        CreatedAtUtc = SystemClock.AsUtc(rule.CreatedAtUtc),
        ActivatedAtUtc = rule.ActivatedAtUtc,
        RetiredAtUtc = rule.RetiredAtUtc
    };

    /// <summary>
    /// The status as the API spells it: lower case, like the error codes.
    /// </summary>
    /// <remarks>
    /// The rule's names are spelled in lower case deliberately. The API's machine-readable
    /// vocabulary — the error codes — is lower case, so a client that branches on a code reads
    /// one convention throughout rather than two.
    /// </remarks>
    private static string StatusName(RuleStatus status) => status switch
    {
        RuleStatus.Draft => "draft",
        RuleStatus.Active => "active",
        RuleStatus.Retired => "retired",
        _ => status.ToString().ToLowerInvariant()
    };
}

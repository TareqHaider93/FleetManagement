using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Domain.Letters;

namespace FleetManagement.Letters;

/// <summary>
/// Running a rule, and reading the letters a run produced.
/// </summary>
/// <remarks>
/// The scope is applied in the data-access layer, so a rule of another company is a
/// <c>404</c> — the endpoint never sees it to reject it specially, which is why the body cannot
/// distinguish "not there" from "not yours".
///
/// The endpoints map routes and hold no business logic. The decisions live in
/// <see cref="RuleEvaluator"/> and <see cref="CoolDownGuard"/>, and the writes live in
/// <see cref="LetterDispatchService"/>.
/// </remarks>
public static class LetterDispatchEndpoints
{
    public static IEndpointRouteBuilder MapLetterDispatchEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1")
            .WithTags("Letters")
            .RequireAuthorization();

        group.MapPost("/letter-rules/{ruleId:int}/run", RunRuleAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.HrOfficer))
            .WithName("RunLetterRule")
            .WithSummary("Run an active rule: match the drivers, suppress the letters inside their cool-down, and send the rest in each driver's own language.")
            .Produces<LetterRunResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status404NotFound)
            .Produces<ApiErrorResponse>(StatusCodes.Status409Conflict)
            .Produces<ApiErrorResponse>(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/letters", ListLettersAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.HrOfficer, Roles.OperationsDirector, Roles.FleetManager))
            .WithName("ListLetters")
            .WithSummary("The letters of the caller's own company — the ones sent, the ones suppressed and the ones that failed.")
            .Produces<LetterListResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden);

        return app;
    }

    private static async Task<IResult> RunRuleAsync(
        int ruleId,
        IScopeAccessor scopeAccessor,
        LetterDispatchService service,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var result = await service.RunAsync(scope, ruleId, cancellationToken);

        return Results.Ok(new LetterRunResponse
        {
            RuleId = result.RuleId,
            MatchedDrivers = result.MatchedDrivers,
            Sent = result.Sent,
            Suppressed = result.Suppressed,
            Failed = result.Failed,
            Letters = result.Letters
                .Select(letter => new LetterRunItemResponse
                {
                    Id = letter.LetterId,
                    DriverId = letter.DriverId,
                    DriverName = letter.DriverName,
                    TemplateId = letter.TemplateId,
                    Language = LanguageName(letter.Language),
                    Status = StatusName(letter.Status),
                    SuppressionReason = letter.SuppressionReason,
                    SentAtUtc = letter.SentAtUtc
                })
                .ToList()
        });
    }

    private static async Task<IResult> ListLettersAsync(
        IScopeAccessor scopeAccessor,
        LetterDispatchService service,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var letters = await service.ListAsync(scope, cancellationToken);

        return Results.Ok(new LetterListResponse
        {
            Letters = letters
                .Select(letter => new LetterResponse
                {
                    Id = letter.Id,
                    DriverId = letter.DriverId,
                    RuleId = letter.RuleId,
                    TemplateId = letter.TemplateId,
                    Language = LanguageName(letter.Language),
                    Status = StatusName(letter.Status),
                    SuppressionReason = letter.SuppressionReason,
                    SentAtUtc = letter.SentAtUtc,
                    CreatedAtUtc = letter.CreatedAtUtc
                })
                .ToList()
        });
    }

    /// <summary>
    /// The language as the API spells it: lower case, like the error codes.
    /// </summary>
    private static string LanguageName(Domain.Drivers.PreferredLanguage language) => language switch
    {
        Domain.Drivers.PreferredLanguage.En => "en",
        Domain.Drivers.PreferredLanguage.Bn => "bn",
        _ => language.ToString().ToLowerInvariant()
    };

    /// <summary>
    /// The status as the API spells it: lower case, like the error codes.
    /// </summary>
    /// <remarks>
    /// The rule's names are spelled in lower case deliberately, so a client that branches on a
    /// code reads one convention throughout rather than two.
    /// </remarks>
    private static string StatusName(LetterStatus status) => status switch
    {
        LetterStatus.Pending => "pending",
        LetterStatus.Sending => "sending",
        LetterStatus.Sent => "sent",
        LetterStatus.Suppressed => "suppressed",
        LetterStatus.Failed => "failed",
        _ => status.ToString().ToLowerInvariant()
    };
}

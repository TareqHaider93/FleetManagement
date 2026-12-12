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
    /// <summary>The largest page the log will return.</summary>
    public const int MaxPageSize = 100;

    public static IEndpointRouteBuilder MapLetterDispatchEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1")
            .WithTags("Letters")
            .RequireAuthorization();

        group.MapPost("/letter-rules/{ruleId:int}/run", RunRuleAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.HrOfficer))
            .WithName("RunLetterRule")
            .WithSummary("Run an active rule: match the drivers, suppress the letters inside their cool-down, and send the rest in each driver's own language. With `mode=dry` it renders the same letters and sends nothing.")
            .Produces<LetterRunResponse>(StatusCodes.Status200OK)
            .Produces<DryRunResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status404NotFound)
            .Produces<ApiErrorResponse>(StatusCodes.Status409Conflict)
            .Produces<ApiErrorResponse>(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/letters", ListLettersAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.HrOfficer, Roles.OperationsDirector, Roles.FleetManager))
            .WithName("ListLetters")
            .WithSummary("The letters of the caller's own company — the ones sent, the ones suppressed and the ones that failed. Filterable by driver, rule and outcome, and paged.")
            .Produces<LetterListResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status422UnprocessableEntity);

        return app;
    }

    private static async Task<IResult> RunRuleAsync(
        int ruleId,
        string? mode,
        IScopeAccessor scopeAccessor,
        LetterDispatchService service,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        // The mode is refused rather than guessed. A client that types "diry" has asked for
        // something that does not exist, and answering with a live run would send letters it did
        // not mean to send.
        if (!TryParseMode(mode, out var runMode))
        {
            throw new ApiException(
                StatusCodes.Status422UnprocessableEntity,
                new ApiErrorResponse
                {
                    Errors =
                    [
                        new ApiError
                        {
                            Field = "mode",
                            Code = ErrorCodes.Invalid,
                            Message = "The mode must be 'live' or 'dry'."
                        }
                    ]
                });
        }

        if (runMode == RunMode.Dry)
        {
            var dryRun = await service.DryRunAsync(scope, ruleId, cancellationToken);

            return Results.Ok(new DryRunResponse
            {
                RuleId = dryRun.RuleId,
                Mode = "dry",
                MatchedDrivers = dryRun.MatchedDrivers,
                Sent = dryRun.Sent,
                Suppressed = dryRun.Suppressed,
                Failed = dryRun.Failed,
                Letters = dryRun.Letters
                    .Select(letter => new DryRunLetterResponse
                    {
                        DriverId = letter.DriverId,
                        DriverName = letter.DriverName,
                        TemplateId = letter.TemplateId,
                        Language = LanguageName(letter.Language),
                        Status = DryRunStatusName(letter.Status),
                        Subject = letter.Subject,
                        Body = letter.Body,
                        SuppressionReason = letter.SuppressionReason
                    })
                    .ToList()
            });
        }

        var result = await service.RunAsync(scope, ruleId, cancellationToken);

        return Results.Ok(new LetterRunResponse
        {
            RuleId = result.RuleId,
            Mode = "live",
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
        int? driverId,
        int? ruleId,
        string? status,
        int? page,
        int? pageSize,
        IScopeAccessor scopeAccessor,
        LetterDispatchService service,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var (resolvedPage, resolvedPageSize) = ReadPaging(page, pageSize);

        var letterStatus = ReadStatus(status);

        var result = await service.ListAsync(
            scope,
            new LetterLogQuery
            {
                DriverId = driverId,
                RuleId = ruleId,
                Status = letterStatus,
                Page = resolvedPage,
                PageSize = resolvedPageSize
            },
            cancellationToken);

        return Results.Ok(new LetterListResponse
        {
            Letters = result.Letters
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
                .ToList(),
            Page = result.Page,
            PageSize = result.PageSize,
            TotalCount = result.TotalCount
        });
    }

    /// <summary>
    /// The mode, read from the query string. An absent mode is a live run.
    /// </summary>
    /// <remarks>
    /// The set is closed. A value outside it is refused rather than coerced, because the
    /// dangerous direction is a typo answered with a live run.
    /// </remarks>
    private static bool TryParseMode(string? mode, out RunMode runMode)
    {
        if (string.IsNullOrWhiteSpace(mode))
        {
            runMode = RunMode.Live;
            return true;
        }

        switch (mode.Trim().ToLowerInvariant())
        {
            case "live":
                runMode = RunMode.Live;
                return true;

            case "dry":
                runMode = RunMode.Dry;
                return true;

            default:
                runMode = RunMode.Live;
                return false;
        }
    }

    /// <summary>
    /// The status filter, read in the API's own spelling: lower case.
    /// </summary>
    private static LetterStatus? ReadStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        var value = status.Trim().ToLowerInvariant();

        var resolved = value switch
        {
            "pending" => LetterStatus.Pending,
            "sending" => LetterStatus.Sending,
            "sent" => LetterStatus.Sent,
            "suppressed" => LetterStatus.Suppressed,
            "failed" => LetterStatus.Failed,
            _ => (LetterStatus?)null
        };

        if (resolved is null)
        {
            throw new ApiException(
                StatusCodes.Status422UnprocessableEntity,
                new ApiErrorResponse
                {
                    Errors =
                    [
                        new ApiError
                        {
                            Field = "status",
                            Code = ErrorCodes.Invalid,
                            Message = "The status must be one of 'pending', 'sending', 'sent', 'suppressed' or 'failed'."
                        }
                    ]
                });
        }

        return resolved;
    }

    /// <summary>
    /// The paging, checked rather than clamped.
    /// </summary>
    private static (int Page, int PageSize) ReadPaging(int? page, int? pageSize)
    {
        var resolvedPage = page ?? 1;
        var resolvedPageSize = pageSize ?? 20;

        if (resolvedPage < 1)
        {
            throw new ApiException(
                StatusCodes.Status422UnprocessableEntity,
                new ApiErrorResponse
                {
                    Errors =
                    [
                        new ApiError
                        {
                            Field = "page",
                            Code = ErrorCodes.Invalid,
                            Message = "The page starts at 1."
                        }
                    ]
                });
        }

        if (resolvedPageSize < 1 || resolvedPageSize > MaxPageSize)
        {
            throw new ApiException(
                StatusCodes.Status422UnprocessableEntity,
                new ApiErrorResponse
                {
                    Errors =
                    [
                        new ApiError
                        {
                            Field = "pageSize",
                            Code = ErrorCodes.Invalid,
                            Message = $"The page size is between 1 and {MaxPageSize}."
                        }
                    ]
                });
        }

        return (resolvedPage, resolvedPageSize);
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

    /// <summary>
    /// The dry run's status, in its own vocabulary.
    /// </summary>
    private static string DryRunStatusName(DryRunStatus status) => status switch
    {
        DryRunStatus.WouldSend => "wouldSend",
        DryRunStatus.WouldSuppress => "wouldSuppress",
        _ => status.ToString()
    };
}

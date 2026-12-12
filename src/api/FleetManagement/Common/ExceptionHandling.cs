using FleetManagement.Tenancy;
using FleetManagement.Trips;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Common;

/// <summary>
/// Turns every failure into the one error shape. A stack trace never reaches the client.
/// </summary>
public sealed class ApiExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ILogger<ApiExceptionHandler> _logger;
    private readonly IServiceScopeFactory _scopeFactory;

    public ApiExceptionHandler(
        IProblemDetailsService problemDetailsService,
        ILogger<ApiExceptionHandler> logger,
        IServiceScopeFactory scopeFactory)
    {
        _problemDetailsService = problemDetailsService;
        _logger = logger;
        _scopeFactory = scopeFactory;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, errorResponse) = Translate(exception, _scopeFactory);

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            // The exception is logged, but never its personal data: an authentication failure
            // message carries no password, and a database failure carries no driver name.
            _logger.LogError(
                exception,
                "Unhandled fault on {Method} {Path}",
                httpContext.Request.Method,
                httpContext.Request.Path);
        }
        else
        {
            _logger.LogWarning(
                "Request refused with {StatusCode} on {Method} {Path}: {Reason}",
                statusCode,
                httpContext.Request.Method,
                httpContext.Request.Path,
                errorResponse.Errors[0].Code);
        }

        httpContext.Response.StatusCode = statusCode;

        // The body is this API's own `{errors: [...]}` shape and has no `type`, `title` or
        // `status` in it. Advertising `application/problem+json` would make a generated client
        // look for fields the body does not carry.
        httpContext.Response.ContentType = "application/json";

        await httpContext.Response.WriteAsJsonAsync(
            errorResponse,
            cancellationToken: cancellationToken);

        return true;
    }

    /// <summary>
    /// Maps an exception to the contract. Every failure in the API comes through here, so the
    /// shape cannot drift between endpoints.
    /// </summary>
    /// <remarks>
    /// The unique-violation detector is resolved from the request's scope rather than injected,
    /// because the handler is a singleton and the detector is scoped. The scope is the
    /// request's, so the detector it resolves is the one configured for this request.
    /// </remarks>
    public static (int StatusCode, ApiErrorResponse ErrorResponse) Translate(
        Exception exception,
        IServiceScopeFactory? scopeFactory = null)
    {
        switch (exception)
        {
            case ApiException apiException:
                return (apiException.StatusCode, apiException.ErrorResponse);

            case ScopeNotFoundException:
                return (StatusCodes.Status401Unauthorized, ApiErrors.Unauthorized("The token is not valid."));

            case UnauthorizedAccessException:
                return (StatusCodes.Status401Unauthorized, ApiErrors.Unauthorized("The token is not valid."));

            case KeyNotFoundException:
                return (StatusCodes.Status404NotFound, ApiErrors.NotFound());

            case DbUpdateConcurrencyException:
                return (StatusCodes.Status409Conflict, Conflict("The record was changed by someone else."));

            case DbUpdateException:
                // A unique index violation is a conflict with the current state, and the
                // client can act on it: reload and try again. Every other database failure is
                // the server faulting — a deadlock, a lost connection — and answering it with
                // a conflict would send the operator after a phantom concurrency problem
                // while the real fault goes unreported. ADR 0011.
                return IsUniqueViolation(exception, scopeFactory)
                    ? (StatusCodes.Status409Conflict, Conflict("The record could not be saved."))
                    : (StatusCodes.Status500InternalServerError, ApiErrors.Internal());

            default:
                return (StatusCodes.Status500InternalServerError, ApiErrors.Internal());
        }
    }

    /// <summary>
    /// Whether the failure is a uniqueness violation, according to the provider's answer.
    /// </summary>
    /// <remarks>
    /// The detector is the seam that already answers this question for each provider: SQL
    /// Server's 2601 and 2627 in the application, SQLite's in the test project. The detection
    /// is not re-implemented by inspecting exception numbers inline, because those numbers are
    /// provider-specific and a check written against one provider's silently does nothing on
    /// another.
    /// </remarks>
    private static bool IsUniqueViolation(Exception exception, IServiceScopeFactory? scopeFactory)
    {
        if (scopeFactory is null)
        {
            return false;
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var detector = scope.ServiceProvider.GetService<IUniqueViolationDetector>();

            return detector is not null && detector.IsUniqueViolation(exception);
        }
        catch (ObjectDisposedException)
        {
            // The request is already gone, so there is no scope to resolve the detector from.
            // The failure is treated as a fault rather than a conflict, which is the safe
            // direction: the client is not told to retry something that will not succeed.
            return false;
        }
    }

    private static ApiErrorResponse Conflict(string message) => new()
    {
        Errors = [new ApiError { Field = "body", Code = ErrorCodes.Conflict, Message = message }]
    };
}

/// <summary>
/// Turns a model-binding failure into the contract, so a validation error names the field that
/// is wrong instead of saying "the request body is invalid".
/// </summary>
public static class ValidationProblemTranslator
{
    public static ApiErrorResponse Translate(ValidationProblemDetails problem)
    {
        var errors = new List<ApiError>();

        foreach (var (field, messages) in problem.Errors)
        {
            // The key is a dotted path such as "userName" or "address.city".
            var name = field.Length == 0 ? "body" : field;
            errors.Add(new ApiError
            {
                Field = name,
                Code = ErrorCodes.Required,
                Message = messages.Length > 0 ? messages[0] : $"The {name} is not valid."
            });
        }

        if (errors.Count == 0)
        {
            errors.Add(new ApiError
            {
                Field = "body",
                Code = ErrorCodes.Invalid,
                Message = "The request body is invalid."
            });
        }

        return new ApiErrorResponse { Errors = errors };
    }
}

/// <summary>
/// The options the invalid-model-state response uses, so a binding failure answers 422 with
/// the contract rather than the framework's default body.
/// </summary>
public static class ApiBehaviorOptionsSetup
{
    public static void UseApiErrorContract(Microsoft.AspNetCore.Mvc.ApiBehaviorOptions options)
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var problem = new ValidationProblemDetails(context.ModelState)
            {
                Status = StatusCodes.Status422UnprocessableEntity,
                Title = "The request is not valid."
            };

            var response = ValidationProblemTranslator.Translate(problem);

            return new Microsoft.AspNetCore.Mvc.ObjectResult(response)
            {
                StatusCode = StatusCodes.Status422UnprocessableEntity,
                ContentTypes = { "application/json" }
            };
        };
    }
}

/// <summary>
/// Writes the contract for a 401 and a 403, so those two answers are shaped like every other
/// failure rather than the framework's empty body.
/// </summary>
public sealed class ApiStatusCodeHandler
{
    private static readonly ApiErrorResponse Unauthorized =
        ApiErrors.Unauthorized("The token is missing or not valid.");

    private static readonly ApiErrorResponse Forbidden = ApiErrors.Forbidden();

    /// <summary>
    /// Writes the contract body for the status code the pipeline produced, when it is one of
    /// the two the framework raises on its own.
    /// </summary>
    public static Task WriteAsync(HttpContext context)
    {
        var response = context.Response;

        if (response.HasStarted)
        {
            return Task.CompletedTask;
        }

        if (response.StatusCode == StatusCodes.Status401Unauthorized)
        {
            response.ContentType = "application/json";
            return response.WriteAsJsonAsync(Unauthorized);
        }

        if (response.StatusCode == StatusCodes.Status403Forbidden)
        {
            response.ContentType = "application/json";
            return response.WriteAsJsonAsync(Forbidden);
        }

        return Task.CompletedTask;
    }
}

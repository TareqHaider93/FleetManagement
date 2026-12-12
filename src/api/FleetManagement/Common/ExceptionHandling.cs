using FleetManagement.Tenancy;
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

    public ApiExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<ApiExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, errorResponse) = Translate(exception);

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
        httpContext.Response.ContentType = "application/problem+json";

        await httpContext.Response.WriteAsJsonAsync(
            errorResponse,
            cancellationToken: cancellationToken);

        return true;
    }

    /// <summary>
    /// Maps an exception to the contract. Every failure in the API comes through here, so the
    /// shape cannot drift between endpoints.
    /// </summary>
    public static (int StatusCode, ApiErrorResponse ErrorResponse) Translate(Exception exception)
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
                return (StatusCodes.Status409Conflict, new ApiErrorResponse
                {
                    Errors = [new ApiError { Field = "body", Code = ErrorCodes.Conflict, Message = "The record was changed by someone else." }]
                });

            case DbUpdateException:
                return (StatusCodes.Status409Conflict, new ApiErrorResponse
                {
                    Errors = [new ApiError { Field = "body", Code = ErrorCodes.Conflict, Message = "The record could not be saved." }]
                });

            default:
                return (StatusCodes.Status500InternalServerError, ApiErrors.Internal());
        }
    }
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

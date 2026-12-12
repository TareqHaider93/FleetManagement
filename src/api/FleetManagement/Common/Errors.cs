namespace FleetManagement.Common;

/// <summary>
/// One failure, about one field. The field is what makes the error displayable on a phone
/// without the caller having to guess which input was wrong.
/// </summary>
public sealed record ApiError
{
    public required string Field { get; init; }

    public required string Code { get; init; }

    public required string Message { get; init; }
}

/// <summary>
/// The body every failure returns. One shape for the whole API.
/// </summary>
public sealed record ApiErrorResponse
{
    public required IReadOnlyList<ApiError> Errors { get; init; }
}

/// <summary>
/// The stable machine codes a client can branch on. The message is for a human; the code is
/// for a program.
/// </summary>
public static class ErrorCodes
{
    public const string Required = "required";
    public const string Invalid = "invalid";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not_found";
    public const string Conflict = "conflict";
    public const string Internal = "internal";
}

/// <summary>
/// Builds the error bodies, so every failure in the API is worded the same way.
/// </summary>
public static class ApiErrors
{
    /// <summary>The body for a record that does not exist — or that belongs to another company.</summary>
    /// <remarks>
    /// The wording deliberately does not say whose record it was or that it exists elsewhere.
    /// A caller must not be able to tell those two cases apart.
    /// </remarks>
    public static ApiErrorResponse NotFound(string field = "id") => new()
    {
        Errors = [new ApiError { Field = field, Code = ErrorCodes.NotFound, Message = "No such record." }]
    };

    public static ApiErrorResponse Unauthorized(string message = "The user name or password is not correct.") => new()
    {
        Errors = [new ApiError { Field = "userName", Code = ErrorCodes.Unauthorized, Message = message }]
    };

    public static ApiErrorResponse Forbidden(string message = "You do not have permission to do this.") => new()
    {
        Errors = [new ApiError { Field = "body", Code = ErrorCodes.Forbidden, Message = message }]
    };

    public static ApiErrorResponse Required(string field, string message) => new()
    {
        Errors = [new ApiError { Field = field, Code = ErrorCodes.Required, Message = message }]
    };

    public static ApiErrorResponse Invalid(string field, string message) => new()
    {
        Errors = [new ApiError { Field = field, Code = ErrorCodes.Invalid, Message = message }]
    };

    public static ApiErrorResponse Internal() => new()
    {
        Errors = [new ApiError { Field = "body", Code = ErrorCodes.Internal, Message = "The request could not be completed." }]
    };
}
/// <summary>
/// A refusal that carries the error contract to the endpoint, so a refusal is a value rather
/// than an exception that escapes to the client.
/// </summary>
public sealed class ApiException : Exception
{
    public ApiException(int statusCode, ApiErrorResponse errorResponse)
        : base(errorResponse.Errors.FirstOrDefault()?.Message ?? "The request could not be completed.")
    {
        StatusCode = statusCode;
        ErrorResponse = errorResponse;
    }

    public int StatusCode { get; }

    public ApiErrorResponse ErrorResponse { get; }

    public static ApiException NotFound(string field = "id") => new(StatusCodes.Status404NotFound, ApiErrors.NotFound(field));

    public static ApiException Forbidden(string message) => new(StatusCodes.Status403Forbidden, ApiErrors.Forbidden(message));

    public static ApiException Unauthorized(string message) => new(StatusCodes.Status401Unauthorized, ApiErrors.Unauthorized(message));

    /// <summary>
    /// A field or a query parameter that was wrong. The field is named, because the module's
    /// rule is that a validation error names the bad field.
    /// </summary>
    public static ApiException InvalidField(string field, string message)
        => new(StatusCodes.Status422UnprocessableEntity, ApiErrors.Invalid(field, message));

    /// <summary>A request that could not be read at all.</summary>
    public static ApiException BadRequest(string message)
        => new(StatusCodes.Status400BadRequest, ApiErrors.Invalid("body", message));
}

using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace FleetManagement.Api;

/// <summary>
/// Attaches the worked examples to the operations that have them.
/// </summary>
/// <remarks>
/// <para>
/// The filter is the seam Swashbuckle reads examples from. An operation's success response
/// carries the example for that operation; every error response carries the error contract,
/// because every failure in the API is shaped the same way and a consumer should not have to
/// guess what a 403 looks like.
/// </para>
/// <para>
/// An operation with no example is left alone rather than given a generated one. A schema
/// echo teaches a consumer the shape of a value without showing what a value looks like,
/// which is the thing an example is for.
/// </para>
/// </remarks>
public sealed class OpenApiOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var operationId = operation.OperationId;

        if (operationId is null)
        {
            return;
        }

        var success = OpenApiExamples.SuccessFor(operationId);

        foreach (var (statusCode, response) in operation.Responses)
        {
            if (!response.Content.TryGetValue("application/json", out var content))
            {
                continue;
            }

            if (success is not null && IsSuccess(statusCode))
            {
                content.Example = OpenApiAnyFactory.CreateFromJson(success);
            }
            else if (IsError(statusCode))
            {
                content.Example = OpenApiAnyFactory.CreateFromJson(OpenApiExamples.ErrorExample());
            }
        }
    }

    /// <summary>Whether the status code is a success.</summary>
    private static bool IsSuccess(string statusCode) => statusCode.StartsWith('2');

    /// <summary>Whether the status code is a failure.</summary>
    private static bool IsError(string statusCode) => statusCode.StartsWith('4');
}

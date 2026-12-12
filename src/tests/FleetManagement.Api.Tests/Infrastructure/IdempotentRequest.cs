using System.Net.Http.Json;

namespace FleetManagement.Api.Tests.Infrastructure;

/// <summary>
/// Builds a request that carries the <c>Idempotency-Key</c> header.
/// </summary>
/// <remarks>
/// <c>PostAsJsonAsync</c> has no overload that takes a header, so the header goes on the
/// request message instead. The key is the whole point of the mobile trip surface, so the
/// helper that sets it is in one place rather than repeated at every call.
/// </remarks>
public static class IdempotentRequest
{
    public const string HeaderName = "Idempotency-Key";

    /// <summary>A POST carrying a JSON body and an idempotency key.</summary>
    public static HttpRequestMessage PostJson(string path, object body, string? idempotencyKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body)
        };

        if (idempotencyKey is not null)
        {
            request.Headers.Add(HeaderName, idempotencyKey);
        }

        return request;
    }
}

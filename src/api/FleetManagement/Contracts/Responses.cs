using FleetManagement.Common;

namespace FleetManagement.Contracts;

/// <summary>The caller's own company.</summary>
public sealed class ClientCompanyResponse
{
    public required int Id { get; init; }

    public required string Name { get; init; }

    public required string NameBn { get; init; }
}

/// <summary>
/// What the health check answers with.
/// </summary>
/// <remarks>
/// The type is declared rather than left anonymous, so the document describes the health
/// check the way it describes every other operation.
/// </remarks>
public sealed class HealthResponse
{
    /// <summary>The state of the service.</summary>
    public required string Status { get; init; }
}

/// <summary>A user, as the API returns one. Never carries the password hash.</summary>
public sealed class UserResponse
{
    public required string Id { get; init; }

    public required string UserName { get; init; }

    public required string Role { get; init; }

    public required int ClientCompanyId { get; init; }

    public required string Language { get; init; }

    public required bool IsActive { get; init; }
}

/// <summary>A list of users, scoped to the caller's company.</summary>
/// <remarks>
/// The list shape is <see cref="PageResult{T}"/>, which every list in the API uses. There is
/// one shape in the system, so a client that has read one list has read them all.
/// </remarks>
public sealed class UserListResponse : PageResult<UserResponse>
{
    /// <summary>Builds a page of users.</summary>
    public static UserListResponse From(
        IReadOnlyList<UserResponse> items,
        int page,
        int pageSize,
        int totalCount) => new()
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = pageSize <= 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
}

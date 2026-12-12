namespace FleetManagement.Contracts;

/// <summary>The caller's own company.</summary>
public sealed class ClientCompanyResponse
{
    public required int Id { get; init; }

    public required string Name { get; init; }

    public required string NameBn { get; init; }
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
public sealed class UserListResponse
{
    public required IReadOnlyList<UserResponse> Items { get; init; }
}

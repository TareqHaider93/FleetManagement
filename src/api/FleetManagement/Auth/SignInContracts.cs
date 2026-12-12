namespace FleetManagement.Auth;

/// <summary>The sign-in request. Only the user name and the password are accepted.</summary>
public sealed class SignInRequest
{
    public string? UserName { get; init; }

    public string? Password { get; init; }
}

/// <summary>The issued token and what it carries.</summary>
public sealed class SignInResponse
{
    public required string Token { get; init; }

    public required string TokenType { get; init; }

    public required DateTime ExpiresAtUtc { get; init; }

    public required DateTime ExpiresAt { get; init; }

    public required string UserId { get; init; }

    public required int ClientCompanyId { get; init; }

    public required string Role { get; init; }
}

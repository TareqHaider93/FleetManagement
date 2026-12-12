using Xunit;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FleetManagement.Api.Tests.Infrastructure;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Domain.Tenancy;
using FleetManagement.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using FluentAssertions;

namespace FleetManagement.Api.Tests.Auth;

public class SignInEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string CompanyOne = "acme";
    private const string CompanyTwo = "blue";

    // AC1.1 — a registered user with the right password gets a token carrying the user id,
    // the client-company scope and the role.
    [Fact]
    public async Task valid_credentials_return_a_token_carrying_the_user_the_company_and_the_role()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync($"{CompanyOne}.manager", 1, Roles.FleetManager);

        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName = $"{CompanyOne}.manager",
            password = TestPassword.Value
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SignInResponse>();
        body.Should().NotBeNull();
        body!.Token.Should().NotBeNullOrWhiteSpace();
        body.TokenType.Should().Be("Bearer");
        body.ClientCompanyId.Should().Be(1);
        body.Role.Should().Be(Roles.FleetManager);
        body.UserId.Should().NotBeNullOrWhiteSpace();
    }

    // AC1.2 — a wrong password is rejected with 401 and no token is returned.
    [Fact]
    public async Task wrong_password_is_rejected_with_401_and_no_token()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync($"{CompanyOne}.manager", 1, Roles.FleetManager);

        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName = $"{CompanyOne}.manager",
            password = "TheWrongPassword1!"
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var raw = await response.Content.ReadAsStringAsync();
        raw.Should().NotContain("token");
        raw.Should().NotContain("eyJ");
    }

    // An unknown user and a wrong password must give the same answer, so the endpoint does
    // not reveal which user names exist.
    [Fact]
    public async Task unknown_user_gives_the_same_answer_as_a_wrong_password()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync($"{CompanyOne}.manager", 1, Roles.FleetManager);

        var client = factory.CreateClient();

        var wrongPassword = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName = $"{CompanyOne}.manager",
            password = "TheWrongPassword1!"
        });

        var unknownUser = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName = "nobody.at.all",
            password = TestPassword.Value
        });

        unknownUser.StatusCode.Should().Be(wrongPassword.StatusCode);

        var wrongBody = await wrongPassword.Content.ReadAsStringAsync();
        var unknownBody = await unknownUser.Content.ReadAsStringAsync();
        unknownBody.Should().Be(wrongBody);
    }

    // AC1.4 — the stored password is a hash, never plain text.
    [Fact]
    public async Task stored_password_is_a_hash_and_never_the_plain_text()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync($"{CompanyOne}.manager", 1, Roles.FleetManager);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        var user = await db.Users.FirstAsync(candidate => candidate.UserName == $"{CompanyOne}.manager");

        user.PasswordHash.Should().NotBeNullOrWhiteSpace();
        user.PasswordHash.Should().NotBe(TestPassword.Value);
        user.PasswordHash.Should().NotContain(TestPassword.Value);
        user.PasswordHash.Should().StartWith("AQ");
    }

    // An inactive user is refused even with the right password.
    [Fact]
    public async Task inactive_user_is_rejected_with_401()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");

        // Its own user name, because the fixture is shared by every test in the class and
        // deactivating another test's user would break that test.
        var userId = await factory.SeedUserAsync($"{CompanyOne}.inactive", 1, Roles.FleetManager);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
            var user = await db.Users.FirstAsync(candidate => candidate.Id == userId);
            user.IsActive = false;
            await db.SaveChangesAsync();
        }

        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName = $"{CompanyOne}.inactive",
            password = TestPassword.Value
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // A missing field is a 422 that names the field.
    [Fact]
    public async Task missing_password_is_rejected_with_422_naming_the_field()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync($"{CompanyOne}.manager", 1, Roles.FleetManager);

        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName = $"{CompanyOne}.manager"
        });

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        body.Should().NotBeNull();
        body!.Errors.Should().Contain(error => error.Field == "password");
        body.Errors[0].Code.Should().Be(ErrorCodes.Required);
    }

    // AC1.3 — a request with no token on a protected endpoint is rejected with 401.
    [Fact]
    public async Task request_without_a_token_is_rejected_with_401()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/users");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // AC1.3 — a malformed token is rejected with 401.
    [Fact]
    public async Task request_with_a_malformed_token_is_rejected_with_401()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Authorization", "Bearer not-a-real-token");

        var response = await client.GetAsync("/api/v1/users");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // AC1.5 — the role is checked on the server, not in the client.
    [Fact]
    public async Task a_driver_calling_another_roles_endpoint_is_refused_with_403()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync($"{CompanyOne}.driver1", 1, Roles.Driver);

        var token = await SignInAsync($"{CompanyOne}.driver1");

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");

        var response = await client.GetAsync("/api/v1/users");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // Every failure answers with the one error shape.
    [Fact]
    public async Task every_failure_answers_with_the_typed_error_shape()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName = "nobody.at.all",
            password = "Whatever1!"
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var raw = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(raw);

        document.RootElement.GetProperty("errors").EnumerateArray().Should().NotBeEmpty();

        var error = document.RootElement.GetProperty("errors")[0];
        error.TryGetProperty("field", out _).Should().BeTrue();
        error.TryGetProperty("code", out _).Should().BeTrue();
        error.TryGetProperty("message", out _).Should().BeTrue();

        // No stack trace ever reaches the client.
        raw.Should().NotContain("at FleetManagement");
        raw.Should().NotContain("Exception");
    }

    private async Task<string> SignInAsync(string userName)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName,
            password = TestPassword.Value
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SignInResponse>();
        return body!.Token;
    }
}

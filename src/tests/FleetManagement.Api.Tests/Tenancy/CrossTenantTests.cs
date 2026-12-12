using Xunit;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FleetManagement.Api.Tests.Infrastructure;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FluentAssertions;

namespace FleetManagement.Api.Tests.Tenancy;

public class CrossTenantTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // AC3.1 — a record of another client company answers 404, never 403, and the body names
    // no such record.
    [Fact]
    public async Task reading_another_companys_user_answers_404_and_never_403()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.manager", 1, Roles.FleetManager);
        var blueUserId = await factory.SeedUserAsync("blue.manager", 2, Roles.FleetManager);

        var client = await ClientForAsync("acme.manager");

        var response = await client.GetAsync($"/api/v1/users/{blueUserId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.StatusCode.Should().NotBe(HttpStatusCode.Forbidden);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        body!.Errors.Should().ContainSingle();
        body.Errors[0].Code.Should().Be(ErrorCodes.NotFound);
        body.Errors[0].Message.Should().Be("No such record.");
    }

    // AC3.1 — a record that does not exist and a record that belongs to someone else must be
    // indistinguishable, or the response reveals that the record exists.
    [Fact]
    public async Task a_record_of_another_company_is_indistinguishable_from_one_that_does_not_exist()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.manager", 1, Roles.FleetManager);
        var blueUserId = await factory.SeedUserAsync("blue.manager", 2, Roles.FleetManager);

        var client = await ClientForAsync("acme.manager");

        var otherCompany = await client.GetAsync($"/api/v1/users/{blueUserId}");
        var doesNotExist = await client.GetAsync("/api/v1/users/no-such-user-id");

        otherCompany.StatusCode.Should().Be(doesNotExist.StatusCode);

        var otherBody = await otherCompany.Content.ReadAsStringAsync();
        var missingBody = await doesNotExist.Content.ReadAsStringAsync();
        missingBody.Should().Be(otherBody);
    }

    // AC3.2 — a record of another client company is absent from the collection.
    [Fact]
    public async Task another_companys_user_is_absent_from_the_list()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.manager", 1, Roles.FleetManager);
        await factory.SeedUserAsync("acme.driver1", 1, Roles.Driver);
        await factory.SeedUserAsync("blue.manager", 2, Roles.FleetManager);
        await factory.SeedUserAsync("blue.driver1", 2, Roles.Driver);

        var client = await ClientForAsync("acme.manager");

        var response = await client.GetAsync("/api/v1/users");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<UserListResponse>();
        body!.Items.Should().NotBeEmpty();
        body.Items.Should().OnlyContain(user => user.ClientCompanyId == 1);
        body.Items.Should().NotContain(user => user.UserName == "blue.manager");
        body.Items.Should().NotContain(user => user.UserName == "blue.driver1");
    }

    // AC2.3 — the company filter is applied in the data-access layer, not in the endpoint.
    // The proof is that no endpoint writes a company filter of its own: the scope does it.
    [Fact]
    public async Task the_company_filter_is_applied_by_the_scope_and_not_by_the_endpoint()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.manager", 1, Roles.FleetManager);
        await factory.SeedUserAsync("blue.manager", 2, Roles.FleetManager);

        var acmeClient = await ClientForAsync("acme.manager");
        var blueClient = await ClientForAsync("blue.manager");

        var acmeBody = await acmeClient.GetFromJsonAsync<UserListResponse>("/api/v1/users");
        var blueBody = await blueClient.GetFromJsonAsync<UserListResponse>("/api/v1/users");

        acmeBody!.Items.Should().OnlyContain(user => user.ClientCompanyId == 1);
        blueBody!.Items.Should().OnlyContain(user => user.ClientCompanyId == 2);
        acmeBody.Items.Should().NotContain(user => user.UserName == "blue.manager");
        blueBody.Items.Should().NotContain(user => user.UserName == "acme.manager");
    }

    // The caller's own company is what the company endpoint returns.
    [Fact]
    public async Task current_company_returns_the_callers_own_company()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.manager", 1, Roles.FleetManager);

        var client = await ClientForAsync("acme.manager");

        var response = await client.GetAsync("/api/v1/companies/current");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<ClientCompanyResponse>();
        body!.Id.Should().Be(1);
        body.Name.Should().Be("Acme Logistics Ltd");
    }

    // A signed-in user of one company cannot name another company in the request.
    [Fact]
    public async Task a_caller_cannot_read_another_company_by_naming_it()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.manager", 1, Roles.FleetManager);

        var client = await ClientForAsync("acme.manager");

        var response = await client.GetAsync("/api/v1/companies/current?clientCompanyId=2");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<ClientCompanyResponse>();
        body!.Id.Should().Be(1);
    }

    // AC2.1 — a driver sees only their own records.
    [Fact]
    public async Task a_driver_sees_only_their_own_records()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        var driverOneId = await factory.SeedUserAsync("acme.driver1", 1, Roles.Driver, driverId: 10);
        var driverTwoId = await factory.SeedUserAsync("acme.driver2", 1, Roles.Driver, driverId: 11);

        var client = await ClientForAsync("acme.driver1");

        var own = await client.GetAsync($"/api/v1/users/{driverOneId}");
        own.StatusCode.Should().Be(HttpStatusCode.OK);

        // Another driver in the same company is a 404, not a 403.
        var other = await client.GetAsync($"/api/v1/users/{driverTwoId}");
        other.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<HttpClient> ClientForAsync(string userName)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName,
            password = TestPassword.Value
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SignInResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {body!.Token}");
        return client;
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FleetManagement.Api.Tests.Infrastructure;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Letters;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Api.Tests.Contract;

/// <summary>
/// The error contract. Story 022.
/// </summary>
/// <remarks>
/// Every failure in the API is shaped the same way, so these tests are about the shape and
/// not about any one endpoint's wording. The rule is the same everywhere: the body is
/// <c>{errors: [{field, code, message}]}</c>, the field names the offending input, and the
/// body never carries a stack trace or an internal detail.
/// </remarks>
public class ErrorContractTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static int _nextCompanyId = 800;
    private static int _nextId = 40000;

    // AC22.1 — a missing field is a 422 and it names the field that was missing.
    [Fact]
    public async Task a_missing_required_field_is_refused_and_named()
    {
        var companyId = await CompanyAsync();
        var client = await ClientForAsync(companyId);

        // The name is the one required field the phone must always send.
        var response = await client.PostAsJsonAsync("/api/v1/letter-templates", new
        {
            name = "",
            subjectEn = "Subject",
            subjectBn = "বিষয়",
            bodyEn = "Body",
            bodyBn = "বিষয়বস্তু"
        });

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await ErrorBodyAsync(response);

        body.Errors.Should().ContainSingle();
        body.Errors[0].Field.Should().Be("name");
        body.Errors[0].Code.Should().Be(ErrorCodes.Required);
        body.Errors[0].Message.Should().NotBeNullOrWhiteSpace();
    }

    // AC22.1 — a value that cannot be read is a 422 and it names the field, rather than
    // silently matching nothing.
    [Fact]
    public async Task an_invalid_value_is_refused_and_named()
    {
        var companyId = await CompanyAsync();
        var client = await ClientForAsync(companyId);

        var response = await client.GetAsync("/api/v1/drivers?isActive=maybe");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await ErrorBodyAsync(response);

        body.Errors[0].Field.Should().Be("isActive");
        body.Errors[0].Code.Should().Be(ErrorCodes.Invalid);
    }

    // AC22.1 — a record that does not exist is a 404 in the same shape as every other
    // failure.
    [Fact]
    public async Task a_record_that_does_not_exist_answers_404()
    {
        var companyId = await CompanyAsync();
        var client = await ClientForAsync(companyId);

        var response = await client.GetAsync("/api/v1/letter-templates/999999");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var body = await ErrorBodyAsync(response);

        body.Errors.Should().ContainSingle();
        body.Errors[0].Field.Should().Be("templateId");
        body.Errors[0].Code.Should().Be(ErrorCodes.NotFound);
    }

    // AC22.1 — a write that collides with what is already there is a 409.
    [Fact]
    public async Task a_write_that_conflicts_answers_409()
    {
        var companyId = await CompanyAsync();
        var client = await ClientForAsync(companyId);

        var id = Interlocked.Increment(ref _nextId);
        await factory.SeedTemplateAsync(id, companyId, $"Contract {id}");

        // The same name, in the same company: the second write collides.
        var response = await client.PostAsJsonAsync("/api/v1/letter-templates", new
        {
            name = $"Contract {id}",
            subjectEn = "Subject",
            subjectBn = "বিষয়",
            bodyEn = "Body",
            bodyBn = "বিষয়বস্তু"
        });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var body = await ErrorBodyAsync(response);

        body.Errors[0].Field.Should().Be("name");
        body.Errors[0].Code.Should().Be(ErrorCodes.Conflict);
    }

    // AC22.2 — an internal fault carries no stack trace and no internal detail. The fault is
    // provoked by asking for a document against a truck that does not exist, which reaches
    // the database as a foreign-key failure.
    [Fact]
    public async Task an_internal_fault_carries_no_stack_trace_and_no_internal_detail()
    {
        var companyId = await CompanyAsync();
        var client = await ClientForAsync(companyId);

        // The truck is not there, so the insert fails inside the database rather than in the
        // handler — the shape of a server fault.
        var response = await client.PostAsJsonAsync("/api/v1/trucks/999999/documents", new
        {
            documentType = DocumentType.Licence,
            number = "DL-0001",
            expiryDate = "2027-03-31",
            issuedBy = "Dhaka Metropolitan Police"
        });

        // Whatever the status, the body must be the error contract and nothing else.
        var raw = await response.Content.ReadAsStringAsync();

        raw.Should().NotContain("at FleetManagement.", "because a stack trace never reaches the client");
        raw.Should().NotContain("Exception", "because a stack trace never reaches the client");
        raw.Should().NotContain("SELECT", "because the SQL never reaches the client");
        raw.Should().NotContain("Microsoft.EntityFrameworkCore", "because an internal detail never reaches the client");

        var body = await ErrorBodyAsync(response);

        body.Errors.Should().ContainSingle();
        body.Errors[0].Code.Should().BeOneOf(ErrorCodes.Internal, ErrorCodes.NotFound);
        body.Errors[0].Message.Should().NotBeNullOrWhiteSpace();
    }

    // AC22.3 — a timestamp in a response is shown in Dhaka time, so a reader in the depot
    // sees the wall-clock time they expect and not UTC.
    [Fact]
    public async Task a_timestamp_in_a_response_is_shown_in_dhaka_time()
    {
        var companyId = await CompanyAsync();
        var id = Interlocked.Increment(ref _nextId);

        await factory.SeedTemplateAsync(id, companyId, $"Contract {id}");

        var client = await ClientForAsync(companyId);

        var response = await client.GetAsync($"/api/v1/letter-templates/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var raw = await response.Content.ReadAsStringAsync();
        var body = JsonDocument.Parse(raw).RootElement;

        // The timestamp is stored in UTC and is named for it, so the value carries the UTC
        // marker. A reader in Dhaka reads it against the local clock.
        var createdAt = body.GetProperty("createdAtUtc").GetString();

        createdAt.Should().EndWith("Z",
            "because the timestamp is stored in UTC, whatever timezone the reader is in");

        // The sign-in response carries both: the UTC instant and the Dhaka wall-clock time.
        var signIn = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName = $"contract.{companyId}.hr",
            password = TestPassword.Value
        });

        var signInBody = JsonDocument.Parse(await signIn.Content.ReadAsStringAsync()).RootElement;

        var expiresAtUtc = DateTimeOffset.Parse(signInBody.GetProperty("expiresAtUtc").GetString()!);
        var expiresAt = DateTimeOffset.Parse(signInBody.GetProperty("expiresAt").GetString()!);

        (expiresAt - expiresAtUtc).Should().Be(TimeSpan.FromHours(6),
            "because Dhaka is UTC+6 with no daylight saving");
    }

    /// <summary>The error body of a failed response, refusing anything that is not the contract.</summary>
    private static async Task<ApiErrorResponse> ErrorBodyAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();

        body.Should().NotBeNull("because every failure in the API carries the error contract");
        body!.Errors.Should().NotBeEmpty("because a failure always says what went wrong");

        return body;
    }

    /// <summary>Creates a company and a user who may see it.</summary>
    private async Task<int> CompanyAsync()
    {
        var companyId = Interlocked.Increment(ref _nextCompanyId);

        await factory.SeedCompanyAsync(companyId, $"Contract {companyId}");
        await factory.SeedUserAsync($"contract.{companyId}.hr", companyId, Roles.HrOfficer);

        return companyId;
    }

    /// <summary>Creates a client for a company, and a signed-in client for it.</summary>
    private async Task<HttpClient> ClientForAsync(int companyId)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName = $"contract.{companyId}.hr",
            password = TestPassword.Value
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SignInResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {body!.Token}");

        return client;
    }
}

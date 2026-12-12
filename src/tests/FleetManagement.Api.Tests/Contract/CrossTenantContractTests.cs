using System.Net;
using System.Net.Http.Json;
using FleetManagement.Api.Tests.Infrastructure;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Rules;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Api.Tests.Contract;

/// <summary>
/// The cross-tenant rule, checked on every endpoint that takes an identifier. Story 022.
/// </summary>
/// <remarks>
/// <para>
/// A record of another company is a <c>404</c>, never a <c>403</c>. A <c>403</c> would
/// confirm that the record exists, which is the one thing the tenant boundary must not
/// leak.
/// </para>
/// <para>
/// The rule lives in the data-access layer, so it holds everywhere by construction rather
/// than by remembering to check it in each handler. This test is the proof of that claim:
/// every endpoint that takes an identifier is asked about a record it may not see, and every
/// one of them answers <c>404</c>.
/// </para>
/// </remarks>
public class CrossTenantContractTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static int _nextCompanyId = 900;
    private static int _nextId = 50000;

    // The rule, on every endpoint that takes an identifier.
    [Fact]
    public async Task a_record_of_another_company_answers_404_on_every_endpoint()
    {
        var ourCompanyId = await CompanyAsync();
        var theirCompanyId = await CompanyAsync();

        // A record of the other company: a user, a truck with a document, a template, a rule
        // and a trip.
        var theirUserId = await factory.SeedUserAsync(
            $"crosstenant.{theirCompanyId}.hr", theirCompanyId, Roles.HrOfficer);

        var theirTruckId = await factory.SeedTruckAsync(
            Interlocked.Increment(ref _nextId), theirCompanyId, "THEIR-001");

        await factory.SeedDocumentAsync(
            theirTruckId, theirCompanyId, DocumentType.Licence, null, "THEIR-DOC-1");

        var theirDriverId = await factory.SeedDriverAsync(
            Interlocked.Increment(ref _nextId), theirCompanyId, "Their driver");

        var theirTemplateId = await factory.SeedTemplateAsync(
            Interlocked.Increment(ref _nextId), theirCompanyId, "Their template");

        var theirRuleId = await factory.SeedRuleAsync(
            Interlocked.Increment(ref _nextId),
            theirCompanyId,
            "Their rule",
            TriggerType.LicenceExpiring,
            theirTemplateId);

        var theirTripId = await factory.SeedTripAsync(
            Interlocked.Increment(ref _nextId), theirCompanyId, theirTruckId, theirDriverId, "their-key");

        // The mobile surface is for drivers and fleet managers, so the caller needs one of
        // those roles. The rule is about the tenant, not the role, so the role is satisfied
        // first and the tenant is then the only thing left to refuse.
        await factory.SeedUserAsync(
            $"crosstenant.{ourCompanyId}.manager", ourCompanyId, Roles.FleetManager);

        var client = await ClientForAsync(ourCompanyId, Roles.HrOfficer);

        var manager = await ClientForAsync(ourCompanyId, Roles.FleetManager);

        var cases = new (HttpClient Client, string Method, string Path, object? Body)[]
        {
            (client, "GET", $"/api/v1/users/{theirUserId}", null),
            (client, "GET", $"/api/v1/trucks/{theirTruckId}/documents", null),
            (client, "GET", $"/api/v1/letter-templates/{theirTemplateId}", null),
            (client, "PUT", $"/api/v1/letter-templates/{theirTemplateId}", new
            {
                name = "Hijacked",
                subjectEn = "Subject",
                subjectBn = "বিষয়",
                bodyEn = "Body",
                bodyBn = "বিষয়বস্তু"
            }),
            (client, "GET", $"/api/v1/letter-rules/{theirRuleId}", null),
            (client, "POST", $"/api/v1/letter-rules/{theirRuleId}/activate", null),
            (client, "GET", $"/api/v1/trips/{theirTripId}", null),
            (manager, "POST", $"/api/v1/mobile/v1/trips/{theirTripId}/start", null)
        };

        foreach (var (caller, method, path, body) in cases)
        {
            var request = new HttpRequestMessage(new HttpMethod(method), path);

            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }

            var response = await caller.SendAsync(request);

            response.StatusCode.Should().Be(
                HttpStatusCode.NotFound,
                "because {0} {1} is a record of another company, and a 403 would confirm it exists",
                method,
                path);

            // The body is the same shape as every other failure.
            var error = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();

            error.Should().NotBeNull("because every failure in the API carries the error contract");
            error!.Errors[0].Code.Should().Be(ErrorCodes.NotFound);
        }
    }

    // The other side of the rule: a list never shows another company's rows, and a record
    // that is not there and a record that is not yours look the same.
    [Fact]
    public async Task a_list_never_shows_another_companys_rows()
    {
        var ourCompanyId = await CompanyAsync();
        var theirCompanyId = await CompanyAsync();

        await factory.SeedTemplateAsync(
            Interlocked.Increment(ref _nextId), ourCompanyId, "Our template");
        await factory.SeedTemplateAsync(
            Interlocked.Increment(ref _nextId), theirCompanyId, "Their template");

        var client = await ClientForAsync(ourCompanyId);

        var response = await client.GetAsync("/api/v1/letter-templates?pageSize=100");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LetterTemplateListResponse>();

        body!.Items.Should().NotContain(template => template.Name == "Their template");
    }

    /// <summary>Creates a company and a user who may see it.</summary>
    private async Task<int> CompanyAsync()
    {
        var companyId = Interlocked.Increment(ref _nextCompanyId);

        await factory.SeedCompanyAsync(companyId, $"Contract {companyId}");
        await factory.SeedUserAsync($"crosstenant.{companyId}.hr", companyId, Roles.HrOfficer);

        return companyId;
    }

    /// <summary>Creates a client for a company, and a signed-in client for it.</summary>
    private async Task<HttpClient> ClientForAsync(int companyId, string role = Roles.HrOfficer)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName = $"crosstenant.{companyId}.{(role == Roles.FleetManager ? "manager" : "hr")}",
            password = TestPassword.Value
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SignInResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {body!.Token}");

        return client;
    }
}

using System.Net;
using System.Net.Http.Json;
using FleetManagement.Api.Tests.Infrastructure;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Domain.Fleet;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Api.Tests.Fleet;

/// <summary>
/// Recording a truck's documents. Story 004 — the record and its expiry date.
/// </summary>
/// <remarks>
/// The fixture is shared by every test in the class, so each test takes its own truck id
/// and its own truck. A shared truck would let one test's document show up in another's
/// answer.
/// </remarks>
public class RecordDocumentEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // Each test gets its own truck, so the documents of one test never reach another. The
    // counter is static because xUnit builds a new instance of this class per test, while
    // the fixture — and therefore the database — is shared.
    private static int _nextTruckId = 9100;

    // AC4.1 — a licence is stored against the truck and its expiry date is kept as a civil
    // date.
    [Fact]
    public async Task recording_a_licence_stores_it_against_the_truck_with_its_expiry_date()
    {
        var truckId = await SeedTruckAsync();
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        // The expiry date is today in Dhaka, so the licence is valid for the whole day.
        var today = factory.Clock.DhakaToday;

        var response = await client.PostAsJsonAsync(
            $"/api/v1/trucks/{truckId}/documents",
            new
            {
                documentType = (int)DocumentType.Licence,
                number = "DL-2026-0001",
                expiryDate = today.ToString("yyyy-MM-dd"),
                issuedBy = "Dhaka Metropolitan Police"
            });

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<TruckDocumentResponse>();
        body!.DocumentType.Should().Be(DocumentType.Licence);
        body.Number.Should().Be("DL-2026-0001");
        body.ExpiryDate.Should().Be(today);
        body.IsExpired.Should().BeFalse();
        body.IsNonExpiring.Should().BeFalse();
        body.IssuedBy.Should().Be("Dhaka Metropolitan Police");
    }

    // AC4.2 — a registration and an insurance are both stored against the same truck.
    [Fact]
    public async Task a_registration_and_an_insurance_are_both_stored_against_the_same_truck()
    {
        var truckId = await SeedTruckAsync();
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var registration = await client.PostAsJsonAsync(
            $"/api/v1/trucks/{truckId}/documents",
            new
            {
                documentType = (int)DocumentType.Registration,
                number = "REG-2026-0001",
                expiryDate = "2027-12-12",
                issuedBy = "BRTA"
            });

        var insurance = await client.PostAsJsonAsync(
            $"/api/v1/trucks/{truckId}/documents",
            new
            {
                documentType = (int)DocumentType.Insurance,
                number = "INS-2026-0001",
                expiryDate = "2027-06-12",
                issuedBy = "Sadabil Insurance"
            });

        registration.StatusCode.Should().Be(HttpStatusCode.Created);
        insurance.StatusCode.Should().Be(HttpStatusCode.Created);

        var list = await client.GetFromJsonAsync<TruckDocumentsResponse>(
            $"/api/v1/trucks/{truckId}/documents");

        list!.Documents.Should().HaveCount(2);
        list.Documents.Should().Contain(document => document.DocumentType == DocumentType.Registration);
        list.Documents.Should().Contain(document => document.DocumentType == DocumentType.Insurance);
    }

    // AC4.3 — a document with no expiry date is non-expiring, not expired.
    [Fact]
    public async Task a_document_with_no_expiry_date_is_stored_as_non_expiring()
    {
        var truckId = await SeedTruckAsync();
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.PostAsJsonAsync(
            $"/api/v1/trucks/{truckId}/documents",
            new
            {
                documentType = (int)DocumentType.Insurance,
                number = "INS-2026-0004",
                issuedBy = "Sadabil Insurance"
            });

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<TruckDocumentResponse>();
        body!.ExpiryDate.Should().BeNull();
        body.IsExpired.Should().BeFalse();
        body.IsNonExpiring.Should().BeTrue();
    }

    // AC4.4 — a missing required field answers 422 and names the field.
    [Fact]
    public async Task a_document_with_a_missing_number_answers_422_and_names_the_field()
    {
        var truckId = await SeedTruckAsync();
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.PostAsJsonAsync(
            $"/api/v1/trucks/{truckId}/documents",
            new
            {
                documentType = (int)DocumentType.Licence,
                number = "",
                expiryDate = "2026-12-12",
                issuedBy = "Dhaka Metropolitan Police"
            });

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        body!.Errors.Should().ContainSingle();
        body.Errors[0].Field.Should().Be("number");
        body.Errors[0].Code.Should().Be(ErrorCodes.Required);
    }

    // AC4.4 — the issuing authority is required too.
    [Fact]
    public async Task a_document_with_a_missing_issuing_authority_answers_422_and_names_the_field()
    {
        var truckId = await SeedTruckAsync();
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.PostAsJsonAsync(
            $"/api/v1/trucks/{truckId}/documents",
            new
            {
                documentType = (int)DocumentType.Licence,
                number = "DL-2026-0001",
                expiryDate = "2026-12-12",
                issuedBy = ""
            });

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        body!.Errors.Should().ContainSingle();
        body.Errors[0].Field.Should().Be("issuedBy");
    }

    // A replaced document is a new row, and the old one is deactivated rather than deleted,
    // so the history of a truck being out of date is never lost.
    [Fact]
    public async Task recording_a_new_document_of_the_same_type_deactivates_the_old_one()
    {
        var truckId = await SeedTruckAsync();
        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        await client.PostAsJsonAsync(
            $"/api/v1/trucks/{truckId}/documents",
            new
            {
                documentType = (int)DocumentType.Licence,
                number = "DL-2025-0001",
                expiryDate = "2025-12-12",
                issuedBy = "Dhaka Metropolitan Police"
            });

        await client.PostAsJsonAsync(
            $"/api/v1/trucks/{truckId}/documents",
            new
            {
                documentType = (int)DocumentType.Licence,
                number = "DL-2026-0001",
                expiryDate = "2026-12-12",
                issuedBy = "Dhaka Metropolitan Police"
            });

        var list = await client.GetFromJsonAsync<TruckDocumentsResponse>(
            $"/api/v1/trucks/{truckId}/documents");

        list!.Documents.Should().ContainSingle();
        list.Documents[0].Number.Should().Be("DL-2026-0001");
    }

    // Only the HR officer records a document.
    [Fact]
    public async Task a_fleet_manager_cannot_record_a_document()
    {
        var truckId = await SeedTruckAsync();
        var client = await ClientForAsync("acme.manager", Roles.FleetManager);

        var response = await client.PostAsJsonAsync(
            $"/api/v1/trucks/{truckId}/documents",
            new
            {
                documentType = (int)DocumentType.Licence,
                number = "DL-2026-0001",
                expiryDate = "2026-12-12",
                issuedBy = "Dhaka Metropolitan Police"
            });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // A truck of another company is a 404, not a 403.
    [Fact]
    public async Task recording_a_document_against_another_companys_truck_answers_404()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.hr", 1, Roles.HrOfficer);
        var blueTruckId = await factory.SeedTruckAsync(9201, 2, "DHA-21-BLUE");

        var client = await ClientForAsync("acme.hr", Roles.HrOfficer);

        var response = await client.PostAsJsonAsync(
            $"/api/v1/trucks/{blueTruckId}/documents",
            new
            {
                documentType = (int)DocumentType.Licence,
                number = "DL-2026-0001",
                expiryDate = "2026-12-12",
                issuedBy = "Dhaka Metropolitan Police"
            });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
    }

    private async Task<int> SeedTruckAsync()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync("acme.hr", 1, Roles.HrOfficer);
        await factory.SeedUserAsync("acme.manager", 1, Roles.FleetManager);

        var truckId = Interlocked.Increment(ref _nextTruckId);

        return await factory.SeedTruckAsync(truckId, 1, $"DHA-11-ACME-{truckId}");
    }

    private async Task<HttpClient> ClientForAsync(string userName, string role)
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

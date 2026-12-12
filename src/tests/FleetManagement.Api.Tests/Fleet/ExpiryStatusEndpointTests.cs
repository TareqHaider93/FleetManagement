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
/// The expiry status as the endpoint returns it. Story 005 — computed in Dhaka time.
/// </summary>
/// <remarks>
/// The fixture is shared by every test in the class, so each test takes its own truck id
/// and its own truck. A shared truck would let one test's document show up in another's
/// answer. The clock is shared too, so it is put back to the real time before each test —
/// a test that pins the clock must not leave it pinned for the next one.
/// </remarks>
public class ExpiryStatusEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    // Each test gets its own truck, so the documents of one test never reach another. The
    // counter is static because xUnit builds a new instance of this class per test, while
    // the fixture — and therefore the database — is shared.
    private static int _nextTruckId = 9300;

    public Task InitializeAsync()
    {
        factory.Clock.Reset();
        return Task.CompletedTask;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // AC5.1 — a document whose expiry date is today in Dhaka is valid for the whole day.
    [Fact]
    public async Task a_document_expiring_today_is_valid_for_the_whole_of_that_day()
    {
        var today = factory.Clock.DhakaToday;
        var truckId = await SeedTruckAsync();
        await factory.SeedDocumentAsync(truckId, 1, DocumentType.Licence, today);

        var client = await ClientForAsync();

        var body = await client.GetFromJsonAsync<TruckDocumentsResponse>(
            $"/api/v1/trucks/{truckId}/documents");

        body!.Documents.Should().ContainSingle();
        body.Documents[0].IsExpired.Should().BeFalse();
        body.Documents[0].ExpiryDate.Should().Be(today);
        body.ExpiredDocuments.Should().BeEmpty();
    }

    // AC5.2 — a document that expired yesterday is expired, and the response names it.
    [Fact]
    public async Task a_document_that_expired_yesterday_is_expired_and_the_response_names_it()
    {
        var yesterday = factory.Clock.DhakaToday.AddDays(-1);
        var truckId = await SeedTruckAsync();
        await factory.SeedDocumentAsync(truckId, 1, DocumentType.Licence, yesterday, "DL-2025-0001");

        var client = await ClientForAsync();

        var body = await client.GetFromJsonAsync<TruckDocumentsResponse>(
            $"/api/v1/trucks/{truckId}/documents");

        body!.Documents.Should().ContainSingle();
        body.Documents[0].IsExpired.Should().BeTrue();

        body.ExpiredDocuments.Should().ContainSingle();
        body.ExpiredDocuments[0].DocumentType.Should().Be(DocumentType.Licence);
        body.ExpiredDocuments[0].Number.Should().Be("DL-2025-0001");
        body.ExpiredDocuments[0].ExpiryDate.Should().Be(yesterday);
    }

    // AC5.4 — the response names which document expired, not just that something did.
    [Fact]
    public async Task the_response_names_each_expired_document()
    {
        var today = factory.Clock.DhakaToday;
        var truckId = await SeedTruckAsync();
        await factory.SeedDocumentAsync(truckId, 1, DocumentType.Licence, today.AddDays(-30), "DL-2025-0005");
        await factory.SeedDocumentAsync(truckId, 1, DocumentType.Registration, today.AddDays(400), "REG-2025-0005");
        await factory.SeedDocumentAsync(truckId, 1, DocumentType.Insurance, today.AddDays(-60), "INS-2025-0005");

        var client = await ClientForAsync();

        var body = await client.GetFromJsonAsync<TruckDocumentsResponse>(
            $"/api/v1/trucks/{truckId}/documents");

        body!.ExpiredDocuments.Should().HaveCount(2);
        body.ExpiredDocuments.Should().Contain(expired => expired.DocumentType == DocumentType.Licence && expired.Number == "DL-2025-0005");
        body.ExpiredDocuments.Should().Contain(expired => expired.DocumentType == DocumentType.Insurance && expired.Number == "INS-2025-0005");

        // The valid registration is still listed, and still valid.
        body.Documents.Should().HaveCount(3);
        body.Documents.Should().Contain(document => document.DocumentType == DocumentType.Registration && !document.IsExpired);
    }

    // AC5.3 — the comparison uses the server's Dhaka date, never UTC. The same document is
    // valid on one side of the Dhaka midnight and expired on the other.
    [Fact]
    public async Task the_same_document_is_valid_at_2359_and_expired_at_0001_the_next_dhaka_day()
    {
        // 23:59 in Dhaka is 17:59 UTC. The moment is a day before the real one, so it is
        // always in the past and the token minted against it is never "not yet valid".
        var beforeMidnightUtc = DateTime.UtcNow.AddDays(-1).Date.AddHours(17).AddMinutes(59);
        var expiryDate = DateOnly.FromDateTime(SystemClock.ToDhakaTime(beforeMidnightUtc));

        factory.Clock.SetUtcNow(beforeMidnightUtc);

        var truckId = await SeedTruckAsync();
        await factory.SeedDocumentAsync(truckId, 1, DocumentType.Licence, expiryDate);

        var client = await ClientForAsync();

        var beforeMidnight = await client.GetFromJsonAsync<TruckDocumentsResponse>(
            $"/api/v1/trucks/{truckId}/documents");

        beforeMidnight!.Documents[0].IsExpired.Should().BeFalse();
        beforeMidnight.TodayInDhaka.Should().Be(expiryDate);

        // 00:01 in Dhaka the next day. In UTC this is 18:01 the evening before.
        factory.Clock.SetUtcNow(beforeMidnightUtc.AddMinutes(2));
        var afterMidnight = await client.GetFromJsonAsync<TruckDocumentsResponse>(
            $"/api/v1/trucks/{truckId}/documents");

        afterMidnight!.Documents[0].IsExpired.Should().BeTrue();
        afterMidnight.TodayInDhaka.Should().Be(expiryDate.AddDays(1));
        afterMidnight.ExpiredDocuments.Should().ContainSingle();
    }

    // AC5.3 — the UTC date and the Dhaka date differ, and the Dhaka date is the one used.
    [Fact]
    public async Task the_dhaka_date_is_used_even_when_the_utc_date_differs()
    {
        // A moment whose UTC date and Dhaka date are different days. Dhaka is UTC+6, so
        // any UTC instant from 18:00 to 23:59 falls on the next day in Dhaka.
        //
        // The moment is always in the past. The bearer token is minted with its start time
        // from this clock, and the token handler checks that start time against the system
        // clock — a moment in the future would make the token not-yet-valid.
        var utcMoment = MomentWhoseDhakaDateDiffers();

        var dhakaDate = DateOnly.FromDateTime(SystemClock.ToDhakaTime(utcMoment));

        factory.Clock.SetUtcNow(utcMoment);

        var truckId = await SeedTruckAsync();
        await factory.SeedDocumentAsync(truckId, 1, DocumentType.Licence, dhakaDate);

        var client = await ClientForAsync();

        var body = await client.GetFromJsonAsync<TruckDocumentsResponse>(
            $"/api/v1/trucks/{truckId}/documents");

        body!.TodayInDhaka.Should().Be(dhakaDate);
        body.Documents[0].IsExpired.Should().BeFalse();
    }

    /// <summary>
    /// A UTC instant in the past whose UTC date and Dhaka date are different days — that is,
    /// an instant between 18:00 and 23:59 UTC.
    /// </summary>
    private static DateTime MomentWhoseDhakaDateDiffers()
    {
        // The day before the real day guarantees the moment is in the past.
        var candidate = DateTime.UtcNow.AddDays(-1).Date.AddHours(19).AddMinutes(30);

        candidate.Should().BeBefore(DateTime.UtcNow);
        return candidate;
    }

    // The response says which date it judged against, so a reader does not have to know the
    // server's timezone.
    [Fact]
    public async Task the_response_states_the_dhaka_date_it_judged_against()
    {
        var truckId = await SeedTruckAsync();
        var client = await ClientForAsync();

        var body = await client.GetFromJsonAsync<TruckDocumentsResponse>(
            $"/api/v1/trucks/{truckId}/documents");

        body!.TodayInDhaka.Should().Be(factory.Clock.DhakaToday);
        body.TruckId.Should().Be(truckId);
        body.PlateNumber.Should().Be($"DHA-11-ACME-{truckId}");
    }

    // A truck of another company is a 404, not a 403.
    [Fact]
    public async Task reading_another_companys_truck_documents_answers_404()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.manager", 1, Roles.FleetManager);
        await factory.SeedTruckAsync(9202, 2, "DHA-21-BLUE");

        var client = await ClientForAsync();

        var response = await client.GetAsync("/api/v1/trucks/9202/documents");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
    }

    // A driver sees no company's fleet.
    [Fact]
    public async Task a_driver_cannot_read_a_trucks_documents()
    {
        await SeedTruckAsync();
        await factory.SeedUserAsync("acme.driver1", 1, Roles.Driver);

        var client = await ClientForAsync("acme.driver1");

        var response = await client.GetAsync("/api/v1/trucks/9202/documents");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private async Task<int> SeedTruckAsync()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync("acme.manager", 1, Roles.FleetManager);

        var truckId = Interlocked.Increment(ref _nextTruckId);

        return await factory.SeedTruckAsync(truckId, 1, $"DHA-11-ACME-{truckId}");
    }

    private async Task<HttpClient> ClientForAsync(string userName = "acme.manager")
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

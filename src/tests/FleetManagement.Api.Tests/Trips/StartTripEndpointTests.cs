using System.Net;
using System.Net.Http.Json;
using FleetManagement.Api.Tests.Infrastructure;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Trips;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FleetManagement.Api.Tests.Trips;

/// <summary>
/// Starting a trip through the versioned mobile API. Story 009.
/// </summary>
public class StartTripEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static int _nextId = 9900;

    // AC9.1 — a driver with a valid token starts their own assigned trip.
    [Fact]
    public async Task a_driver_starts_their_own_assigned_trip()
    {
        var ids = await SeedAsync();
        var client = await ClientForAsync("acme.driver1");

        var response = await client.PostAsync($"/api/v1/mobile/v1/trips/{ids.TripId}/start", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<TripResponse>();

        body!.Status.Should().Be(TripStatus.Started);
        body.StartedAtUtc.Should().NotBeNull();
    }

    // AC9.2 — a truck whose documents have expired cannot start, and the refusal names the
    // expired document.
    [Fact]
    public async Task starting_with_an_expired_document_is_refused_and_names_it()
    {
        var today = factory.Clock.DhakaToday;
        var ids = await SeedAsync();

        await factory.SeedDocumentAsync(ids.TruckId, 1, DocumentType.Insurance, today.AddDays(-1), "INS-2025-0001");

        var client = await ClientForAsync("acme.driver1");

        var response = await client.PostAsync($"/api/v1/mobile/v1/trips/{ids.TripId}/start", null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();

        body!.Errors.Should().ContainSingle();
        body.Errors[0].Field.Should().Be("documents");
        body.Errors[0].Message.Should().Contain("Insurance");
        body.Errors[0].Message.Should().Contain("INS-2025-0001");
    }

    // The expiry check runs at the start, not only at the assignment. A document that
    // expired between the two stops the trip.
    [Fact]
    public async Task the_expiry_check_runs_at_the_start_not_only_at_the_assignment()
    {
        var today = factory.Clock.DhakaToday;
        var ids = await SeedAsync();

        // The licence expires tomorrow. The trip is assigned while the licence is valid.
        await factory.SeedDocumentAsync(ids.TruckId, 1, DocumentType.Licence, today.AddDays(1), "DL-2026-0001");

        var beforeExpiry = await StartTripAsync(ids.TripId);
        beforeExpiry.StatusCode.Should().Be(HttpStatusCode.OK);

        // A second trip on the same truck, assigned while the licence was still valid.
        var secondTripId = Interlocked.Increment(ref _nextId);
        await factory.SeedTripAsync(
            secondTripId,
            1,
            ids.TruckId,
            ids.DriverId,
            $"second-{secondTripId}");

        // The licence has now expired. The clock moves forward two days — one day would land
        // on the expiry date, and the expiry date itself is still valid for the whole of
        // that day. The caller signs in again, so the token is minted against the moved
        // clock and the test is about the expiry rule rather than the token's lifetime.
        factory.Clock.SetUtcNow(factory.Clock.UtcNow.AddDays(2));

        var afterExpiry = await StartTripAsync(secondTripId);

        afterExpiry.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var body = await afterExpiry.Content.ReadFromJsonAsync<ApiErrorResponse>();
        body!.Errors[0].Message.Should().Contain("Licence");

        factory.Clock.Reset();
    }

    // AC9.3 — a trip assigned to another driver answers 404, never 403.
    [Fact]
    public async Task starting_another_drivers_trip_answers_404()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync("acme.driver1", 1, Roles.Driver, driverId: 9801);
        await factory.SeedUserAsync("acme.driver2", 1, Roles.Driver, driverId: 9802);
        await factory.SeedDriverAsync(9801, 1, "Rahim Uddin");
        await factory.SeedDriverAsync(9802, 1, "Karim Mia");

        var truckId = Interlocked.Increment(ref _nextId);
        await factory.SeedTruckAsync(truckId, 1, $"DHA-11-ACME-{truckId}");

        // The trip belongs to driver 9802, and driver 9801 is the one calling.
        var tripId = Interlocked.Increment(ref _nextId);
        await factory.SeedTripAsync(tripId, 1, truckId, 9802, $"trip-{tripId}");

        var client = await ClientForAsync("acme.driver1");

        var response = await client.PostAsync($"/api/v1/mobile/v1/trips/{tripId}/start", null);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
    }

    // A trip that has already started cannot start again — the state does not allow it.
    [Fact]
    public async Task starting_a_trip_that_has_already_started_answers_409()
    {
        var ids = await SeedAsync();
        var client = await ClientForAsync("acme.driver1");

        var first = await client.PostAsync($"/api/v1/mobile/v1/trips/{ids.TripId}/start", null);
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        var second = await client.PostAsync($"/api/v1/mobile/v1/trips/{ids.TripId}/start", null);

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var body = await second.Content.ReadFromJsonAsync<ApiErrorResponse>();
        body!.Errors[0].Field.Should().Be("status");
    }

    // AC9.4 — the mobile surface is versioned under /api/v1/mobile/v1, and the version
    // appears in the OpenAPI document.
    [Fact]
    public void the_mobile_surface_is_versioned_and_the_version_is_in_the_openapi_document()
    {
        var document = BuildDocument();

        document.Paths.Keys.Should().Contain("/api/v1/mobile/v1/trips");
        document.Paths.Keys.Should().Contain("/api/v1/mobile/v1/trips/{tripId}/start");
    }

    /// <summary>
    /// The generated document. Swagger is switched off in the testing environment, so the
    /// document is read from the generator rather than fetched over HTTP.
    /// </summary>
    private Microsoft.OpenApi.Models.OpenApiDocument BuildDocument()
    {
        var provider = factory.Services.GetRequiredService<Swashbuckle.AspNetCore.SwaggerGen.SwaggerGenerator>();
        return provider.GetSwagger("v1", null, null);
    }

    // A trip of another company answers 404, never 403.
    [Fact]
    public async Task starting_another_companys_trip_answers_404()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.driver1", 1, Roles.Driver, driverId: 9803);
        await factory.SeedDriverAsync(9803, 1, "Rahim Uddin");

        var otherTruck = Interlocked.Increment(ref _nextId);
        await factory.SeedTruckAsync(otherTruck, 2, $"DHA-21-BLUE-{otherTruck}");

        var otherDriver = Interlocked.Increment(ref _nextId);
        await factory.SeedDriverAsync(otherDriver, 2, "Sabbir Ahmed");

        var tripId = Interlocked.Increment(ref _nextId);
        await factory.SeedTripAsync(tripId, 2, otherTruck, otherDriver, $"other-{tripId}");

        var client = await ClientForAsync("acme.driver1");

        var response = await client.PostAsync($"/api/v1/mobile/v1/trips/{tripId}/start", null);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    /// <summary>
    /// Signs in and starts a trip. The sign-in happens on every call, so a test that moved
    /// the clock gets a token minted against the moved clock.
    /// </summary>
    private async Task<HttpResponseMessage> StartTripAsync(int tripId)
    {
        var client = await ClientForAsync("acme.driver1");
        return await client.PostAsync($"/api/v1/mobile/v1/trips/{tripId}/start", null);
    }

    private async Task<(int TruckId, int DriverId, int TripId)> SeedAsync()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync("acme.driver1", 1, Roles.Driver, driverId: 9801);
        await factory.SeedDriverAsync(9801, 1, "Rahim Uddin");

        var truckId = Interlocked.Increment(ref _nextId);
        await factory.SeedTruckAsync(truckId, 1, $"DHA-11-ACME-{truckId}");

        var tripId = Interlocked.Increment(ref _nextId);
        await factory.SeedTripAsync(tripId, 1, truckId, 9801, $"trip-{tripId}");

        return (truckId, 9801, tripId);
    }

    private async Task<HttpClient> ClientForAsync(string userName = "acme.driver1")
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

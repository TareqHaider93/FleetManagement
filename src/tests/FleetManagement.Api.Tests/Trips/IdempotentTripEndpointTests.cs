using System.Net;
using System.Net.Http.Json;
using FleetManagement.Api.Tests.Infrastructure;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Data;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FleetManagement.Api.Tests.Trips;

/// <summary>
/// A retried trip creation. Story 008.
/// </summary>
/// <remarks>
/// The replay returns `200`, never a second `201`. The bodies are the same trip, so the
/// status code is the only thing that tells the phone which one it is looking at.
/// </remarks>
public class IdempotentTripEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static int _nextId = 9700;

    // AC8.1 — the same key sent again returns the original trip, not a second one.
    [Fact]
    public async Task the_same_key_sent_again_returns_the_original_trip()
    {
        var ids = await SeedAsync();
        var client = await ClientForAsync();

        var first = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            Body(ids),
            ids.Key));

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        var firstBody = await first.Content.ReadFromJsonAsync<TripResponse>();

        var second = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            Body(ids),
            ids.Key));

        // A replay is 200, not a second 201. The phone could not tell the two apart otherwise.
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        second.StatusCode.Should().NotBe(HttpStatusCode.Created);

        var secondBody = await second.Content.ReadFromJsonAsync<TripResponse>();

        secondBody!.Id.Should().Be(firstBody!.Id);
        secondBody.IdempotencyKey.Should().Be(ids.Key);

        (await CountTripsAsync(ids.Key)).Should().Be(1);
    }

    // AC8.2 — two requests with the same key, racing, leave exactly one trip. The uniqueness
    // lives in the database, so the index is what decides, not the application.
    [Fact]
    public async Task two_racing_requests_with_the_same_key_leave_exactly_one_trip()
    {
        var ids = await SeedAsync();
        var client = await ClientForAsync();

        // Both requests are sent before either is read, so the two inserts overlap.
        var first = client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            Body(ids),
            ids.Key));

        var second = client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            Body(ids),
            ids.Key));

        await Task.WhenAll(first, second);

        (await CountTripsAsync(ids.Key)).Should().Be(1);
    }

    // AC8.3 — a request with no idempotency key is rejected, and the refusal names the
    // missing header.
    [Fact]
    public async Task a_request_with_no_idempotency_key_is_a_422_that_names_the_header()
    {
        var ids = await SeedAsync();
        var client = await ClientForAsync();

        var response = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            Body(ids),
            null));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();

        body!.Errors.Should().ContainSingle();
        body.Errors[0].Field.Should().Be("Idempotency-Key");
    }

    // AC8.3 — a blank key is refused the same way. An empty key is not a key.
    [Fact]
    public async Task a_blank_idempotency_key_is_a_422_that_names_the_header()
    {
        var ids = await SeedAsync();
        var client = await ClientForAsync();

        var response = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            Body(ids),
            "   "));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();

        body!.Errors.Should().ContainSingle();
        body.Errors[0].Field.Should().Be("Idempotency-Key");
    }

    // A different key creates a distinct trip, even for the same truck and driver.
    [Fact]
    public async Task a_different_key_creates_a_second_distinct_trip()
    {
        var ids = await SeedAsync();
        var client = await ClientForAsync();

        var first = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            Body(ids),
            ids.Key));

        var second = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            Body(ids),
            $"{ids.Key}-second"));

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        second.StatusCode.Should().Be(HttpStatusCode.Created);

        var firstBody = await first.Content.ReadFromJsonAsync<TripResponse>();
        var secondBody = await second.Content.ReadFromJsonAsync<TripResponse>();

        secondBody!.Id.Should().NotBe(firstBody!.Id);
    }

    // The key is unique per company, so two companies may use the same key without
    // colliding.
    [Fact]
    public async Task two_companies_may_use_the_same_key()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.manager", 1, Roles.FleetManager);
        await factory.SeedUserAsync("blue.manager", 2, Roles.FleetManager);

        var acmeTruck = Interlocked.Increment(ref _nextId);
        await factory.SeedTruckAsync(acmeTruck, 1, $"DHA-11-ACME-{acmeTruck}");

        var blueTruck = Interlocked.Increment(ref _nextId);
        await factory.SeedTruckAsync(blueTruck, 2, $"DHA-21-BLUE-{blueTruck}");

        var acmeDriver = Interlocked.Increment(ref _nextId);
        await factory.SeedDriverAsync(acmeDriver, 1, "Rahim Uddin");

        var blueDriver = Interlocked.Increment(ref _nextId);
        await factory.SeedDriverAsync(blueDriver, 2, "Sabbir Ahmed");

        var sharedKey = $"shared-key-{acmeTruck}";

        var acmeClient = await ClientForAsync("acme.manager");
        var blueClient = await ClientForAsync("blue.manager");

        var acmeResponse = await acmeClient.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            new { truckId = acmeTruck, driverId = acmeDriver, origin = "Depot", destination = "Gazipur" },
            sharedKey));

        var blueResponse = await blueClient.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            new { truckId = blueTruck, driverId = blueDriver, origin = "Depot", destination = "Gazipur" },
            sharedKey));

        acmeResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        blueResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        var acmeBody = await acmeResponse.Content.ReadFromJsonAsync<TripResponse>();
        var blueBody = await blueResponse.Content.ReadFromJsonAsync<TripResponse>();

        // Two trips, not one. The key is unique per company, not globally.
        blueBody!.Id.Should().NotBe(acmeBody!.Id);
    }

    private async Task<int> CountTripsAsync(string key)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        return await db.Trips.CountAsync(trip => trip.IdempotencyKey == key);
    }

    private async Task<(int TruckId, int DriverId, string Key)> SeedAsync()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedUserAsync("acme.manager", 1, Roles.FleetManager);

        var truckId = Interlocked.Increment(ref _nextId);
        await factory.SeedTruckAsync(truckId, 1, $"DHA-11-ACME-{truckId}");

        var driverId = Interlocked.Increment(ref _nextId);
        await factory.SeedDriverAsync(driverId, 1, "Rahim Uddin");

        return (truckId, driverId, $"key-{truckId}");
    }

    private static object Body((int TruckId, int DriverId, string Key) ids) => new
    {
        truckId = ids.TruckId,
        driverId = ids.DriverId,
        origin = "Depot",
        destination = "Gazipur"
    };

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

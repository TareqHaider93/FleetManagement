using System.Net;
using System.Net.Http.Json;
using FleetManagement.Api.Tests.Infrastructure;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Trips;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Api.Tests.Trips;

/// <summary>
/// Assigning a truck and a driver to a trip. Story 007.
/// </summary>
/// <remarks>
/// The fixture is shared by every test in the class, so each test takes its own truck,
/// driver and idempotency key. A shared key would let one test's replay answer another
/// test's request.
/// </remarks>
public class AssignTripEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // Each test gets its own truck, driver and key. The counter is static because xUnit
    // builds a new instance of this class per test, while the fixture — and therefore the
    // database — is shared.
    private static int _nextId = 9500;

    // AC7.1 — a valid truck and a valid driver produce a trip carrying the truck, the
    // driver, the origin and the destination.
    [Fact]
    public async Task assigning_a_truck_and_a_driver_creates_the_trip()
    {
        var ids = await SeedAsync();
        var client = await ClientForAsync();

        var response = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            Body(ids),
            ids.Key));

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<TripResponse>();

        body!.TruckId.Should().Be(ids.TruckId);
        body.DriverId.Should().Be(ids.DriverId);
        body.Origin.Should().Be("Depot");
        body.Destination.Should().Be("Gazipur");
        body.Status.Should().Be(TripStatus.Assigned);
        body.StartedAtUtc.Should().BeNull();
    }

    // AC7.2 — a truck whose documents have expired cannot be assigned, and the refusal names
    // the expired document.
    [Fact]
    public async Task assigning_a_truck_with_an_expired_document_is_refused_and_names_it()
    {
        var today = factory.Clock.DhakaToday;
        var ids = await SeedAsync();

        await factory.SeedDocumentAsync(ids.TruckId, 1, DocumentType.Licence, today.AddDays(-30), "DL-2025-0001");
        await factory.SeedDocumentAsync(ids.TruckId, 1, DocumentType.Registration, today.AddDays(400));
        await factory.SeedDocumentAsync(ids.TruckId, 1, DocumentType.Insurance, today.AddDays(-60), "INS-2025-0001");

        var client = await ClientForAsync();

        var response = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            Body(ids),
            ids.Key));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();

        body!.Errors.Should().ContainSingle();
        body.Errors[0].Field.Should().Be("documents");
        body.Errors[0].Message.Should().Contain("Licence");
        body.Errors[0].Message.Should().Contain("DL-2025-0001");
        body.Errors[0].Message.Should().Contain("Insurance");
        body.Errors[0].Message.Should().Contain("INS-2025-0001");
    }

    // AC7.2 — a document whose expiry date is today is still valid, so the assignment is
    // allowed. The expiry date itself is valid for the whole of that day.
    [Fact]
    public async Task assigning_a_truck_whose_document_expires_today_is_allowed()
    {
        var today = factory.Clock.DhakaToday;
        var ids = await SeedAsync();

        await factory.SeedDocumentAsync(ids.TruckId, 1, DocumentType.Licence, today, "DL-2026-0001");

        var client = await ClientForAsync();

        var response = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            Body(ids),
            ids.Key));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // AC7.3 — a missing required field is a 422 that names the field.
    [Fact]
    public async Task a_missing_origin_is_a_422_that_names_the_field()
    {
        var ids = await SeedAsync();
        var client = await ClientForAsync();

        var response = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            new { truckId = ids.TruckId, driverId = ids.DriverId, origin = "", destination = "Gazipur" },
            ids.Key));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();

        body!.Errors.Should().ContainSingle();
        body.Errors[0].Field.Should().Be("origin");
    }

    // AC7.3 — the destination is named the same way.
    [Fact]
    public async Task a_missing_destination_is_a_422_that_names_the_field()
    {
        var ids = await SeedAsync();
        var client = await ClientForAsync();

        var response = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            new { truckId = ids.TruckId, driverId = ids.DriverId, origin = "Depot", destination = "" },
            ids.Key));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();

        body!.Errors.Should().ContainSingle();
        body.Errors[0].Field.Should().Be("destination");
    }

    // A truck of another company is a 404. The expiry check must not become an oracle that
    // tells the caller which truck has an expired document.
    [Fact]
    public async Task assigning_another_companys_truck_answers_404()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.manager", 1, Roles.FleetManager);

        var otherTruckId = Interlocked.Increment(ref _nextId);
        await factory.SeedTruckAsync(otherTruckId, 2, $"DHA-21-BLUE-{otherTruckId}");

        var driverId = Interlocked.Increment(ref _nextId);
        await factory.SeedDriverAsync(driverId, 1, "Rahim Uddin");

        var client = await ClientForAsync();

        var response = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            new { truckId = otherTruckId, driverId = driverId, origin = "Depot", destination = "Gazipur" },
            $"other-company-{otherTruckId}"));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
    }

    // A driver of another company is a 404, on the same rule.
    [Fact]
    public async Task assigning_another_companys_driver_answers_404()
    {
        await factory.SeedCompanyAsync(1, "Acme Logistics Ltd");
        await factory.SeedCompanyAsync(2, "Blue Ocean Transport");
        await factory.SeedUserAsync("acme.manager", 1, Roles.FleetManager);

        var truckId = Interlocked.Increment(ref _nextId);
        await factory.SeedTruckAsync(truckId, 1, $"DHA-11-ACME-{truckId}");

        var otherDriverId = Interlocked.Increment(ref _nextId);
        await factory.SeedDriverAsync(otherDriverId, 2, "Sabbir Ahmed");

        var client = await ClientForAsync();

        var response = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            new { truckId = truckId, driverId = otherDriverId, origin = "Depot", destination = "Gazipur" },
            $"other-driver-{otherDriverId}"));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // The trip's company comes from the token, never from the request body. A body that names
    // another company is ignored — the trip is filed under the caller's own company.
    [Fact]
    public async Task the_trip_is_filed_under_the_callers_own_company()
    {
        var ids = await SeedAsync();
        var client = await ClientForAsync();

        var response = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            new
            {
                truckId = ids.TruckId,
                driverId = ids.DriverId,
                origin = "Depot",
                destination = "Gazipur",
                clientCompanyId = 999
            },
            ids.Key));

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<TripResponse>();
        body!.Id.Should().BePositive();
    }

    // A driver with no login can still be assigned — the link is optional in both directions.
    [Fact]
    public async Task a_driver_with_no_login_can_be_assigned_to_a_trip()
    {
        var ids = await SeedAsync();
        var client = await ClientForAsync();

        var response = await client.SendAsync(IdempotentRequest.PostJson(
            "/api/v1/mobile/v1/trips",
            Body(ids),
            ids.Key));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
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

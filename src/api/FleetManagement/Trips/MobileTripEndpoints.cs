using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Data;
using FleetManagement.Domain.Trips;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Trips;

/// <summary>
/// The driver-facing surface, versioned separately from the public REST API.
/// </summary>
/// <remarks>
/// Decision O1: the mobile contract versions independently of the public surface, so the route
/// prefix is <c>/api/v1/mobile/v1</c>. The first segment is the public REST version and the
/// second is the mobile contract version; a change to the phone's contract never forces a
/// version bump on the HR endpoints, or the reverse.
/// </remarks>
public static class MobileTripEndpoints
{
    /// <summary>The name of the header that makes a retry harmless.</summary>
    public const string IdempotencyHeader = "Idempotency-Key";

    public static IEndpointRouteBuilder MapMobileTripEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/mobile/v1/trips")
            .WithTags("Mobile trips (v1)")
            .RequireAuthorization();

        group.MapPost("/", CreateAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.FleetManager, Roles.Driver, Roles.OperationsDirector))
            .WithName("CreateMobileTrip")
            .WithSummary("Assign a truck and a driver to a trip. Send an Idempotency-Key header so a retry is harmless.")
            .Produces<TripResponse>(StatusCodes.Status200OK)
            .Produces<TripResponse>(StatusCodes.Status201Created)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status404NotFound)
            .Produces<ApiErrorResponse>(StatusCodes.Status409Conflict)
            .Produces<ApiErrorResponse>(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{tripId:int}/start", StartAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.FleetManager, Roles.Driver, Roles.OperationsDirector))
            .WithName("StartMobileTrip")
            .WithSummary("Start a trip. Refused when the truck holds an expired document.")
            .Produces<TripResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status404NotFound)
            .Produces<ApiErrorResponse>(StatusCodes.Status409Conflict);

        return app;
    }

    private static async Task<IResult> CreateAsync(
        CreateTripRequest request,
        HttpContext httpContext,
        IScopeAccessor scopeAccessor,
        TripService tripService,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        // The key is required, not optional. A trip created without one cannot be retried
        // safely, and the phone will retry it — so the failure is loud and names the header.
        var idempotencyKey = httpContext.Request.Headers[IdempotencyHeader].ToString();

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return Results.UnprocessableEntity(
                ApiErrors.Required(IdempotencyHeader, $"The {IdempotencyHeader} header is required."));
        }

        if (string.IsNullOrWhiteSpace(request.Origin))
        {
            return Results.UnprocessableEntity(ApiErrors.Required("origin", "The origin is required."));
        }

        if (string.IsNullOrWhiteSpace(request.Destination))
        {
            return Results.UnprocessableEntity(ApiErrors.Required("destination", "The destination is required."));
        }

        var creation = await tripService.AssignAsync(
            scope,
            request.TruckId,
            request.DriverId,
            request.Origin.Trim(),
            request.Destination.Trim(),
            idempotencyKey.Trim(),
            cancellationToken);

        var response = ToResponse(creation.Trip);

        // The replay answers 200 and the first creation answers 201. The bodies are the same
        // trip, so without the status code the phone could not tell the two apart.
        return creation.IsNew
            ? Results.Created($"/api/v1/mobile/v1/trips/{creation.Trip.Id}", response)
            : Results.Ok(response);
    }

    private static async Task<IResult> StartAsync(
        int tripId,
        IScopeAccessor scopeAccessor,
        TripService tripService,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var trip = await tripService.StartAsync(scope, tripId, cancellationToken);

        return Results.Ok(ToResponse(trip));
    }

    private static TripResponse ToResponse(Trip trip) => new()
    {
        Id = trip.Id,
        TruckId = trip.TruckId,
        DriverId = trip.DriverId,
        Origin = trip.Origin,
        Destination = trip.Destination,
        Status = trip.Status,
        IdempotencyKey = trip.IdempotencyKey,
        CreatedAtUtc = SystemClock.AsUtc(trip.CreatedAtUtc),
        StartedAtUtc = trip.StartedAtUtc is { } started ? SystemClock.AsUtc(started) : null
    };
}

using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Data;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Trips;

/// <summary>
/// The public REST surface for trips and drivers.
/// </summary>
/// <remarks>
/// The trip list's paging and filtering arrive in unit 008; until then a trip is read by id.
/// </remarks>
public static class TripEndpoints
{
    public static IEndpointRouteBuilder MapTripEndpoints(this IEndpointRouteBuilder app)
    {
        var tripGroup = app.MapGroup("/api/v1/trips")
            .WithTags("Trips")
            .RequireAuthorization();

        tripGroup.MapGet("/{tripId:int}", GetTripAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.FleetManager, Roles.HrOfficer, Roles.OperationsDirector, Roles.Driver))
            .WithName("GetTrip")
            .WithSummary("One trip of the caller's own company. A driver may read only their own trips.")
            .Produces<TripResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status404NotFound);

        var driverGroup = app.MapGroup("/api/v1/drivers")
            .WithTags("Drivers")
            .RequireAuthorization();

        driverGroup.MapGet("/", ListDriversAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.FleetManager, Roles.HrOfficer, Roles.OperationsDirector))
            .WithName("ListDrivers")
            .WithSummary("The drivers of the caller's own company.")
            .Produces<DriverListResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden);

        return app;
    }

    private static async Task<IResult> GetTripAsync(
        int tripId,
        IScopeAccessor scopeAccessor,
        FleetDbContext db,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var query = db.Trips
            .InScope(scope)
            .Where(trip => trip.Id == tripId);

        // A driver may read only their own trips. The company filter still applies — this is
        // added on top of it, never instead of it.
        if (scope.IsDriver)
        {
            query = query.ForDriver(scope);
        }

        var trip = await query.FirstOrDefaultAsync(cancellationToken);

        if (trip is null)
        {
            return Results.NotFound(ApiErrors.NotFound("tripId"));
        }

        return Results.Ok(new TripResponse
        {
            Id = trip.Id,
            TruckId = trip.TruckId,
            DriverId = trip.DriverId,
            Origin = trip.Origin,
            Destination = trip.Destination,
            Status = trip.Status,
            IdempotencyKey = trip.IdempotencyKey,
            CreatedAtUtc = trip.CreatedAtUtc,
            StartedAtUtc = trip.StartedAtUtc
        });
    }

    private static async Task<IResult> ListDriversAsync(
        IScopeAccessor scopeAccessor,
        FleetDbContext db,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var drivers = await db.Drivers
            .InScope(scope)
            .OrderBy(driver => driver.Name)
            .ToListAsync(cancellationToken);

        var items = drivers
            .Select(driver => new DriverResponse
            {
                Id = driver.Id,
                Name = driver.Name,
                NameBn = driver.NameBn,
                Phone = driver.Phone,
                PreferredLanguage = driver.PreferredLanguage,
                TruckId = driver.TruckId,
                IsActive = driver.IsActive
            })
            .ToList();

        return Results.Ok(new DriverListResponse { Items = items });
    }
}

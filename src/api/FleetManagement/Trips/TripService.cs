using FleetManagement.Common;
using FleetManagement.Data;
using FleetManagement.Domain.Trips;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Trips;

/// <summary>
/// The result of creating a trip. Whether it was new is the whole answer, because the phone
/// tells a first submission and a replay differently.
/// </summary>
public sealed record TripCreation(Trip Trip, bool IsNew);

/// <summary>
/// Assigns and starts trips. The two operations live together because they share the rule that
/// matters: the truck's documents are judged against the server's Dhaka date before the truck
/// is allowed to move.
/// </summary>
public sealed class TripService(
    FleetDbContext db,
    IClock clock,
    IUniqueViolationDetector uniqueViolationDetector,
    ILogger<TripService> logger)
{
    /// <summary>
    /// Assigns a truck and a driver to a trip.
    /// </summary>
    /// <remarks>
    /// The company comes from the scope — the token — never from the request. The truck and
    /// the driver are looked up in scope, so another company's truck is a 404 before the
    /// expiry check runs: the check must not become an oracle that tells a caller which truck
    /// has an expired document.
    /// </remarks>
    public async Task<TripCreation> AssignAsync(
        TenantScope scope,
        int truckId,
        int driverId,
        string origin,
        string destination,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        var truck = await db.Trucks
            .InScope(scope)
            .FirstOrDefaultAsync(candidate => candidate.Id == truckId, cancellationToken);

        if (truck is null)
        {
            throw ApiException.NotFound("truckId");
        }

        var driver = await db.Drivers
            .InScope(scope)
            .FirstOrDefaultAsync(candidate => candidate.Id == driverId, cancellationToken);

        if (driver is null)
        {
            throw ApiException.NotFound("driverId");
        }

        if (!truck.IsActive)
        {
            throw new ApiException(
                StatusCodes.Status409Conflict,
                new ApiErrorResponse
                {
                    Errors =
                    [
                        new ApiError
                        {
                            Field = "truckId",
                            Code = ErrorCodes.Conflict,
                            Message = "The truck is not active."
                        }
                    ]
                });
        }

        if (!driver.IsActive)
        {
            throw new ApiException(
                StatusCodes.Status409Conflict,
                new ApiErrorResponse
                {
                    Errors =
                    [
                        new ApiError
                        {
                            Field = "driverId",
                            Code = ErrorCodes.Conflict,
                            Message = "The driver is not active."
                        }
                    ]
                });
        }

        await EnsureDocumentsAllowMovementAsync(truck.Id, cancellationToken);

        var trip = new Trip
        {
            ClientCompanyId = scope.ClientCompanyId,
            TruckId = truck.Id,
            DriverId = driver.Id,
            IdempotencyKey = idempotencyKey,
            Origin = origin,
            Destination = destination,
            Status = TripStatus.Assigned,
            CreatedAtUtc = clock.UtcNow
        };

        var creation = await InsertOrReplayAsync(scope, trip, cancellationToken);

        if (creation.IsNew)
        {
            // The trip's identifiers are logged; the driver's name and the route are personal
            // data and the key is the phone's, so none of them are.
            logger.LogInformation(
                "Assigned trip {TripId} to truck {TruckId}",
                creation.Trip.Id,
                creation.Trip.TruckId);
        }

        return creation;
    }

    /// <summary>
    /// Starts a trip, re-checking the truck's documents.
    /// </summary>
    /// <remarks>
    /// The check runs again here because a document can expire between the assignment and the
    /// moment the driver sets off. The start does not trust the assignment.
    /// </remarks>
    public async Task<Trip> StartAsync(
        TenantScope scope,
        int tripId,
        CancellationToken cancellationToken)
    {
        var trip = await LoadForStartAsync(scope, tripId, cancellationToken);

        if (trip is null)
        {
            throw ApiException.NotFound("tripId");
        }

        if (trip.Status != TripStatus.Assigned)
        {
            throw new ApiException(
                StatusCodes.Status409Conflict,
                new ApiErrorResponse
                {
                    Errors =
                    [
                        new ApiError
                        {
                            Field = "status",
                            Code = ErrorCodes.Conflict,
                            Message = $"The trip is already {trip.Status.ToString().ToLowerInvariant()}."
                        }
                    ]
                });
        }

        await EnsureDocumentsAllowMovementAsync(trip.TruckId, cancellationToken);

        trip.Status = TripStatus.Started;
        trip.StartedAtUtc = clock.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Started trip {TripId}", trip.Id);

        return trip;
    }

    /// <summary>
    /// Loads the trip the caller may start.
    /// </summary>
    /// <remarks>
    /// A driver may start only their own trip. The trip is loaded in scope and then narrowed
    /// to the caller when the caller is a driver, so another driver's trip is a 404 — not a
    /// 403, which would confirm that it exists.
    /// </remarks>
    private async Task<Trip?> LoadForStartAsync(
        TenantScope scope,
        int tripId,
        CancellationToken cancellationToken)
    {
        var query = db.Trips
            .InScope(scope)
            .Where(trip => trip.Id == tripId);

        if (scope.IsDriver)
        {
            query = query.ForDriver(scope);
        }

        return await query.FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Refuses when the truck holds an expired document.
    /// </summary>
    /// <remarks>
    /// The refusal is the one built in the fleet unit, so the assignment and the start cannot
    /// drift apart. The verdict is computed on read, against the injected Dhaka date — it is
    /// never cached, because a stored verdict drifts the moment the date changes.
    /// </remarks>
    private async Task EnsureDocumentsAllowMovementAsync(int truckId, CancellationToken cancellationToken)
    {
        var documents = await db.TruckDocuments
            .Where(document => document.TruckId == truckId && document.IsActive)
            .ToListAsync(cancellationToken);

        var expired = Fleet.ExpiryPolicy.ExpiredDocumentsOf(documents, clock.DhakaToday);

        if (expired.Count > 0)
        {
            throw Fleet.ExpiredDocumentException.Build(expired);
        }
    }

    /// <summary>
    /// Inserts the trip, and answers with the original trip when the key is already taken.
    /// </summary>
    /// <remarks>
    /// The order is insert-then-catch, not check-then-insert. The check-then-insert order has
    /// a race window between the two statements: two concurrent requests both see no trip,
    /// both insert, and two trips exist. The insert itself is the test, and the database
    /// decides.
    /// </remarks>
    private async Task<TripCreation> InsertOrReplayAsync(
        TenantScope scope,
        Trip trip,
        CancellationToken cancellationToken)
    {
        db.Trips.Add(trip);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new TripCreation(trip, IsNew: true);
        }
        catch (DbUpdateException exception) when (uniqueViolationDetector.IsUniqueViolation(exception))
        {
            // The context still holds the trip it tried to insert. It has to be detached,
            // because the context is scoped per request and the next write in this request
            // would try to insert it again.
            db.Entry(trip).State = EntityState.Detached;

            var original = await db.Trips
                .InScope(scope)
                .FirstAsync(
                    candidate => candidate.IdempotencyKey == trip.IdempotencyKey,
                    cancellationToken);

            return new TripCreation(original, IsNew: false);
        }
    }
}

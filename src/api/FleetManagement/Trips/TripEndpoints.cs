using System.Linq.Expressions;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Data;
using FleetManagement.Domain.Drivers;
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
    /// <summary>The columns the driver list may be sorted on.</summary>
    private static readonly SortMap<Driver> DriverSorts = new(
        new Dictionary<string, Expression<Func<Driver, object?>>>
        {
            ["name"] = driver => driver.Name,
            ["createdAt"] = driver => driver.CreatedAtUtc,
            ["id"] = driver => driver.Id
        });

    /// <summary>The filters the driver list accepts.</summary>
    private static readonly FilterMap<Driver> DriverFilters = new(
        new Dictionary<string, FilterSpec<Driver>>
        {
            ["isActive"] = FilterSpec<Driver>.Of(
                "isActive",
                value => bool.TryParse(value, out var parsed)
                    ? (Parsed: true, Value: parsed)
                    : (Parsed: false, Value: false),
                parsed => driver => driver.IsActive == parsed),
            ["language"] = FilterSpec<Driver>.Of(
                "language",
                value => ParseLanguage(value) is { } language
                    ? (Parsed: true, Value: language)
                    : (Parsed: false, Value: default(PreferredLanguage)),
                language => driver => driver.PreferredLanguage == language),
            ["truckId"] = FilterSpec<Driver>.Of(
                "truckId",
                value => int.TryParse(value, out var parsed)
                    ? (Parsed: true, Value: parsed)
                    : (Parsed: false, Value: 0),
                truckId => driver => driver.TruckId == truckId)
        });

    /// <summary>
    /// The language filter, read in the API's own spelling: lower case.
    /// </summary>
    /// <remarks>
    /// The set is closed. A value outside it cannot be read, and a filter that cannot be read
    /// is a <c>422</c> naming the filter — not a filter that silently matches nothing.
    /// </remarks>
    private static PreferredLanguage? ParseLanguage(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim().ToLowerInvariant() switch
        {
            "en" => PreferredLanguage.En,
            "bn" => PreferredLanguage.Bn,
            _ => null
        };
    }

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
            .WithSummary("The drivers of the caller's own company. Paged, sortable and filterable.")
            .Produces<DriverListResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status422UnprocessableEntity);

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
            CreatedAtUtc = SystemClock.AsUtc(trip.CreatedAtUtc),
            StartedAtUtc = trip.StartedAtUtc is { } started ? SystemClock.AsUtc(started) : null
        });
    }

    private static async Task<IResult> ListDriversAsync(
        IScopeAccessor scopeAccessor,
        FleetDbContext db,
        HttpContext httpContext,
        int? page,
        int? pageSize,
        string? sortBy,
        string? direction,
        string? isActive,
        string? language,
        string? truckId,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        PageQuery.RefuseUnknownQuery(
            httpContext.Request.Query,
            ["page", "pageSize", "sortBy", "direction", "isActive", "language", "truckId"]);

        var request = PageQuery.Read(page, pageSize, sortBy, direction, DriverSorts.Names);

        var filters = new Dictionary<string, string?>
        {
            ["isActive"] = isActive,
            ["language"] = language,
            ["truckId"] = truckId
        };

        // The scope is applied in the data-access layer, before the filter narrows the query,
        // so a filter can only ever subtract from what the scope allows.
        var query = db.Drivers
            .InScope(scope)
            .ApplyFilters(filters, DriverFilters);

        var paged = await query.ToPageAsync(
            request,
            DriverSorts,
            driver => driver.Id,
            cancellationToken);

        var items = paged.Items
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

        return Results.Ok(DriverListResponse.From(items, paged.Page, paged.PageSize, paged.TotalCount));
    }
}

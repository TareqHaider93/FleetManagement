using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Data;
using FleetManagement.Domain.Fleet;
using FleetManagement.Endpoints;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Fleet;

/// <summary>
/// The trucks of the caller's own company, and the documents they hold.
/// </summary>
/// <remarks>
/// The expiry status is computed on read, against the server's Dhaka date from the injected
/// clock. A truck of another company is 404 — the scope is applied in the data-access layer,
/// so the endpoint never sees it to reject it specially.
/// </remarks>
public static class FleetEndpoints
{
    public static IEndpointRouteBuilder MapFleetEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/trucks")
            .WithTags("Trucks")
            .RequireAuthorization();

        group.MapGet("/{truckId:int}/documents", ListDocumentsAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.FleetManager, Roles.HrOfficer, Roles.OperationsDirector))
            .WithName("ListTruckDocuments")
            .WithSummary("A truck's documents, each with its expiry status against the server's Dhaka date.")
            .Produces<TruckDocumentsResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status404NotFound);

        group.MapPost("/{truckId:int}/documents", RecordDocumentAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.HrOfficer))
            .WithName("RecordTruckDocument")
            .WithSummary("Record a licence, a registration or an insurance against a truck.")
            .Produces<TruckDocumentResponse>(StatusCodes.Status201Created)
            .Produces<ApiErrorResponse>(StatusCodes.Status400BadRequest)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status404NotFound)
            .Produces<ApiErrorResponse>(StatusCodes.Status422UnprocessableEntity);

        return app;
    }

    private static async Task<IResult> ListDocumentsAsync(
        int truckId,
        IScopeAccessor scopeAccessor,
        FleetDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        // The scope is applied in the data-access layer, so another company's truck is simply
        // not found. The endpoint never sees it to reject it specially, which is why the 404
        // body cannot distinguish "not there" from "not yours".
        var truck = await db.Trucks
            .InScope(scope)
            .FirstOrDefaultAsync(candidate => candidate.Id == truckId, cancellationToken);

        if (truck is null)
        {
            return Results.NotFound(ApiErrors.NotFound("truckId"));
        }

        var documents = await db.TruckDocuments
            .InScope(scope)
            .Where(document => document.TruckId == truck.Id && document.IsActive)
            .OrderBy(document => document.DocumentType)
            .ToListAsync(cancellationToken);

        var today = clock.DhakaToday;

        return Results.Ok(new TruckDocumentsResponse
        {
            TruckId = truck.Id,
            PlateNumber = truck.PlateNumber,
            TodayInDhaka = today,
            Documents = documents
                .Select(document =>
                {
                    var status = ExpiryPolicy.StatusOf(document, today);

                    return new TruckDocumentResponse
                    {
                        Id = document.Id,
                        DocumentType = document.DocumentType,
                        Number = document.Number,
                        ExpiryDate = status.ExpiryDate,
                        IsExpired = status.IsExpired,
                        IsNonExpiring = status.IsNonExpiring,
                        IssuedBy = document.IssuedBy
                    };
                })
                .ToList(),
            ExpiredDocuments = ExpiryPolicy.ExpiredDocumentsOf(documents, today)
                .Select(expired => new ExpiredDocumentResponse
                {
                    DocumentType = expired.DocumentType,
                    Number = expired.Number,
                    ExpiryDate = expired.ExpiryDate
                })
                .ToList()
        });
    }

    private static async Task<IResult> RecordDocumentAsync(
        int truckId,
        RecordDocumentRequest request,
        IScopeAccessor scopeAccessor,
        FleetDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var truck = await db.Trucks
            .InScope(scope)
            .FirstOrDefaultAsync(candidate => candidate.Id == truckId, cancellationToken);

        if (truck is null)
        {
            return Results.NotFound(ApiErrors.NotFound("truckId"));
        }

        if (string.IsNullOrWhiteSpace(request.Number))
        {
            return Results.UnprocessableEntity(ApiErrors.Required("number", "The document number is required."));
        }

        if (string.IsNullOrWhiteSpace(request.IssuedBy))
        {
            return Results.UnprocessableEntity(ApiErrors.Required("issuedBy", "The issuing authority is required."));
        }

        // One active document of each type per truck. The old one is deactivated, not deleted,
        // so the history of a truck being out of date is never lost.
        var superseded = await db.TruckDocuments
            .InScope(scope)
            .Where(document => document.TruckId == truck.Id
                && document.DocumentType == request.DocumentType
                && document.IsActive)
            .ToListAsync(cancellationToken);

        foreach (var document in superseded)
        {
            document.IsActive = false;
        }

        var stored = new TruckDocument
        {
            ClientCompanyId = truck.ClientCompanyId,
            TruckId = truck.Id,
            DocumentType = request.DocumentType,
            Number = request.Number.Trim(),
            ExpiryDate = request.ExpiryDate,
            IssuedBy = request.IssuedBy.Trim(),
            IsActive = true,
            CreatedAtUtc = clock.UtcNow
        };

        db.TruckDocuments.Add(stored);
        await db.SaveChangesAsync(cancellationToken);

        var status = ExpiryPolicy.StatusOf(stored, clock.DhakaToday);

        return Results.Created(
            $"/api/v1/trucks/{truck.Id}/documents/{stored.Id}",
            new TruckDocumentResponse
            {
                Id = stored.Id,
                DocumentType = stored.DocumentType,
                Number = stored.Number,
                ExpiryDate = stored.ExpiryDate,
                IsExpired = status.IsExpired,
                IsNonExpiring = status.IsNonExpiring,
                IssuedBy = stored.IssuedBy
            });
    }
}

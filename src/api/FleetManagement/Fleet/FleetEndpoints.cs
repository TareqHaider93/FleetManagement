using System.Linq.Expressions;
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
    /// <summary>The columns a truck's documents may be sorted on.</summary>
    private static readonly SortMap<TruckDocument> DocumentSorts = new(
        new Dictionary<string, Expression<Func<TruckDocument, object?>>>
        {
            ["documentType"] = document => document.DocumentType,
            ["expiryDate"] = document => document.ExpiryDate,
            ["id"] = document => document.Id
        });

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
        int? page,
        int? pageSize,
        string? sortBy,
        string? direction,
        string? documentType,
        string? isExpired,
        HttpContext httpContext,
        IScopeAccessor scopeAccessor,
        FleetDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        PageQuery.RefuseUnknownQuery(
            httpContext.Request.Query,
            ["page", "pageSize", "sortBy", "direction", "documentType", "isExpired"]);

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

        var today = clock.DhakaToday;

        var request = PageQuery.Read(page, pageSize, sortBy, direction, DocumentSorts.Names);

        var filters = new Dictionary<string, string?>
        {
            ["documentType"] = documentType,
            ["isExpired"] = isExpired
        };

        // The expiry filter is judged against the Dhaka date of this request, so the map is
        // built per request rather than held in a static field. The date is captured as a
        // constant, so the filter still runs in the database.
        var documentFilters = DocumentFilters(today);

        var query = db.TruckDocuments
            .InScope(scope)
            .Where(document => document.TruckId == truck.Id && document.IsActive)
            .ApplyFilters(filters, documentFilters);

        var paged = await query.ToPageAsync(
            request,
            DocumentSorts,
            document => document.Id,
            cancellationToken);

        var items = paged.Items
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
            .ToList();

        // The expired documents are named for every page, not only for the page that holds
        // them. A caller reading page three still needs to know which documents are out of
        // date — that is the reason they asked.
        var expired = await db.TruckDocuments
            .InScope(scope)
            .Where(document => document.TruckId == truck.Id && document.IsActive)
            .ToListAsync(cancellationToken);

        return Results.Ok(new TruckDocumentsResponse
        {
            Items = items,
            Page = paged.Page,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages,
            TruckId = truck.Id,
            PlateNumber = truck.PlateNumber,
            TodayInDhaka = today,
            ExpiredDocuments = ExpiryPolicy.ExpiredDocumentsOf(expired, today)
                .Select(expiredDocument => new ExpiredDocumentResponse
                {
                    DocumentType = expiredDocument.DocumentType,
                    Number = expiredDocument.Number,
                    ExpiryDate = expiredDocument.ExpiryDate
                })
                .ToList()
        });
    }

    /// <summary>
    /// The filters a truck's documents accept.
    /// </summary>
    /// <remarks>
    /// The map is built per request because the expiry filter is judged against the Dhaka date
    /// of that request. The date is captured into the expression as a constant, so the filter
    /// runs in the database rather than in memory.
    /// </remarks>
    private static FilterMap<TruckDocument> DocumentFilters(DateOnly today) => new(
        new Dictionary<string, FilterSpec<TruckDocument>>
        {
            ["documentType"] = FilterSpec<TruckDocument>.Of(
                "documentType",
                value => ParseDocumentType(value) is { } documentType
                    ? (Parsed: true, Value: documentType)
                    : (Parsed: false, Value: default(DocumentType)),
                parsed => document => document.DocumentType == parsed),
            ["isExpired"] = FilterSpec<TruckDocument>.Of(
                "isExpired",
                value => bool.TryParse(value, out var parsed)
                    ? (Parsed: true, Value: parsed)
                    : (Parsed: false, Value: false),
                isExpired => document => isExpired
                    ? document.ExpiryDate != null && document.ExpiryDate.Value < today
                    : document.ExpiryDate == null || document.ExpiryDate.Value >= today)
        });

    /// <summary>
    /// The document type, read in the API's own spelling: lower case.
    /// </summary>
    /// <remarks>
    /// The set is closed. A value outside it cannot be read, and a filter that cannot be read
    /// is a <c>422</c> naming the filter — not a filter that silently matches nothing.
    /// </remarks>
    private static DocumentType? ParseDocumentType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim().ToLowerInvariant() switch
        {
            "licence" or "license" => DocumentType.Licence,
            "registration" => DocumentType.Registration,
            "insurance" => DocumentType.Insurance,
            _ => null
        };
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

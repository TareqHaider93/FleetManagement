using System.Linq.Expressions;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Data;
using FleetManagement.Domain.Letters;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Letters;

/// <summary>
/// The letter templates of the caller's own company.
/// </summary>
/// <remarks>
/// The scope is applied in the data-access layer, so a template of another company is a
/// <c>404</c> — the endpoint never sees it to reject it specially, which is why the body
/// cannot distinguish "not there" from "not yours".
///
/// The text is stored exactly as it was written. Nothing in this path evaluates it.
/// </remarks>
public static class LetterTemplateEndpoints
{
    /// <summary>The columns the template list may be sorted on.</summary>
    private static readonly SortMap<LetterTemplate> TemplateSorts = new(
        new Dictionary<string, Expression<Func<LetterTemplate, object?>>>
        {
            ["name"] = template => template.Name,
            ["createdAt"] = template => template.CreatedAtUtc,
            ["id"] = template => template.Id
        });

    public static IEndpointRouteBuilder MapLetterTemplateEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/letter-templates")
            .WithTags("Letter templates")
            .RequireAuthorization();

        group.MapPost("/", CreateTemplateAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.HrOfficer))
            .WithName("CreateLetterTemplate")
            .WithSummary("Create a letter template in English and Bangla.")
            .Produces<LetterTemplateResponse>(StatusCodes.Status201Created)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status409Conflict)
            .Produces<ApiErrorResponse>(StatusCodes.Status422UnprocessableEntity);

        group.MapPut("/{templateId:int}", UpdateTemplateAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.HrOfficer))
            .WithName("UpdateLetterTemplate")
            .WithSummary("Replace a letter template's text. The edit is saved in place; no release is needed.")
            .Produces<LetterTemplateResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status404NotFound)
            .Produces<ApiErrorResponse>(StatusCodes.Status409Conflict)
            .Produces<ApiErrorResponse>(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/", ListTemplatesAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.HrOfficer, Roles.OperationsDirector, Roles.FleetManager))
            .WithName("ListLetterTemplates")
            .WithSummary("The letter templates of the caller's own company.")
            .Produces<LetterTemplateListResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden);

        group.MapGet("/{templateId:int}", GetTemplateAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.HrOfficer, Roles.OperationsDirector, Roles.FleetManager))
            .WithName("GetLetterTemplate")
            .WithSummary("One letter template of the caller's own company.")
            .Produces<LetterTemplateResponse>(StatusCodes.Status200OK)
            .Produces<ApiErrorResponse>(StatusCodes.Status401Unauthorized)
            .Produces<ApiErrorResponse>(StatusCodes.Status403Forbidden)
            .Produces<ApiErrorResponse>(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> CreateTemplateAsync(
        LetterTemplateRequest request,
        IScopeAccessor scopeAccessor,
        FleetDbContext db,
        IClock clock,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var refusal = Validate(request);

        if (refusal is not null)
        {
            return refusal;
        }

        var name = request.Name.Trim();

        var taken = await db.LetterTemplates
            .InScope(scope)
            .AnyAsync(template => template.Name == name, cancellationToken);

        if (taken)
        {
            return Results.Conflict(new ApiErrorResponse
            {
                Errors =
                [
                    new ApiError
                    {
                        Field = "name",
                        Code = ErrorCodes.Conflict,
                        Message = "A template with that name already exists in this company."
                    }
                ]
            });
        }

        var template = new LetterTemplate
        {
            ClientCompanyId = scope.ClientCompanyId,
            Name = name,
            SubjectEn = request.SubjectEn.Trim(),
            SubjectBn = request.SubjectBn.Trim(),
            BodyEn = request.BodyEn.Trim(),
            BodyBn = request.BodyBn.Trim(),
            CreatedAtUtc = clock.UtcNow
        };

        db.LetterTemplates.Add(template);
        await db.SaveChangesAsync(cancellationToken);

        // The template's text is not logged. A template body may name a position or a person
        // by title, and the module rule says the logs carry no personal data.
        loggerFactory.CreateLogger("LetterTemplates")
            .LogInformation("Created letter template {TemplateId}", template.Id);

        return Results.Created($"/api/v1/letter-templates/{template.Id}", ToResponse(template));
    }

    private static async Task<IResult> UpdateTemplateAsync(
        int templateId,
        LetterTemplateRequest request,
        IScopeAccessor scopeAccessor,
        FleetDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var template = await db.LetterTemplates
            .InScope(scope)
            .FirstOrDefaultAsync(candidate => candidate.Id == templateId, cancellationToken);

        if (template is null)
        {
            return Results.NotFound(ApiErrors.NotFound("templateId"));
        }

        var refusal = Validate(request);

        if (refusal is not null)
        {
            return refusal;
        }

        var name = request.Name.Trim();

        var nameTaken = await db.LetterTemplates
            .InScope(scope)
            .AnyAsync(candidate => candidate.Name == name && candidate.Id != templateId, cancellationToken);

        if (nameTaken)
        {
            return Results.Conflict(new ApiErrorResponse
            {
                Errors =
                [
                    new ApiError
                    {
                        Field = "name",
                        Code = ErrorCodes.Conflict,
                        Message = "A template with that name already exists in this company."
                    }
                ]
            });
        }

        // The edit replaces the text in place. There is no version history — only the letters
        // already sent keep their rendered text.
        template.Name = name;
        template.SubjectEn = request.SubjectEn.Trim();
        template.SubjectBn = request.SubjectBn.Trim();
        template.BodyEn = request.BodyEn.Trim();
        template.BodyBn = request.BodyBn.Trim();
        template.UpdatedAtUtc = clock.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(ToResponse(template));
    }

    private static async Task<IResult> ListTemplatesAsync(
        int? page,
        int? pageSize,
        string? sortBy,
        string? direction,
        HttpContext httpContext,
        IScopeAccessor scopeAccessor,
        FleetDbContext db,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        PageQuery.RefuseUnknownQuery(
            httpContext.Request.Query,
            ["page", "pageSize", "sortBy", "direction"]);

        var request = PageQuery.Read(page, pageSize, sortBy, direction, TemplateSorts.Names);

        // The scope is applied in the data-access layer, before the sort narrows the query,
        // so the count counts the rows the caller may see and no more.
        var query = db.LetterTemplates.InScope(scope);

        var paged = await query.ToPageAsync(
            request,
            TemplateSorts,
            template => template.Id,
            cancellationToken);

        var items = paged.Items.Select(ToResponse).ToList();

        return Results.Ok(LetterTemplateListResponse.From(items, paged.Page, paged.PageSize, paged.TotalCount));
    }

    private static async Task<IResult> GetTemplateAsync(
        int templateId,
        IScopeAccessor scopeAccessor,
        FleetDbContext db,
        CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Scope;

        var template = await db.LetterTemplates
            .InScope(scope)
            .FirstOrDefaultAsync(candidate => candidate.Id == templateId, cancellationToken);

        if (template is null)
        {
            return Results.NotFound(ApiErrors.NotFound("templateId"));
        }

        return Results.Ok(ToResponse(template));
    }

    /// <summary>
    /// Checks that every field of the template is filled.
    /// </summary>
    /// <remarks>
    /// The field names are the request field names, so the phone can put the marker on the
    /// right input box. A template with no text in a language at all is a mistake rather than
    /// a draft: it would be useless to every rule that points at it.
    /// </remarks>
    private static IResult? Validate(LetterTemplateRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Results.UnprocessableEntity(ApiErrors.Required("name", "The template name is required."));
        }

        if (string.IsNullOrWhiteSpace(request.SubjectEn))
        {
            return Results.UnprocessableEntity(ApiErrors.Required("subjectEn", "The English subject is required."));
        }

        if (string.IsNullOrWhiteSpace(request.SubjectBn))
        {
            return Results.UnprocessableEntity(ApiErrors.Required("subjectBn", "The Bangla subject is required."));
        }

        if (string.IsNullOrWhiteSpace(request.BodyEn))
        {
            return Results.UnprocessableEntity(ApiErrors.Required("bodyEn", "The English body is required."));
        }

        if (string.IsNullOrWhiteSpace(request.BodyBn))
        {
            return Results.UnprocessableEntity(ApiErrors.Required("bodyBn", "The Bangla body is required."));
        }

        return null;
    }

    private static LetterTemplateResponse ToResponse(LetterTemplate template) => new()
    {
        Id = template.Id,
        Name = template.Name,
        SubjectEn = template.SubjectEn,
        SubjectBn = template.SubjectBn,
        BodyEn = template.BodyEn,
        BodyBn = template.BodyBn,
        CreatedAtUtc = SystemClock.AsUtc(template.CreatedAtUtc),
        UpdatedAtUtc = template.UpdatedAtUtc is { } updated ? SystemClock.AsUtc(updated) : null
    };
}

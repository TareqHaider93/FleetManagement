using System.Text;
using FleetManagement.Api;
using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Contracts;
using FleetManagement.Data;
using FleetManagement.Data.Seed;
using FleetManagement.Domain.Tenancy;
using FleetManagement.Endpoints;
using FleetManagement.Fleet;
using FleetManagement.Letters;
using FleetManagement.Rules;
using FleetManagement.Tenancy;
using FleetManagement.Trips;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// The `openapi` argument writes the committed document and exits without serving. The flag
// is read here, but the writer runs after the services are registered, because the document
// is generated from the running application and cannot describe an endpoint that does not
// exist.
var writeOpenApiDocument = args.Contains("openapi", StringComparer.OrdinalIgnoreCase);

// ---- Configuration ---------------------------------------------------------

var jwtOptions = new JwtOptions();
builder.Configuration.GetSection(JwtOptions.SectionName).Bind(jwtOptions);

if (string.IsNullOrWhiteSpace(jwtOptions.Key))
{
    // A fresh clone must run with no setup, so a development key is generated when none is
    // configured. It changes on every restart, which makes it useless to an attacker and
    // useless across restarts — which is exactly right for a development default.
    jwtOptions.Key = DevelopmentKey.Generate();
}

jwtOptions.Validate();

builder.Services.AddSingleton(jwtOptions);
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));

// ---- Services ---------------------------------------------------------------

builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<IClockAdapter, SystemClockAdapter>();
builder.Services.AddScoped<IScopeAccessor, ScopeAccessor>();
builder.Services.AddHttpContextAccessor();

// The provider is chosen here rather than in the test project, so the test project swaps one
// registration instead of fighting a second one. EF Core allows one provider per service
// provider, and registering both fails at the first query.
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddDbContext<FleetDbContext>(options =>
    {
        var connectionString = builder.Configuration.GetConnectionString("Fleet")
            ?? DevelopmentConnectionString.Value;

        options.UseSqlServer(connectionString);
    });
}
else
{
    builder.Services.AddDbContext<FleetDbContext>();
}

builder.Services
    .AddIdentity<ApplicationUser, ApplicationRole>(options =>
    {
        options.Password.RequiredLength = 10;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireDigit = true;
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddEntityFrameworkStores<FleetDbContext>()
    .AddDefaultTokenProviders();

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        // The token's claim names are the ones the scope is read from, so the handler's
        // default claim mapping is turned off — otherwise "role" would be rewritten to a
        // schema URI and the role lookup would find nothing.
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = TokenClaims.Role,
            NameClaimType = System.Security.Claims.ClaimTypes.NameIdentifier
        };
    });

// The token's lifetime is judged against the same clock the token was issued against.
// Without this the handler would read the system clock while the application reads the
// injected one, and the two would disagree — a token issued against a pinned clock would
// be refused for a lifetime that was never real.
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IClock>((options, clock) =>
        options.TokenValidationParameters.LifetimeValidator = ClockLifetimeValidator.For(clock));

builder.Services.AddAuthorization();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.Configure<ApiBehaviorOptions>(ApiBehaviorOptionsSetup.UseApiErrorContract);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Fleet Management API",
        Version = "v1",
        Description = "The HR module of Acme Logistics: fleet, trips and HR letters."
    });

    options.AddSecurityDefinition("bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the token returned by POST /api/v1/auth/login."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "bearer" }
        }] = Array.Empty<string>()
    });

    // The worked examples are attached by an operation filter rather than generated from the
    // schema. A generated example is a schema echo; it shows the shape of a value without
    // showing what a value looks like.
    options.OperationFilter<OpenApiOperationFilter>();
});

builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<IUniqueViolationDetector, SqlServerUniqueViolationDetector>();
builder.Services.AddScoped<TripService>();
builder.Services.AddScoped<LetterRuleService>();
builder.Services.AddScoped<LetterDispatchService>();

// The transport is a seam. The console transport is the development default, so the system
// runs and is testable with no external service; a real SMTP transport is one class and one
// registration away.
builder.Services.AddSingleton<IMailer, ConsoleMailer>();
builder.Services.AddSingleton<IDelayProvider, TaskDelayProvider>();

builder.Services.AddScoped<Seeder>();

// ---- Pipeline ---------------------------------------------------------------

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages(async statusCodeContext =>
{
    await ApiStatusCodeHandler.WriteAsync(statusCodeContext.HttpContext);
});

if (app.Environment.IsDevelopment() || builder.Configuration.GetValue("Swagger:Enabled", true))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();

// The health check is a documented operation like any other: it carries a name and a
// summary, so a consumer can bind to it and the document describes it fully.
app.MapGet("/health", () => Results.Ok(new HealthResponse { Status = "ok" }))
    .AllowAnonymous()
    .WithTags("Health")
    .WithName("Health")
    .WithSummary("Whether the service is up. No token is needed.")
    .Produces<HealthResponse>(StatusCodes.Status200OK);

app.MapSignInEndpoints();
app.MapCompanyEndpoints();
app.MapUserEndpoints();
app.MapFleetEndpoints();
app.MapTripEndpoints();
app.MapMobileTripEndpoints();
app.MapLetterTemplateEndpoints();
app.MapLetterRuleEndpoints();
app.MapLetterDispatchEndpoints();

// The document is written from the built application, so the routes above are the routes the
// document describes. Nothing is seeded and no database is touched: the document is about the
// shape of the API, not about its data.
if (writeOpenApiDocument)
{
    await OpenApiWriter.WriteAsync(app);
    return;
}

await MigrateAndSeedAsync(app);

app.Run();

static async Task MigrateAndSeedAsync(WebApplication app)
{
    var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("FleetManagement.Startup");

    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

    if (!app.Environment.IsEnvironment("Testing"))
    {
        await db.Database.MigrateAsync();
    }

    if (app.Configuration.GetValue("Seed:Enabled", app.Environment.IsDevelopment()))
    {
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();
        await seeder.SeedAsync();
        logger.LogInformation("The development seed is applied.");
    }
}

/// <summary>Exposed so the API test project can use <c>WebApplicationFactory</c>.</summary>
public partial class Program;

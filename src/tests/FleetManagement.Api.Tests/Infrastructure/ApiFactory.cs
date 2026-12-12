using Xunit;
using FleetManagement.Common;
using FleetManagement.Data;
using FleetManagement.Data.Seed;
using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Letters;
using FleetManagement.Domain.Rules;
using FleetManagement.Domain.Tenancy;
using FleetManagement.Domain.Trips;
using FleetManagement.Letters;
using FleetManagement.Trips;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace FleetManagement.Api.Tests.Infrastructure;

/// <summary>
/// The API under test, with SQL Server swapped for SQLite so the suite needs no server.
/// </summary>
/// <remarks>
/// SQLite rather than the in-memory provider: the in-memory provider ignores unique
/// indexes, and the idempotency guarantee is a unique index. With the in-memory provider
/// the replay would insert a second trip and the test would prove nothing. SQLite enforces
/// unique indexes natively and still needs no server — the database is a file that lives only
/// as long as the connection is open.
/// </remarks>
public class ApiFactory : WebApplicationFactory<Program>
{
    // The connection is kept open for the life of the fixture, because an in-memory SQLite
    // database exists only while a connection to it is open. Each test class gets its own
    // file, so the classes cannot see each other's rows.
    private readonly SqliteConnection _connection;

    /// <summary>
    /// The clock the application under test reads. A test moves it to pin a moment, so a
    /// midnight boundary is tested at a known instant rather than by mocking the system
    /// time.
    /// </summary>
    public SettableClock Clock { get; } = new();

    /// <summary>
    /// The transport the application under test sends through. The test tells it to fail, so a
    /// failed send is simulated rather than waited for.
    /// </summary>
    public ControllableMailer Mailer { get; } = new(NullLogger<ControllableMailer>.Instance);

    /// <summary>
    /// The wait between two delivery attempts. It does not wait, so the retry path runs in
    /// milliseconds rather than in seconds.
    /// </summary>
    public InstantDelayProvider Delay { get; } = new();

    public ApiFactory()
    {
        _connection = new SqliteConnection($"Data Source=fleet-tests-{Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();

        CreateSchema();
    }

    /// <summary>
    /// Creates the schema from the model, so the unique indexes exist in the test database.
    /// </summary>
    /// <remarks>
    /// The application applies its migrations at startup, but it skips them in the testing
    /// environment — the migrations are SQL Server's, and SQLite does not read them. The
    /// schema is therefore built from the same model the migrations are built from, so the
    /// two cannot describe different tables.
    /// </remarks>
    private void CreateSchema()
    {
        var options = new DbContextOptionsBuilder<FleetDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var db = new FleetDbContext(options);
        db.Database.EnsureCreated();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            // The application registers the context without a provider in the testing
            // environment, so only the SQLite provider is ever added.
            services.AddDbContext<FleetDbContext>(options =>
                options.UseSqlite(_connection));

            // The clock is replaced, so the endpoint judges expiry against the moment the
            // test pinned rather than against the wall clock. The bearer token's lifetime is
            // judged against the same clock.
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);

            // The application ships the SQL Server answer to "was that a uniqueness
            // violation?". The test suite runs on SQLite, which reports one differently, so
            // the detector is replaced with the SQLite one.
            services.RemoveAll<IUniqueViolationDetector>();
            services.AddSingleton<IUniqueViolationDetector, SqliteUniqueViolationDetector>();

            // The transport is a seam, so the test supplies one that can be told to fail. The
            // console transport is the application's development default.
            services.RemoveAll<IMailer>();
            services.AddSingleton<IMailer>(Mailer);

            // The delay between two delivery attempts does not wait in the test suite. The
            // retry behaviour is the same either way.
            services.RemoveAll<IDelayProvider>();
            services.AddSingleton<IDelayProvider>(Delay);

            // The seeded roles and users are inserted by the fixture, not by the application's
            // startup seed, so each test controls exactly what is in the database.
            services.RemoveAll<Microsoft.Extensions.Hosting.IHostedService>();
        });

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Seed:Enabled"] = "false",
                ["Jwt:Key"] = "a-development-signing-key-of-at-least-32-bytes",
                ["Jwt:Issuer"] = "FleetManagement",
                ["Jwt:Audience"] = "FleetManagement",
                ["Jwt:AccessTokenMinutes"] = "60",
                ["Swagger:Enabled"] = "false"
            });
        });
    }

    /// <summary>
    /// Creates a client company with the given id. The tenant's own rows are inserted through
    /// the context, so the test controls exactly what exists.
    /// </summary>
    public async Task SeedCompanyAsync(int id, string name)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        // The fixture is shared by every test in the class, so a company may already be there.
        if (await db.ClientCompanies.AnyAsync(company => company.Id == id))
        {
            return;
        }

        db.ClientCompanies.Add(new ClientCompany
        {
            Id = id,
            Name = name,
            NameBn = name,
            CreatedAtUtc = DateTime.UtcNow,
            IsActive = true
        });

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Creates a truck owned by a client company.
    /// </summary>
    public async Task<int> SeedTruckAsync(int id, int clientCompanyId, string plateNumber)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        if (await db.Trucks.AnyAsync(truck => truck.Id == id))
        {
            return id;
        }

        db.Trucks.Add(new Truck
        {
            Id = id,
            ClientCompanyId = clientCompanyId,
            PlateNumber = plateNumber,
            PlateNumberBn = plateNumber,
            Model = "Hino 500",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        });

        await db.SaveChangesAsync();

        return id;
    }

    /// <summary>
    /// Records an active document against a truck. The expiry date is a civil date, exactly
    /// as it is stored.
    /// </summary>
    public async Task<int> SeedDocumentAsync(
        int truckId,
        int clientCompanyId,
        DocumentType documentType,
        DateOnly? expiryDate,
        string number = "DOC-0001")
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        var document = new TruckDocument
        {
            ClientCompanyId = clientCompanyId,
            TruckId = truckId,
            DocumentType = documentType,
            Number = number,
            ExpiryDate = expiryDate,
            IssuedBy = "Test Authority",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.TruckDocuments.Add(document);
        await db.SaveChangesAsync();

        return document.Id;
    }

    /// <summary>
    /// Creates a driver owned by a client company. The login is optional — a driver exists in
    /// the fleet records whether or not they have an account.
    /// </summary>
    public async Task<int> SeedDriverAsync(
        int id,
        int clientCompanyId,
        string name,
        string? userId = null,
        PreferredLanguage preferredLanguage = PreferredLanguage.En)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        if (await db.Drivers.AnyAsync(driver => driver.Id == id))
        {
            return id;
        }

        db.Drivers.Add(new Driver
        {
            Id = id,
            ClientCompanyId = clientCompanyId,
            UserId = userId,
            Name = name,
            NameBn = name,
            Phone = "+8801700000000",
            PreferredLanguage = preferredLanguage,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        });

        await db.SaveChangesAsync();

        return id;
    }

    /// <summary>
    /// Creates a trip in a given state. Used to set up a start, where the trip itself was
    /// made by an earlier request.
    /// </summary>
    public async Task<int> SeedTripAsync(
        int id,
        int clientCompanyId,
        int truckId,
        int driverId,
        string idempotencyKey,
        TripStatus status = TripStatus.Assigned)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        if (await db.Trips.AnyAsync(trip => trip.Id == id))
        {
            return id;
        }

        db.Trips.Add(new Trip
        {
            Id = id,
            ClientCompanyId = clientCompanyId,
            TruckId = truckId,
            DriverId = driverId,
            IdempotencyKey = idempotencyKey,
            Origin = "Depot",
            Destination = "Gazipur",
            Status = status,
            CreatedAtUtc = DateTime.UtcNow,
            StartedAtUtc = status == TripStatus.Assigned ? null : DateTime.UtcNow
        });

        await db.SaveChangesAsync();

        return id;
    }

    /// <summary>
    /// Creates a user with a known password and a role. The password goes through Identity's
    /// hasher, so the stored value is a hash and never the plain text.
    /// </summary>
    public async Task<string> SeedUserAsync(string userName, int clientCompanyId, string role, int? driverId = null)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        // The fixture is shared by every test in the class, so a user may already be there.
        var existing = await db.Users.FirstOrDefaultAsync(candidate => candidate.UserName == userName);
        if (existing is not null)
        {
            return existing.Id;
        }

        if (!await roleManager.RoleExistsAsync(role))
        {
            var roleResult = await roleManager.CreateAsync(new ApplicationRole { Name = role });
            roleResult.Succeeded.Should().BeTrue();
        }

        var user = new ApplicationUser
        {
            UserName = userName,
            Email = $"{userName}@example.test",
            EmailConfirmed = true,
            ClientCompanyId = clientCompanyId,
            DriverId = driverId,
            IsActive = true,
            Language = "en",
            CreatedAtUtc = DateTime.UtcNow
        };

        var created = await userManager.CreateAsync(user, TestPassword.Value);
        created.Succeeded.Should().BeTrue();

        await userManager.AddToRoleAsync(user, role);

        return user.Id;
    }

    /// <summary>
    /// Creates a letter template owned by a client company. The text is stored exactly as it
    /// is given — the point of the template is that nothing evaluates it.
    /// </summary>
    public async Task<int> SeedTemplateAsync(
        int id,
        int clientCompanyId,
        string name,
        string subjectEn = "Your licence expires on {{ExpiryDate}}",
        string subjectBn = "লাইসেন্স {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে",
        string bodyEn = "Dear {{DriverName}}, your licence {{DocumentNumber}} expires on {{ExpiryDate}}.",
        string bodyBn = "প্রিয় {{DriverName}}, আপনার লাইসেন্স {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে।")
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        if (await db.LetterTemplates.AnyAsync(template => template.Id == id))
        {
            return id;
        }

        db.LetterTemplates.Add(new LetterTemplate
        {
            Id = id,
            ClientCompanyId = clientCompanyId,
            Name = name,
            SubjectEn = subjectEn,
            SubjectBn = subjectBn,
            BodyEn = bodyEn,
            BodyBn = bodyBn,
            CreatedAtUtc = DateTime.UtcNow
        });

        await db.SaveChangesAsync();

        return id;
    }

    /// <summary>
    /// Creates a letter rule owned by a client company. The rule is data — a trigger, a
    /// threshold, a severity, a cool-down and a whitelisted condition object — and the
    /// condition is stored as given.
    /// </summary>
    /// <remarks>
    /// The clash key means at most one **active** rule per company and trigger. A test that
    /// seeds an active rule therefore retires the one already active for that company and
    /// trigger, so the rule under test is the only active one — the same way HR would
    /// replace a policy. The filter on the unique index only covers the active rows, so a
    /// retired rule stays in the table without blocking the new one.
    /// </remarks>
    public async Task<int> SeedRuleAsync(
        int id,
        int clientCompanyId,
        string name,
        TriggerType triggerType,
        int letterTemplateId,
        RuleStatus status = RuleStatus.Draft,
        int thresholdDays = 30,
        int coolDownDays = 30,
        RuleSeverity severity = RuleSeverity.Warning,
        string conditionJson = "{}")
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        if (await db.LetterRules.AnyAsync(rule => rule.Id == id))
        {
            return id;
        }

        if (status == RuleStatus.Active)
        {
            var active = await db.LetterRules
                .Where(rule => rule.ClientCompanyId == clientCompanyId
                    && rule.TriggerType == triggerType
                    && rule.Status == RuleStatus.Active)
                .ToListAsync();

            foreach (var rule in active)
            {
                rule.Status = RuleStatus.Retired;
                rule.RetiredAtUtc = DateTime.UtcNow;
            }
        }

        db.LetterRules.Add(new LetterRule
        {
            Id = id,
            ClientCompanyId = clientCompanyId,
            Name = name,
            TriggerType = triggerType,
            ThresholdDays = thresholdDays,
            Severity = severity,
            CoolDownDays = coolDownDays,
            ConditionJson = conditionJson,
            LetterTemplateId = letterTemplateId,
            Status = status,
            CreatedAtUtc = DateTime.UtcNow,
            ActivatedAtUtc = status == RuleStatus.Draft ? null : DateTime.UtcNow
        });

        await db.SaveChangesAsync();

        return id;
    }

    /// <summary>
    /// Creates a letter in a given state. The send time is set only when the status is
    /// <see cref="LetterStatus.Sent"/>, because a letter that was never sent successfully has
    /// no send time — and that is what the cool-down reads.
    /// </summary>
    public async Task<int> SeedLetterAsync(
        int id,
        int clientCompanyId,
        int driverId,
        int ruleId,
        int templateId,
        PreferredLanguage language,
        LetterStatus status,
        DateTime? sentAtUtc = null,
        DateTime? createdAtUtc = null,
        string? suppressionReason = null)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        if (await db.Letters.AnyAsync(letter => letter.Id == id))
        {
            return id;
        }

        var created = createdAtUtc ?? Clock.UtcNow;

        db.Letters.Add(new Letter
        {
            Id = id,
            ClientCompanyId = clientCompanyId,
            DriverId = driverId,
            RuleId = ruleId,
            TemplateId = templateId,
            Language = language,
            Subject = "Subject",
            Body = "Body",
            Status = status,
            SuppressionReason = suppressionReason,
            SentAtUtc = status == LetterStatus.Sent ? sentAtUtc ?? created : null,
            CreatedAtUtc = created
        });

        await db.SaveChangesAsync();

        return id;
    }
}

/// <summary>The password every test user shares.</summary>
public static class TestPassword
{
    public const string Value = "Fleet@Test2026";
}

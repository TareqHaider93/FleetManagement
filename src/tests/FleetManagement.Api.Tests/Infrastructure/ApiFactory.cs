using Xunit;
using FleetManagement.Common;
using FleetManagement.Data;
using FleetManagement.Data.Seed;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Tenancy;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace FleetManagement.Api.Tests.Infrastructure;

/// <summary>
/// The API under test, with SQL Server swapped for the in-memory provider so the suite needs
/// no server.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"fleet-tests-{Guid.NewGuid():N}";

    /// <summary>
    /// The clock the application under test reads. A test moves it to pin a moment, so a
    /// midnight boundary is tested at a known instant rather than by mocking the system
    /// time.
    /// </summary>
    public SettableClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            // The application registers the context without a provider in the testing
            // environment, so only the in-memory provider is ever added.
            services.AddDbContext<FleetDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            // The clock is replaced, so the endpoint judges expiry against the moment the
            // test pinned rather than against the wall clock. The bearer token's lifetime is
            // judged against the same clock.
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);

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
}

/// <summary>The password every test user shares.</summary>
public static class TestPassword
{
    public const string Value = "Fleet@Test2026";
}

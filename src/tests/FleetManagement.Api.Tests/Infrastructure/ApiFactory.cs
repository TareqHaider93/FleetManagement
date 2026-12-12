using Xunit;
using FleetManagement.Data;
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

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            // The application registers the context without a provider in the testing
            // environment, so only the in-memory provider is ever added.
            services.AddDbContext<FleetDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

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

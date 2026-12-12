using FleetManagement.Auth;
using FleetManagement.Domain.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Data.Seed;

/// <summary>
/// Applies the development seed. Every step checks before it inserts, so the seed is safe to
/// run on every start.
/// </summary>
public sealed class Seeder(
    FleetDbContext db,
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    IClockAdapter clock,
    ILogger<Seeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await SeedCompaniesAsync(cancellationToken);
        await SeedRolesAsync(cancellationToken);
        await SeedUsersAsync(cancellationToken);
    }

    private async Task SeedCompaniesAsync(CancellationToken cancellationToken)
    {
        foreach (var company in SeedData.Companies)
        {
            var existing = await db.ClientCompanies
                .FirstOrDefaultAsync(candidate => candidate.Id == company.Id, cancellationToken);

            if (existing is not null)
            {
                continue;
            }

            db.ClientCompanies.Add(new ClientCompany
            {
                Id = company.Id,
                Name = company.Name,
                NameBn = company.NameBn,
                CreatedAtUtc = clock.UtcNow,
                IsActive = true
            });

            logger.LogInformation("Seeded client company {Name}", company.Name);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedRolesAsync(CancellationToken cancellationToken)
    {
        foreach (var role in Roles.All)
        {
            if (await roleManager.RoleExistsAsync(role))
            {
                continue;
            }

            var result = await roleManager.CreateAsync(new ApplicationRole { Name = role });
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"The role {role} could not be seeded: {string.Join(", ", result.Errors.Select(error => error.Description))}");
            }

            logger.LogInformation("Seeded role {Role}", role);
        }
    }

    private async Task SeedUsersAsync(CancellationToken cancellationToken)
    {
        foreach (var seed in SeedData.Users)
        {
            var existing = await userManager.FindByNameAsync(seed.UserName);
            if (existing is not null)
            {
                continue;
            }

            var user = new ApplicationUser
            {
                UserName = seed.UserName,
                Email = $"{seed.UserName}@example.test",
                EmailConfirmed = true,
                ClientCompanyId = seed.ClientCompanyId,
                IsActive = true,
                Language = seed.Language,
                CreatedAtUtc = clock.UtcNow
            };

            var created = await userManager.CreateAsync(user, SeedData.DevelopmentPassword);
            if (!created.Succeeded)
            {
                throw new InvalidOperationException(
                    $"The user {seed.UserName} could not be seeded: {string.Join(", ", created.Errors.Select(error => error.Description))}");
            }

            await userManager.AddToRoleAsync(user, seed.Role);

            logger.LogInformation("Seeded user {UserName}", seed.UserName);
        }
    }
}

/// <summary>The clock the seeder reads, so the seeded timestamps come from the injected clock.</summary>
public interface IClockAdapter
{
    DateTime UtcNow { get; }
}

/// <inheritdoc />
public sealed class SystemClockAdapter(FleetManagement.Common.IClock clock) : IClockAdapter
{
    public DateTime UtcNow => clock.UtcNow;
}

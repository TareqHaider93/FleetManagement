using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Data;
using FleetManagement.Data.Seed;
using FleetManagement.Domain.Tenancy;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using FleetManagement.Api.Tests.Infrastructure;

namespace FleetManagement.Api.Tests.Data;

/// <summary>
/// The development seed. It runs on every start, so it must be idempotent.
/// </summary>
public class SeederTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Seeder Build(IServiceProvider services)
    {
        var scope = services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<Seeder>();
    }

    [Fact]
    public async Task seeding_creates_the_three_client_companies()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var companies = await db.ClientCompanies.ToListAsync();

        companies.Should().HaveCount(SeedData.Companies.Length);
        companies.Select(company => company.Name).Should().Contain("Acme Logistics Ltd");
        companies.Should().OnlyContain(company => company.NameBn.Length > 0);
    }

    [Fact]
    public async Task seeding_creates_the_four_roles()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var roles = await db.Roles.Select(role => role.Name).ToListAsync();

        roles.Should().HaveCount(Roles.All.Length);
        roles.Should().Contain(Roles.FleetManager);
        roles.Should().Contain(Roles.HrOfficer);
        roles.Should().Contain(Roles.OperationsDirector);
        roles.Should().Contain(Roles.Driver);
    }

    [Fact]
    public async Task seeding_creates_the_users_in_their_companies()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var users = await db.Users.ToListAsync();

        users.Should().HaveCount(SeedData.Users.Length);
        users.Should().OnlyContain(user => user.ClientCompanyId > 0);
        users.Should().Contain(user => user.UserName == "acme.driver1" && user.ClientCompanyId == 1);
        users.Should().Contain(user => user.UserName == "blue.driver1" && user.ClientCompanyId == 2);
    }

    // The seeded password is dev-only and stored as a hash.
    [Fact]
    public async Task seeded_users_have_a_hashed_password_and_their_role()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        await seeder.SeedAsync();

        var user = await db.Users.FirstAsync(candidate => candidate.UserName == "acme.driver1");

        user.PasswordHash.Should().NotBeNullOrWhiteSpace();
        user.PasswordHash.Should().NotBe(SeedData.DevelopmentPassword);

        var roles = await userManager.GetRolesAsync(user);
        roles.Should().Contain(Roles.Driver);
    }

    // The seed runs on every start, so a second run must not duplicate anything.
    [Fact]
    public async Task seeding_twice_does_not_duplicate_anything()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();
        await seeder.SeedAsync();

        var companies = await db.ClientCompanies.CountAsync();
        var users = await db.Users.CountAsync();
        var roles = await db.Roles.CountAsync();

        companies.Should().Be(SeedData.Companies.Length);
        users.Should().Be(SeedData.Users.Length);
        roles.Should().Be(Roles.All.Length);
    }
}

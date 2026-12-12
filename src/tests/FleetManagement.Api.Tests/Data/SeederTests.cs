using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Data;
using FleetManagement.Data.Seed;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Tenancy;
using FleetManagement.Fleet;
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
        var trucks = await db.Trucks.CountAsync();
        var documents = await db.TruckDocuments.CountAsync();

        companies.Should().Be(SeedData.Companies.Length);
        users.Should().Be(SeedData.Users.Length);
        roles.Should().Be(Roles.All.Length);
        trucks.Should().Be(SeedData.Trucks.Length);
        documents.Should().Be(SeedData.TruckDocuments.Length);
    }

    // The seeded trucks belong to the companies the seed names.
    [Fact]
    public async Task seeding_creates_the_trucks_in_their_client_companies()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var trucks = await db.Trucks.ToListAsync();

        trucks.Should().HaveCount(SeedData.Trucks.Length);
        trucks.Should().OnlyContain(truck => truck.ClientCompanyId > 0);
        trucks.Should().Contain(truck => truck.Id == 1 && truck.ClientCompanyId == 1);
        trucks.Should().Contain(truck => truck.Id == 4 && truck.ClientCompanyId == 2);
        trucks.Should().Contain(truck => truck.Id == 5 && truck.ClientCompanyId == 3);
    }

    // A truck carries both language forms of its plate number.
    [Fact]
    public async Task seeded_trucks_carry_their_plate_number_in_both_languages()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var trucks = await db.Trucks.ToListAsync();

        trucks.Should().OnlyContain(truck => truck.PlateNumber.Length > 0);
        trucks.Should().OnlyContain(truck => truck.PlateNumberBn.Length > 0);
        trucks.Should().OnlyContain(truck => truck.Model.Length > 0);
    }

    // The seeded documents cover the three cases that matter: valid, expiring and expired.
    [Fact]
    public async Task the_seeded_documents_cover_the_valid_the_expiring_and_the_expired_case()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var today = factory.Clock.DhakaToday;
        var documents = await db.TruckDocuments.ToListAsync();

        documents.Should().HaveCount(SeedData.TruckDocuments.Length);

        // Truck 1 — every document valid.
        var allValid = documents.Where(document => document.TruckId == 1).ToList();
        allValid.Should().HaveCount(3);
        allValid.Should().OnlyContain(document => !ExpiryPolicy.IsExpiredOn(document.ExpiryDate, today));

        // Truck 2 — the licence expires today, and is still valid for the whole of that day.
        var expiringToday = documents.Single(document => document.TruckId == 2 && document.DocumentType == DocumentType.Licence);
        expiringToday.ExpiryDate.Should().Be(today);
        ExpiryPolicy.IsExpiredOn(expiringToday.ExpiryDate, today).Should().BeFalse();

        // Truck 3 — the insurance expired yesterday.
        var expiredYesterday = documents.Single(document => document.TruckId == 3 && document.DocumentType == DocumentType.Insurance);
        expiredYesterday.ExpiryDate.Should().Be(today.AddDays(-1));
        ExpiryPolicy.IsExpiredOn(expiredYesterday.ExpiryDate, today).Should().BeTrue();

        // Truck 4 — the insurance never expires.
        var neverExpires = documents.Single(document => document.TruckId == 4 && document.DocumentType == DocumentType.Insurance);
        neverExpires.ExpiryDate.Should().BeNull();

        // Truck 5 — the licence and the insurance both expired.
        var bothExpired = documents.Where(document => document.TruckId == 5).ToList();
        bothExpired.Should().HaveCount(3);
        bothExpired.Should().Contain(document => document.DocumentType == DocumentType.Licence);
        bothExpired.Should().Contain(document => document.DocumentType == DocumentType.Insurance);
        ExpiryPolicy.ExpiredDocumentsOf(bothExpired, today).Should().HaveCount(2);
    }

    // A seeded document belongs to the same company as its truck.
    [Fact]
    public async Task a_seeded_document_belongs_to_the_same_company_as_its_truck()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var documents = await db.TruckDocuments.ToListAsync();
        var trucks = await db.Trucks.ToDictionaryAsync(truck => truck.Id, truck => truck.ClientCompanyId);

        foreach (var document in documents)
        {
            trucks[document.TruckId].Should().Be(document.ClientCompanyId);
        }
    }
}

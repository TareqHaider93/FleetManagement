using FleetManagement.Auth;
using FleetManagement.Common;
using FleetManagement.Data;
using FleetManagement.Data.Seed;
using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Rules;
using FleetManagement.Domain.Tenancy;
using FleetManagement.Domain.Trips;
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

        var drivers = await db.Drivers.CountAsync();
        var trips = await db.Trips.CountAsync();
        var templates = await db.LetterTemplates.CountAsync();
        var rules = await db.LetterRules.CountAsync();

        drivers.Should().Be(SeedData.Drivers.Length);
        trips.Should().Be(SeedData.Trips.Length);
        templates.Should().Be(SeedData.LetterTemplates.Length);
        rules.Should().Be(SeedData.LetterRules.Length);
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

    // The seeded drivers cover the case that matters: a driver with a login, and a driver
    // without one.
    [Fact]
    public async Task seeding_creates_the_drivers_with_and_without_a_login()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var drivers = await db.Drivers.ToListAsync();

        drivers.Should().HaveCount(SeedData.Drivers.Length);
        drivers.Should().OnlyContain(driver => driver.ClientCompanyId > 0);
        drivers.Should().OnlyContain(driver => driver.Name.Length > 0 && driver.NameBn.Length > 0);
        drivers.Should().Contain(driver => driver.UserId == null);
        drivers.Should().Contain(driver => driver.UserId != null);
    }

    // The driver's language is the driver's own, and it is what decides the language of the
    // letters in unit 006.
    [Fact]
    public async Task a_seeded_driver_carries_their_preferred_language()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var drivers = await db.Drivers.ToListAsync();

        drivers.Should().Contain(driver => driver.PreferredLanguage == PreferredLanguage.Bn);
        drivers.Should().Contain(driver => driver.PreferredLanguage == PreferredLanguage.En);
    }

    // A driver user is linked to their driver record, because the link is what puts a driver
    // id in the token.
    [Fact]
    public async Task a_seeded_driver_user_is_linked_to_their_driver_record()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var user = await db.Users.FirstAsync(candidate => candidate.UserName == "acme.driver1");
        var driver = await db.Drivers.FirstAsync(candidate => candidate.Id == 1);

        user.DriverId.Should().Be(driver.Id);
        driver.UserId.Should().Be(user.Id);
    }

    // The seeded trips cover the states that matter: assigned and started.
    [Fact]
    public async Task seeding_creates_the_trips_in_each_state()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var trips = await db.Trips.ToListAsync();

        trips.Should().HaveCount(SeedData.Trips.Length);
        trips.Should().Contain(trip => trip.Status == TripStatus.Assigned && trip.StartedAtUtc == null);
        trips.Should().Contain(trip => trip.Status == TripStatus.Started && trip.StartedAtUtc != null);
    }

    // The seeded trips belong to their companies, and their keys are unique per company.
    [Fact]
    public async Task a_seeded_trip_belongs_to_the_same_company_as_its_truck_and_driver()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var trips = await db.Trips.ToListAsync();
        var trucks = await db.Trucks.ToDictionaryAsync(truck => truck.Id, truck => truck.ClientCompanyId);
        var drivers = await db.Drivers.ToDictionaryAsync(driver => driver.Id, driver => driver.ClientCompanyId);

        foreach (var trip in trips)
        {
            trucks[trip.TruckId].Should().Be(trip.ClientCompanyId);
            drivers[trip.DriverId].Should().Be(trip.ClientCompanyId);
        }
    }

    // The seeded templates cover the letters the fleet needs, each in both languages.
    [Fact]
    public async Task the_seeded_templates_have_a_subject_and_a_body_in_both_languages()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var templates = await db.LetterTemplates.ToListAsync();

        templates.Should().HaveCount(SeedData.LetterTemplates.Length);
        templates.Should().OnlyContain(template => template.SubjectEn.Length > 0);
        templates.Should().OnlyContain(template => template.SubjectBn.Length > 0);
        templates.Should().OnlyContain(template => template.BodyEn.Length > 0);
        templates.Should().OnlyContain(template => template.BodyBn.Length > 0);
        templates.Should().OnlyContain(template => template.ClientCompanyId > 0);
    }

    // The seeded templates keep their placeholders. The renderer is what reads them, and it
    // reads them by name.
    [Fact]
    public async Task the_seeded_templates_keep_their_placeholders()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var templates = await db.LetterTemplates.ToListAsync();

        templates.Should().Contain(template => template.BodyEn.Contains("{{DriverName}}"));
        templates.Should().Contain(template => template.BodyEn.Contains("{{ExpiryDate}}"));
    }

    // The seed carries the proof that stored text is never executed: one template's body
    // reads like script, and it is stored as the literal text.
    [Fact]
    public async Task the_seeded_script_looking_template_is_stored_as_literal_text()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var template = await db.LetterTemplates
            .SingleAsync(candidate => candidate.Name == "script_looks_alike_template");

        template.BodyEn.Should().Contain("{{7*7}}");
        template.BodyEn.Should().Contain("$(whoami)");
        template.BodyEn.Should().Contain("<script>alert(1)</script>");
        template.BodyEn.Should().Contain("{{DrivrName}}");
    }

    // The seeded rules cover the states that matter: draft, active and retired.
    [Fact]
    public async Task the_seeded_rules_cover_the_draft_the_active_and_the_retired_case()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var rules = await db.LetterRules.ToListAsync();

        rules.Should().HaveCount(SeedData.LetterRules.Length);
        rules.Should().Contain(rule => rule.Status == RuleStatus.Draft && rule.ActivatedAtUtc == null);
        rules.Should().Contain(rule => rule.Status == RuleStatus.Active && rule.ActivatedAtUtc != null);
        rules.Should().Contain(rule => rule.Status == RuleStatus.Retired && rule.RetiredAtUtc != null);
    }

    // The seeded rules respect the clash key: at most one active rule per company and trigger.
    [Fact]
    public async Task the_seeded_rules_hold_at_most_one_active_rule_per_company_and_trigger()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var active = await db.LetterRules
            .Where(rule => rule.Status == RuleStatus.Active)
            .ToListAsync();

        // The company and the trigger together are the clash key, so no pair may repeat.
        active
            .Select(rule => $"{rule.ClientCompanyId}:{rule.TriggerType}")
            .Should().OnlyHaveUniqueItems();
    }

    // The same trigger and the same rule name in two companies, both active. That is the
    // per-company scoping visible in the seed.
    [Fact]
    public async Task the_seeded_rules_show_the_same_trigger_active_in_two_companies()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var rules = await db.LetterRules
            .Where(rule => rule.Status == RuleStatus.Active)
            .ToListAsync();

        rules.Should().Contain(rule => rule.TriggerType == TriggerType.LicenceExpiring
            && rule.ClientCompanyId == 1);
        rules.Should().Contain(rule => rule.TriggerType == TriggerType.LicenceExpiring
            && rule.ClientCompanyId == 2);
    }

    // A seeded rule points at a template of its own company.
    [Fact]
    public async Task a_seeded_rule_points_at_a_template_of_its_own_company()
    {
        var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();

        await seeder.SeedAsync();

        var rules = await db.LetterRules.ToListAsync();
        var templates = await db.LetterTemplates.ToDictionaryAsync(
            template => template.Id,
            template => template.ClientCompanyId);

        foreach (var rule in rules)
        {
            templates[rule.LetterTemplateId].Should().Be(rule.ClientCompanyId);
        }
    }
}

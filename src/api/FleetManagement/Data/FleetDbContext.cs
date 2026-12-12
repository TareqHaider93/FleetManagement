using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Fleet;
using FleetManagement.Domain.Letters;
using FleetManagement.Domain.Rules;
using FleetManagement.Domain.Tenancy;
using FleetManagement.Domain.Trips;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Data;

/// <summary>
/// The one context. The Identity tables and the fleet tables share it, so they share a
/// migration history and a transaction.
/// </summary>
public class FleetDbContext(DbContextOptions<FleetDbContext> options)
    : IdentityDbContext<ApplicationUser, ApplicationRole, string>(options)
{
    public DbSet<ClientCompany> ClientCompanies => Set<ClientCompany>();

    public DbSet<Truck> Trucks => Set<Truck>();

    public DbSet<TruckDocument> TruckDocuments => Set<TruckDocument>();

    public DbSet<Driver> Drivers => Set<Driver>();

    public DbSet<Trip> Trips => Set<Trip>();

    public DbSet<LetterTemplate> LetterTemplates => Set<LetterTemplate>();

    public DbSet<LetterRule> LetterRules => Set<LetterRule>();

    public DbSet<Letter> Letters => Set<Letter>();

    public DbSet<LetterDeliveryAttempt> LetterDeliveryAttempts => Set<LetterDeliveryAttempt>();

    public DbSet<RuleRun> RuleRuns => Set<RuleRun>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FleetDbContext).Assembly);
    }
}

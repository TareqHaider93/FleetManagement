using FleetManagement.Domain.Drivers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetManagement.Data.Configurations;

public sealed class DriverConfiguration : IEntityTypeConfiguration<Driver>
{
    public void Configure(EntityTypeBuilder<Driver> builder)
    {
        builder.ToTable("Drivers");
        builder.HasKey(driver => driver.Id);

        builder.Property(driver => driver.Id)
            .ValueGeneratedOnAdd();

        builder.Property(driver => driver.ClientCompanyId)
            .IsRequired();

        builder.Property(driver => driver.UserId)
            .HasMaxLength(450);

        builder.Property(driver => driver.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(driver => driver.NameBn)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(driver => driver.Phone)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(driver => driver.PreferredLanguage)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(driver => driver.IsActive)
            .IsRequired();

        builder.Property(driver => driver.CreatedAtUtc)
            .IsRequired()
            .HasColumnType("datetime2");

        builder.HasIndex(driver => driver.ClientCompanyId);

        // A driver may have no login at all, so the filter is what makes the uniqueness
        // correct — many drivers with a null login are fine, but two drivers sharing one
        // login would make the driver's own scope ambiguous.
        builder.HasIndex(driver => driver.UserId)
            .IsUnique()
            .HasFilter("UserId IS NOT NULL")
            .HasDatabaseName("UX_Drivers_UserId");

        builder.HasOne<Domain.Tenancy.ApplicationUser>()
            .WithMany()
            .HasForeignKey(driver => driver.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<Domain.Fleet.Truck>()
            .WithMany()
            .HasForeignKey(driver => driver.TruckId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

using FleetManagement.Domain.Trips;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetManagement.Data.Configurations;

public sealed class TripConfiguration : IEntityTypeConfiguration<Trip>
{
    public void Configure(EntityTypeBuilder<Trip> builder)
    {
        builder.ToTable("Trips");
        builder.HasKey(trip => trip.Id);

        builder.Property(trip => trip.Id)
            .ValueGeneratedOnAdd();

        builder.Property(trip => trip.ClientCompanyId)
            .IsRequired();

        builder.Property(trip => trip.TruckId)
            .IsRequired();

        builder.Property(trip => trip.DriverId)
            .IsRequired();

        builder.Property(trip => trip.IdempotencyKey)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(trip => trip.Origin)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(trip => trip.Destination)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(trip => trip.Status)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(trip => trip.CreatedAtUtc)
            .IsRequired()
            .HasColumnType("datetime2");

        builder.Property(trip => trip.StartedAtUtc)
            .HasColumnType("datetime2");

        builder.HasIndex(trip => trip.ClientCompanyId);
        builder.HasIndex(trip => trip.TruckId);
        builder.HasIndex(trip => trip.DriverId);

        // The idempotency guarantee. The uniqueness lives in the database because an
        // application check can be raced — two concurrent requests with the same key would
        // both see no trip and both insert. The key is unique per company, so two companies
        // may use the same key without colliding.
        builder.HasIndex(trip => new { trip.ClientCompanyId, trip.IdempotencyKey })
            .IsUnique()
            .HasDatabaseName("UX_Trips_ClientCompany_IdempotencyKey");

        builder.HasOne<Domain.Fleet.Truck>()
            .WithMany()
            .HasForeignKey(trip => trip.TruckId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Domain.Drivers.Driver>()
            .WithMany()
            .HasForeignKey(trip => trip.DriverId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

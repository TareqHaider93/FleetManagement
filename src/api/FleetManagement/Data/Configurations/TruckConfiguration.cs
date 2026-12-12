using FleetManagement.Domain.Fleet;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetManagement.Data.Configurations;

public sealed class TruckConfiguration : IEntityTypeConfiguration<Truck>
{
    public void Configure(EntityTypeBuilder<Truck> builder)
    {
        builder.ToTable("Trucks");
        builder.HasKey(truck => truck.Id);

        builder.Property(truck => truck.Id)
            .ValueGeneratedOnAdd();

        builder.Property(truck => truck.ClientCompanyId)
            .IsRequired();

        builder.Property(truck => truck.PlateNumber)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(truck => truck.PlateNumberBn)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(truck => truck.Model)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(truck => truck.IsActive)
            .IsRequired();

        builder.Property(truck => truck.CreatedAtUtc)
            .IsRequired()
            .HasColumnType("datetime2");

        builder.HasIndex(truck => truck.ClientCompanyId);

        // Two trucks with the same plate would make the seeded data ambiguous and a driver's
        // assignment ambiguous.
        builder.HasIndex(truck => truck.PlateNumber)
            .IsUnique();
    }
}

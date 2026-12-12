using FleetManagement.Domain.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetManagement.Data.Configurations;

public sealed class ClientCompanyConfiguration : IEntityTypeConfiguration<ClientCompany>
{
    public void Configure(EntityTypeBuilder<ClientCompany> builder)
    {
        builder.ToTable("ClientCompanies");
        builder.HasKey(company => company.Id);

        builder.Property(company => company.Id)
            .ValueGeneratedOnAdd();

        builder.Property(company => company.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(company => company.NameBn)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(company => company.CreatedAtUtc)
            .IsRequired()
            .HasColumnType("datetime2");

        builder.Property(company => company.IsActive)
            .IsRequired();

        // Two companies with the same name would make the seeded sign-in ambiguous.
        builder.HasIndex(company => company.Name)
            .IsUnique();
    }
}

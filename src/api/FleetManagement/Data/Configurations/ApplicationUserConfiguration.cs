using FleetManagement.Domain.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetManagement.Data.Configurations;

public sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.ToTable("AspNetUsers");

        builder.Property(user => user.ClientCompanyId)
            .IsRequired();

        builder.Property(user => user.IsActive)
            .IsRequired();

        builder.Property(user => user.Language)
            .IsRequired()
            .HasMaxLength(10)
            .HasDefaultValue("en");

        builder.Property(user => user.CreatedAtUtc)
            .IsRequired()
            .HasColumnType("datetime2");

        builder.HasOne(user => user.ClientCompany)
            .WithMany()
            .HasForeignKey(user => user.ClientCompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        // Every scoped user query filters on the company, so the column is indexed.
        builder.HasIndex(user => user.ClientCompanyId);
    }
}

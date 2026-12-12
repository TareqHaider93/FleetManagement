using FleetManagement.Domain.Fleet;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetManagement.Data.Configurations;

public sealed class TruckDocumentConfiguration : IEntityTypeConfiguration<TruckDocument>
{
    public void Configure(EntityTypeBuilder<TruckDocument> builder)
    {
        builder.ToTable("TruckDocuments");
        builder.HasKey(document => document.Id);

        builder.Property(document => document.Id)
            .ValueGeneratedOnAdd();

        builder.Property(document => document.ClientCompanyId)
            .IsRequired();

        builder.Property(document => document.TruckId)
            .IsRequired();

        builder.Property(document => document.DocumentType)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(document => document.Number)
            .IsRequired()
            .HasMaxLength(100);

        // A civil day, not a timestamp. SQL Server's `date` has no timezone, which is exactly
        // right for an expiry date, and a `datetime2` would drag one in.
        builder.Property(document => document.ExpiryDate)
            .HasColumnType("date");

        builder.Property(document => document.IssuedBy)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(document => document.IsActive)
            .IsRequired();

        builder.Property(document => document.CreatedAtUtc)
            .IsRequired()
            .HasColumnType("datetime2");

        builder.HasIndex(document => document.TruckId);
        builder.HasIndex(document => document.ClientCompanyId);

        // One active document of each type per truck. The filter is what makes it correct: a
        // renewed licence is a new row and the old one is deactivated, so the history survives
        // and the database still refuses two active licences on one truck.
        builder.HasIndex(document => new { document.TruckId, document.DocumentType })
            .IsUnique()
            .HasFilter("IsActive = 1")
            .HasDatabaseName("UX_TruckDocuments_Active_Truck_Type");
    }
}

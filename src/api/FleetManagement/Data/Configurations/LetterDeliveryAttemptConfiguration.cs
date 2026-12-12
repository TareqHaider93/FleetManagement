using FleetManagement.Domain.Letters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetManagement.Data.Configurations;

public sealed class LetterDeliveryAttemptConfiguration : IEntityTypeConfiguration<LetterDeliveryAttempt>
{
    public void Configure(EntityTypeBuilder<LetterDeliveryAttempt> builder)
    {
        builder.ToTable("LetterDeliveryAttempts");
        builder.HasKey(attempt => attempt.Id);

        builder.Property(attempt => attempt.Id)
            .ValueGeneratedOnAdd();

        builder.Property(attempt => attempt.LetterId)
            .IsRequired();

        builder.Property(attempt => attempt.AttemptNumber)
            .IsRequired();

        builder.Property(attempt => attempt.Outcome)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(attempt => attempt.StartedAtUtc)
            .IsRequired()
            .HasColumnType("datetime2");

        builder.Property(attempt => attempt.CompletedAtUtc)
            .HasColumnType("datetime2");

        builder.Property(attempt => attempt.ErrorMessage);

        // An attempt has no meaning without its letter.
        builder.HasOne<Letter>()
            .WithMany()
            .HasForeignKey(attempt => attempt.LetterId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(attempt => new { attempt.LetterId, attempt.AttemptNumber })
            .HasDatabaseName("IX_LetterDeliveryAttempts_Letter");

        // The guarantee is in the database: one row per attempt number, so a retry that races
        // itself cannot write two rows claiming to be attempt 1. This is the same mechanism as
        // the trip's idempotency index.
        builder.HasIndex(attempt => new { attempt.LetterId, attempt.AttemptNumber })
            .IsUnique()
            .HasDatabaseName("UX_LetterDeliveryAttempts_Letter_Number");
    }
}

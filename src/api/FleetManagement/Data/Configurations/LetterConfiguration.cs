using FleetManagement.Domain.Letters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetManagement.Data.Configurations;

public sealed class LetterConfiguration : IEntityTypeConfiguration<Letter>
{
    public void Configure(EntityTypeBuilder<Letter> builder)
    {
        builder.ToTable("Letters");
        builder.HasKey(letter => letter.Id);

        builder.Property(letter => letter.Id)
            .ValueGeneratedOnAdd();

        builder.Property(letter => letter.ClientCompanyId)
            .IsRequired();

        builder.Property(letter => letter.DriverId)
            .IsRequired();

        builder.Property(letter => letter.RuleId)
            .IsRequired();

        builder.Property(letter => letter.TemplateId)
            .IsRequired();

        builder.Property(letter => letter.Language)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(letter => letter.Status)
            .IsRequired()
            .HasConversion<int>();

        // The type is left to the provider: SQL Server maps an unbounded string to
        // nvarchar(max), and an explicit "nvarchar(max)" is not readable by another provider.
        // The API test suite builds its schema from the model with EnsureCreated(), and SQLite
        // rejects nvarchar(max).
        builder.Property(letter => letter.Subject)
            .IsRequired();

        builder.Property(letter => letter.Body)
            .IsRequired();

        builder.Property(letter => letter.SuppressionReason);

        builder.Property(letter => letter.SentAtUtc)
            .HasColumnType("datetime2");

        builder.Property(letter => letter.CreatedAtUtc)
            .IsRequired()
            .HasColumnType("datetime2");

        // A rule that has sent letters is retired, not deleted — the letters are the evidence
        // of what HR told each driver at the time.
        builder.HasOne<Domain.Rules.LetterRule>()
            .WithMany()
            .HasForeignKey(letter => letter.RuleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<LetterTemplate>()
            .WithMany()
            .HasForeignKey(letter => letter.TemplateId)
            .OnDelete(DeleteBehavior.Restrict);

        // The cool-down query. It reads only the successful sends of one key, so the index is
        // filtered on the ordinal of `sent`.
        //
        // The filter is written against the ordinal because the column holds an integer.
        // Writing the name here would mean the filter and the column disagreeing, and the index
        // would silently match nothing — which would stop the cool-down suppressing anything, in
        // the dangerous direction. See ADR 0009.
        builder.HasIndex(letter => new
        {
            letter.ClientCompanyId,
            letter.DriverId,
            letter.RuleId,
            letter.TemplateId,
            letter.Language
        })
            .HasFilter("Status = 2")
            .HasDatabaseName("IX_Letters_Company_CoolDown");

        builder.HasIndex(letter => new { letter.ClientCompanyId, letter.CreatedAtUtc })
            .HasDatabaseName("IX_Letters_Company_Created");
    }
}

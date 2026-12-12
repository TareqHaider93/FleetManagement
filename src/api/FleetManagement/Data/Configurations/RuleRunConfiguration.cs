using FleetManagement.Domain.Letters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetManagement.Data.Configurations;

public sealed class RuleRunConfiguration : IEntityTypeConfiguration<RuleRun>
{
    public void Configure(EntityTypeBuilder<RuleRun> builder)
    {
        builder.ToTable("RuleRuns");
        builder.HasKey(run => run.Id);

        builder.Property(run => run.Id)
            .ValueGeneratedOnAdd();

        builder.Property(run => run.ClientCompanyId)
            .IsRequired();

        builder.Property(run => run.RuleId)
            .IsRequired();

        // The mode is stored as an integer, like every other enum in the schema. The set is
        // closed, so the ordinal is faithful.
        builder.Property(run => run.Mode)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(run => run.StartedAtUtc)
            .IsRequired()
            .HasColumnType("datetime2");

        // A run that is still going has no end. The null is the evidence that it did not finish.
        builder.Property(run => run.CompletedAtUtc)
            .HasColumnType("datetime2");

        // A rule that has been run is evidence, and the evidence is not deleted with the rule.
        builder.HasOne<Domain.Rules.LetterRule>()
            .WithMany()
            .HasForeignKey(run => run.RuleId)
            .OnDelete(DeleteBehavior.Restrict);

        // Two questions, two indexes. The first is "what has this company done" — the log's
        // read. The second is "what has this rule done", which is what an HR officer asks when
        // a driver disputes a letter.
        builder.HasIndex(run => new { run.ClientCompanyId, run.StartedAtUtc })
            .HasDatabaseName("IX_RuleRuns_Company_Started");

        builder.HasIndex(run => new { run.ClientCompanyId, run.RuleId, run.StartedAtUtc })
            .HasDatabaseName("IX_RuleRuns_Company_Rule");
    }
}

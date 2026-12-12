using FleetManagement.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetManagement.Data.Configurations;

public sealed class LetterRuleConfiguration : IEntityTypeConfiguration<LetterRule>
{
    public void Configure(EntityTypeBuilder<LetterRule> builder)
    {
        builder.ToTable("LetterRules");
        builder.HasKey(rule => rule.Id);

        builder.Property(rule => rule.Id)
            .ValueGeneratedOnAdd();

        builder.Property(rule => rule.ClientCompanyId)
            .IsRequired();

        builder.Property(rule => rule.Name)
            .IsRequired()
            .HasMaxLength(100);

        // The trigger set is closed and lives in code, so the ordinal is a faithful
        // representation. The column is mapped to the enumeration, which means the application
        // cannot write a value outside the set.
        builder.Property(rule => rule.TriggerType)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(rule => rule.Severity)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(rule => rule.Status)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(rule => rule.ThresholdDays)
            .IsRequired();

        builder.Property(rule => rule.CoolDownDays)
            .IsRequired();

        // The condition object is small by construction — three whitelisted keys — so the
        // practical size is bounded by the whitelist rather than by the column. The type is left
        // to the provider: SQL Server maps an unbounded string to nvarchar(max), and an explicit
        // "nvarchar(max)" is not readable by another provider. The API test suite builds its
        // schema from the model with EnsureCreated(), and SQLite rejects nvarchar(max).
        builder.Property(rule => rule.ConditionJson)
            .IsRequired();

        builder.Property(rule => rule.LetterTemplateId)
            .IsRequired();

        builder.Property(rule => rule.CreatedAtUtc)
            .IsRequired()
            .HasColumnType("datetime2");

        builder.Property(rule => rule.ActivatedAtUtc)
            .HasColumnType("datetime2");

        builder.Property(rule => rule.RetiredAtUtc)
            .HasColumnType("datetime2");

        // The rule points at a template by id, so an edited or renamed template is visible to
        // every rule that points at it. A key could dangle.
        builder.HasOne<Domain.Letters.LetterTemplate>()
            .WithMany()
            .HasForeignKey(rule => rule.LetterTemplateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(rule => rule.ClientCompanyId);

        // The name is unique within the company, not across the system. Two companies may both
        // have a rule called "licence_expiring_30_days"; one company may not have two.
        builder.HasIndex(rule => new { rule.ClientCompanyId, rule.Name })
            .IsUnique()
            .HasDatabaseName("UX_LetterRules_ClientCompany_Name");

        // The guarantee. At most one active rule per company and trigger, enforced by the
        // database rather than by an application check — an application check has a race window
        // between the check and the write, and two activations arriving at the same instant
        // would both succeed.
        //
        // The filter is on the ordinal, because the column holds the ordinal of `active`.
        // Writing the name here would mean the filter and the column disagreeing, and the index
        // would silently match nothing.
        //
        // The threshold is deliberately NOT part of the key. See ADR 0008.
        builder.HasIndex(rule => new { rule.ClientCompanyId, rule.TriggerType })
            .IsUnique()
            .HasFilter("Status = 1")
            .HasDatabaseName("UX_LetterRules_Active_Company_Trigger");
    }
}

using FleetManagement.Domain.Letters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetManagement.Data.Configurations;

public sealed class LetterTemplateConfiguration : IEntityTypeConfiguration<LetterTemplate>
{
    public void Configure(EntityTypeBuilder<LetterTemplate> builder)
    {
        builder.ToTable("LetterTemplates");
        builder.HasKey(template => template.Id);

        builder.Property(template => template.Id)
            .ValueGeneratedOnAdd();

        builder.Property(template => template.ClientCompanyId)
            .IsRequired();

        builder.Property(template => template.Name)
            .IsRequired()
            .HasMaxLength(100);

        // The text is plain and can be long. There is no length limit, because the wording is
        // HR's business and a limit would be a rule nobody asked for. The column type is left
        // to the provider: SQL Server maps an unbounded string to nvarchar(max), and an
        // explicit "nvarchar(max)" would not be readable by another provider.
        builder.Property(template => template.SubjectEn)
            .IsRequired();

        builder.Property(template => template.SubjectBn)
            .IsRequired();

        builder.Property(template => template.BodyEn)
            .IsRequired();

        builder.Property(template => template.BodyBn)
            .IsRequired();

        builder.Property(template => template.CreatedAtUtc)
            .IsRequired()
            .HasColumnType("datetime2");

        builder.Property(template => template.UpdatedAtUtc)
            .HasColumnType("datetime2");

        builder.HasIndex(template => template.ClientCompanyId);

        // The name is unique within the company, not across the system. Two companies may both
        // have a template called "licence_expiring_warning"; one company may not have two.
        builder.HasIndex(template => new { template.ClientCompanyId, template.Name })
            .IsUnique()
            .HasDatabaseName("UX_LetterTemplates_ClientCompany_Name");
    }
}

using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;

namespace CVFlow.Infrastructure.Persistence.Configurations;

public class JobRequirementConfiguration : IEntityTypeConfiguration<JobRequirement>
{
    public void Configure(EntityTypeBuilder<JobRequirement> builder)
    {
        builder.ToTable("job_requirements");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(x => x.JobId)
            .HasColumnName("job_id")
            .IsRequired();

        builder.Property(x => x.Category)
            .HasColumnName("category")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.Requirement)
            .HasColumnName("requirement")
            .IsRequired();

        builder.Property(x => x.IsHardRequirement)
            .HasColumnName("is_hard_requirement")
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.IsConfirmed)
            .HasColumnName("is_confirmed")
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.Version)
            .HasColumnName("version")
            .IsRequired()
            .HasDefaultValue(1);

        builder.Property(x => x.EvaluationRule)
            .HasColumnName("evaluation_rule")
            .HasColumnType("jsonb")
            .IsRequired(false);

        // created_at, updated_at are intentionally omitted as they are handled by DB defaults and not mutated by Domain.

        builder.HasIndex(x => x.JobId)
            .HasDatabaseName("idx_job_requirements_job_id");
    }
}

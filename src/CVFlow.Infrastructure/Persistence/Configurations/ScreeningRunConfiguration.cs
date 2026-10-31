using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using System;

namespace CVFlow.Infrastructure.Persistence.Configurations;

public class ScreeningRunConfiguration : IEntityTypeConfiguration<ScreeningRun>
{
    public void Configure(EntityTypeBuilder<ScreeningRun> builder)
    {
        builder.ToTable("screening_runs");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(x => x.JobId)
            .HasColumnName("job_id")
            .IsRequired();

        builder.Property(x => x.RequirementVersion)
            .HasColumnName("requirement_version")
            .IsRequired();

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion(
                v => v.ToString(),
                v => Enum.Parse<ScreeningRunStatus>(v))
            .IsRequired()
            .HasDefaultValue(ScreeningRunStatus.Pending);

        builder.Property(x => x.CreatedBy)
            .HasColumnName("created_by");

        // The created_at and updated_at columns are likely managed by DbContext interceptors or database defaults
    }
}

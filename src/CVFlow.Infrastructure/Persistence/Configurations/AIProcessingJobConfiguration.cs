using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;

namespace CVFlow.Infrastructure.Persistence.Configurations;

public class AIProcessingJobConfiguration : IEntityTypeConfiguration<AIProcessingJob>
{
    public void Configure(EntityTypeBuilder<AIProcessingJob> builder)
    {
        builder.ToTable("ai_processing_jobs");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(x => x.EntityType)
            .HasColumnName("entity_type")
            .HasMaxLength(50)
            .HasConversion(
                v => v.ToString(),
                v => (AIProcessingEntityType)Enum.Parse(typeof(AIProcessingEntityType), v))
            .IsRequired();

        builder.Property(x => x.EntityId)
            .HasColumnName("entity_id")
            .IsRequired();

        builder.Property(x => x.JobType)
            .HasColumnName("job_type")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.Payload)
            .HasColumnName("payload")
            .HasColumnType("jsonb");

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasMaxLength(50)
            .HasConversion(
                v => v.ToString(),
                v => (AIProcessingJobStatus)Enum.Parse(typeof(AIProcessingJobStatus), v))
            .IsRequired();

        builder.Property(x => x.RetryCount)
            .HasColumnName("retry_count")
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(x => x.MaxRetries)
            .HasColumnName("max_retries")
            .IsRequired();

        builder.Property(x => x.ClaimToken)
            .HasColumnName("claim_token")
            .HasMaxLength(100);

        builder.Property(x => x.ClaimedAt)
            .HasColumnName("claimed_at");

        builder.Property(x => x.ErrorMessage)
            .HasColumnName("error_message");

        // created_at, updated_at, and idx_ai_processing_jobs_queue are intentionally omitted.
        // They are strictly database-level constructs and do not map to the Domain.
    }
}

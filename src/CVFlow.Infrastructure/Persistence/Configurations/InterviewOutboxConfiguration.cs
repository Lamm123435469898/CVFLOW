using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CVFlow.Infrastructure.Persistence.Configurations;

public class InterviewOutboxConfiguration : IEntityTypeConfiguration<InterviewOutbox>
{
    public void Configure(EntityTypeBuilder<InterviewOutbox> builder)
    {
        builder.ToTable("interview_outbox");

        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(o => o.InterviewId)
            .HasColumnName("interview_id")
            .IsRequired();

        builder.Property(o => o.EventType)
            .HasColumnName("event_type")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(o => o.IdempotencyKey)
            .HasColumnName("idempotency_key")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(o => o.Payload)
            .HasColumnName("payload")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(o => o.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(o => o.AttemptCount)
            .HasColumnName("attempt_count")
            .IsRequired();

        builder.Property(o => o.NextAttemptAt)
            .HasColumnName("next_attempt_at");

        builder.Property(o => o.LastError)
            .HasColumnName("last_error");

        builder.Property(o => o.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(o => o.ProcessedAt)
            .HasColumnName("processed_at");

        // Foreign Keys
        builder.HasOne<Interview>()
            .WithMany()
            .HasForeignKey(o => o.InterviewId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes
        builder.HasIndex(o => o.IdempotencyKey)
            .IsUnique()
            .HasDatabaseName("ix_interview_outbox_idempotency_key"); // EF core default pattern or explicitly managed

        builder.HasIndex(o => o.InterviewId)
            .HasDatabaseName("idx_interview_outbox_interview");

        builder.HasIndex(o => new { o.Status, o.NextAttemptAt })
            .HasDatabaseName("idx_interview_outbox_queue")
            .HasFilter("status IN ('Pending', 'Processing', 'Failed')");
    }
}

using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CVFlow.Infrastructure.Persistence.Configurations;

public class InterviewConfiguration : IEntityTypeConfiguration<Interview>
{
    public void Configure(EntityTypeBuilder<Interview> builder)
    {
        builder.ToTable("interviews");

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(i => i.CandidateId)
            .HasColumnName("candidate_id")
            .IsRequired();

        builder.Property(i => i.JobId)
            .HasColumnName("job_id")
            .IsRequired();

        builder.Property(i => i.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(i => i.ApprovalStatus)
            .HasColumnName("approval_status")
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(i => i.CalendarEventId)
            .HasColumnName("calendar_event_id")
            .HasMaxLength(255);

        builder.Property(i => i.MeetingUrl)
            .HasColumnName("meeting_url");

        builder.Property(i => i.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(i => i.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(i => i.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();

        // Foreign Keys
        builder.HasOne<Candidate>()
            .WithMany()
            .HasForeignKey(i => i.CandidateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Job>()
            .WithMany()
            .HasForeignKey(i => i.JobId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes
        builder.HasIndex(i => i.CandidateId)
            .HasDatabaseName("idx_interviews_candidate");
            
        builder.HasIndex(i => i.JobId)
            .HasDatabaseName("idx_interviews_job");
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using System;

namespace CVFlow.Infrastructure.Persistence.Configurations;

public class CandidateDecisionConfiguration : IEntityTypeConfiguration<CandidateDecision>
{
    public void Configure(EntityTypeBuilder<CandidateDecision> builder)
    {
        builder.ToTable("candidate_decisions");

        builder.HasKey(e => e.Id);
        
        builder.Property(e => e.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.CandidateId)
            .HasColumnName("candidate_id")
            .IsRequired();

        builder.Property(e => e.JobId)
            .HasColumnName("job_id")
            .IsRequired();

        builder.Property(e => e.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        builder.Property(e => e.DecisionType)
            .HasColumnName("decision_type")
            .HasConversion(
                v => v.ToString(),
                v => (DecisionType)Enum.Parse(typeof(DecisionType), v))
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(e => e.EvidenceSnapshot)
            .HasColumnName("evidence_snapshot")
            .HasColumnType("jsonb")
            .IsRequired()
            .HasDefaultValueSql("'{}'::jsonb");

        builder.Property(e => e.Notes)
            .HasColumnName("notes")
            .IsRequired(false);

        // CreatedAt is technically managed by DB default, but EF needs a shadow property if we want to query by it.
        builder.Property<DateTime>("CreatedAt")
            .HasColumnName("created_at")
            .HasDefaultValueSql("CURRENT_TIMESTAMP")
            .ValueGeneratedOnAdd();
            
        // Relationships
        builder.HasOne<Candidate>()
            .WithMany()
            .HasForeignKey(e => e.CandidateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Job>()
            .WithMany()
            .HasForeignKey(e => e.JobId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

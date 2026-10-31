using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CVFlow.Infrastructure.Persistence.Configurations;

public class MatchEvidenceConfiguration : IEntityTypeConfiguration<MatchEvidence>
{
    public void Configure(EntityTypeBuilder<MatchEvidence> builder)
    {
        builder.ToTable("match_evidence");

        builder.HasKey(m => m.Id);
        
        builder.Property(m => m.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(m => m.ResultId)
            .HasColumnName("result_id")
            .IsRequired();

        builder.Property(m => m.JobRequirementId)
            .HasColumnName("job_requirement_id")
            .IsRequired();

        builder.Property(m => m.EvidenceText)
            .HasColumnName("evidence_text");

        builder.Property(m => m.SourceReference)
            .HasColumnName("source_reference")
            .HasMaxLength(255);

        builder.Property(m => m.SemanticSimilarity)
            .HasColumnName("semantic_similarity")
            .IsRequired();

        builder.Property(m => m.Score)
            .HasColumnName("score")
            .HasColumnType("numeric(5,2)");

        builder.Property(m => m.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("CURRENT_TIMESTAMP")
            .IsRequired();

        builder.HasIndex(m => m.ResultId)
            .HasDatabaseName("idx_match_evidence_result");

        builder.HasIndex(m => m.JobRequirementId)
            .HasDatabaseName("idx_match_evidence_req");

        builder.HasIndex(m => new { m.ResultId, m.JobRequirementId })
            .IsUnique()
            .HasDatabaseName("unique_result_requirement");
    }
}

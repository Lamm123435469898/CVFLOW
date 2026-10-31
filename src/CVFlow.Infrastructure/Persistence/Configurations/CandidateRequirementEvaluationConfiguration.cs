using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CVFlow.Infrastructure.Persistence.Configurations;

public class CandidateRequirementEvaluationConfiguration : IEntityTypeConfiguration<CandidateRequirementEvaluation>
{
    public void Configure(EntityTypeBuilder<CandidateRequirementEvaluation> builder)
    {
        builder.ToTable("candidate_requirement_evaluations");

        builder.Property(x => x.Id)
            .HasColumnName("id");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CandidateScreeningResultId)
            .HasColumnName("candidate_screening_result_id")
            .IsRequired();

        builder.Property(x => x.JobRequirementId)
            .HasColumnName("job_requirement_id")
            .IsRequired();

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion(
                v => ConvertToString(v),
                v => ConvertToEnum(v)
            )
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();

        builder.HasIndex(x => new { x.CandidateScreeningResultId, x.JobRequirementId })
            .IsUnique()
            .HasDatabaseName("idx_cand_req_eval_result_req");

        builder.HasOne(x => x.Result)
            .WithMany()
            .HasForeignKey(x => x.CandidateScreeningResultId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.JobRequirement)
            .WithMany()
            .HasForeignKey(x => x.JobRequirementId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static string ConvertToString(CVFlow.Domain.Enums.HardFilterStatus status) =>
        status switch
        {
            CVFlow.Domain.Enums.HardFilterStatus.Pass => "PASS",
            CVFlow.Domain.Enums.HardFilterStatus.Fail => "FAIL",
            CVFlow.Domain.Enums.HardFilterStatus.Unknown => "UNKNOWN",
            _ => throw new System.InvalidOperationException($"Invalid HardFilterStatus: {status}")
        };

    private static CVFlow.Domain.Enums.HardFilterStatus ConvertToEnum(string value) =>
        value switch
        {
            "PASS" => CVFlow.Domain.Enums.HardFilterStatus.Pass,
            "FAIL" => CVFlow.Domain.Enums.HardFilterStatus.Fail,
            "UNKNOWN" => CVFlow.Domain.Enums.HardFilterStatus.Unknown,
            _ => throw new System.InvalidOperationException($"Invalid HardFilterStatus value from database: {value}")
        };
}

using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CVFlow.Infrastructure.Persistence.Configurations;

public class CandidateScreeningResultConfiguration : IEntityTypeConfiguration<CandidateScreeningResult>
{
    public void Configure(EntityTypeBuilder<CandidateScreeningResult> builder)
    {
        builder.ToTable("candidate_screening_results");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(x => x.RunId)
            .HasColumnName("screening_run_id")
            .IsRequired();

        builder.Property(x => x.CandidateId)
            .HasColumnName("candidate_id")
            .IsRequired();

        builder.Property(x => x.OverallScore)
            .HasColumnName("overall_score")
            .IsRequired(false) // NULLable
            .HasColumnType("numeric(5,2)");

        builder.Property(x => x.HardRequirementResult)
            .HasColumnName("hard_requirement_result")
            .HasConversion(
                v => ConvertToString(v),
                v => ConvertToEnum(v)
            )
            .IsRequired()
            .HasColumnType("varchar(20)");

        builder.Property(x => x.Rank)
            .HasColumnName("rank")
            .IsRequired(false);

        // created_at is intentionally omitted as it is handled by DB default.
    }

    private static string ConvertToString(HardFilterStatus status) =>
        status switch
        {
            HardFilterStatus.Pass => "PASS",
            HardFilterStatus.Fail => "FAIL",
            HardFilterStatus.Unknown => "UNKNOWN",
            _ => throw new System.InvalidOperationException($"Invalid HardFilterStatus: {status}")
        };

    private static HardFilterStatus ConvertToEnum(string value) =>
        value switch
        {
            "PASS" => HardFilterStatus.Pass,
            "FAIL" => HardFilterStatus.Fail,
            "UNKNOWN" => HardFilterStatus.Unknown,
            _ => throw new System.InvalidOperationException($"Invalid HardFilterStatus value from database: {value}")
        };
}

using System;

namespace CVFlow.Domain.Entities;

public class MatchEvidence
{
    public Guid Id { get; init; }
    public Guid ResultId { get; init; }
    public Guid JobRequirementId { get; init; }
    public double SemanticSimilarity { get; private set; }
    public decimal? Score { get; private set; }
    public string? EvidenceText { get; private set; }
    public string? SourceReference { get; private set; }
    public DateTimeOffset CreatedAt { get; init; }

    // Allow slight floating point drift from pgvector cosine distance
    private const double SimilarityTolerance = 1e-4;

    public MatchEvidence(Guid id, Guid resultId, Guid jobRequirementId, double semanticSimilarity, string? evidenceText, string? sourceReference)
    {
        if (resultId == Guid.Empty) throw new ArgumentException("ResultId cannot be empty.", nameof(resultId));
        if (jobRequirementId == Guid.Empty) throw new ArgumentException("JobRequirementId cannot be empty.", nameof(jobRequirementId));

        if (double.IsNaN(semanticSimilarity) || double.IsInfinity(semanticSimilarity))
        {
            throw new ArgumentOutOfRangeException(nameof(semanticSimilarity), "SemanticSimilarity must be finite.");
        }

        if (semanticSimilarity < -1.0 - SimilarityTolerance || semanticSimilarity > 1.0 + SimilarityTolerance)
        {
            throw new ArgumentOutOfRangeException(nameof(semanticSimilarity), $"SemanticSimilarity {semanticSimilarity} is outside the allowed range [-1, 1].");
        }

        Id = id;
        ResultId = resultId;
        JobRequirementId = jobRequirementId;
        SemanticSimilarity = semanticSimilarity;
        EvidenceText = evidenceText;
        SourceReference = sourceReference;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public void SetScore(decimal? score)
    {
        if (score.HasValue && (score.Value < 0m || score.Value > 100m))
        {
            throw new ArgumentOutOfRangeException(nameof(score), "Score must be between 0 and 100.");
        }

        Score = score;
    }
}

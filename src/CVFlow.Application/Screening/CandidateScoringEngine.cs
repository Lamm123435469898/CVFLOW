using System;
using System.Collections.Generic;
using System.Linq;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;

namespace CVFlow.Application.Screening;

public class CandidateScoringEngine : ICandidateScoringEngine
{
    public decimal CalculateEvidenceScore(double semanticSimilarity)
    {
        if (double.IsNaN(semanticSimilarity) || double.IsInfinity(semanticSimilarity))
        {
            throw new ArgumentOutOfRangeException(nameof(semanticSimilarity), "SemanticSimilarity must be finite.");
        }

        // normalized = max(0, min(1, SemanticSimilarity))
        var normalized = Math.Max(0.0, Math.Min(1.0, semanticSimilarity));

        // Score = Round(normalized * 100, 2, MidpointRounding.AwayFromZero)
        return Math.Round((decimal)normalized * 100m, 2, MidpointRounding.AwayFromZero);
    }

    public decimal? CalculateOverallScore(
        HardFilterStatus hardFilterStatus,
        IReadOnlyList<MatchEvidence> evidenceList,
        int historicalRequirementCount)
    {
        if (hardFilterStatus == HardFilterStatus.Fail)
        {
            return null;
        }

        if (historicalRequirementCount <= 0)
        {
            throw new InvalidOperationException("Historical requirement count must be strictly positive.");
        }

        if (evidenceList == null)
        {
            throw new InvalidOperationException("Evidence list cannot be null for non-FAIL candidates.");
        }

        if (evidenceList.Count != historicalRequirementCount)
        {
            throw new InvalidOperationException(
                $"Evidence count ({evidenceList.Count}) does not match historical requirement count ({historicalRequirementCount}).");
        }

        var distinctRequirements = evidenceList.Select(e => e.JobRequirementId).Distinct().Count();
        if (distinctRequirements != historicalRequirementCount)
        {
            throw new InvalidOperationException("Duplicate MatchEvidence for the same JobRequirement detected.");
        }

        decimal sum = 0m;
        foreach (var evidence in evidenceList)
        {
            if (!evidence.Score.HasValue)
            {
                throw new InvalidOperationException($"MatchEvidence for requirement {evidence.JobRequirementId} has no calculated Score.");
            }
            sum += evidence.Score.Value;
        }

        return Math.Round(sum / historicalRequirementCount, 2, MidpointRounding.AwayFromZero);
    }
}

using System.Collections.Generic;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;

namespace CVFlow.Application.Screening;

public interface ICandidateScoringEngine
{
    decimal CalculateEvidenceScore(double semanticSimilarity);
    decimal? CalculateOverallScore(HardFilterStatus hardFilterStatus, IReadOnlyList<MatchEvidence> evidenceList, int historicalRequirementCount);
}

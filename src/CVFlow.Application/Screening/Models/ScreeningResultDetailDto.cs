using System;
using System.Collections.Generic;
using CVFlow.Domain.Enums;

namespace CVFlow.Application.Screening.Models;

public record ScreeningResultDetailDto(
    Guid RunId,
    Guid JobId,
    int RequirementVersion,
    Guid CandidateId,
    Guid ResumeId,
    string FullName,
    string Email,
    HardFilterStatus HardRequirementResult,
    decimal? OverallScore,
    int? Rank,
    IReadOnlyList<RequirementReviewDto> Requirements
);

public record RequirementReviewDto(
    Guid JobRequirementId,
    string Category,
    string RequirementText,
    bool IsHardRequirement,
    HardFilterStatus? HardFilterStatus, // null if no evaluation exists
    MatchEvidenceDto? Evidence // null if no evidence exists
);

public record MatchEvidenceDto(
    double SemanticSimilarity,
    decimal? Score,
    string? EvidenceText,
    string? SourceReference
);

using System;
using CVFlow.Domain.Enums;

namespace CVFlow.Application.Screening.Models;

public record ScreeningResultListItemDto(
    Guid RunId,
    Guid JobId,
    int RequirementVersion,
    Guid CandidateId,
    Guid ResumeId,
    string FullName,
    string Email,
    HardFilterStatus HardRequirementResult,
    decimal? OverallScore,
    int? Rank
);

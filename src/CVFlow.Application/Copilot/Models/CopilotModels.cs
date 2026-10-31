using System;
using System.Collections.Generic;

namespace CVFlow.Application.Copilot.Models;

public record CopilotCitationDto(
    Guid JobRequirementId,
    string? Quote,
    string? SourceReference
);

public record CopilotAnalysisResult(
    string Answer,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Gaps,
    IReadOnlyList<CopilotCitationDto> Citations,
    IReadOnlyList<string> SuggestedInterviewQuestions,
    string ContextCoverage
);

public record CopilotPromptContext(
    Guid RunId,
    Guid JobId,
    int RequirementVersion,
    CopilotCandidateContext Candidate,
    IReadOnlyList<CopilotRequirementContext> Requirements,
    decimal? OverallScore = null,
    int? Rank = null,
    CVFlow.Domain.Enums.HardFilterStatus? HardRequirementResult = null
);

public record CopilotCandidateContext(
    Guid CandidateId,
    string FullName,
    string ResumeText
);

public record CopilotRequirementContext(
    Guid JobRequirementId,
    string Category,
    string RequirementText,
    bool IsHardRequirement,
    CVFlow.Domain.Enums.HardFilterStatus? EvaluationStatus,
    CopilotEvidenceContext? Evidence
);

public record CopilotEvidenceContext(
    decimal? Score,
    string? EvidenceText,
    string? SourceReference
);

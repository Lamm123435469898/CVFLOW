using System;
using System.Collections.Generic;
using CVFlow.Application.Copilot.Models;

namespace CVFlow.Api.Models.Copilot;

/// <summary>
/// Safe response representing the Recruiter Copilot analysis result.
/// 
/// Privacy & Security Invariants:
/// - Strictly consultative: does not mutate or decide candidate status.
/// - Ground truths (scores, rank, hard filters) are preserved from verified screening results.
/// - Does not expose internal prompts, raw AI responses, API keys, JWT tokens, or EF entities.
/// </summary>
public sealed class CopilotResponse
{
    /// <summary>The ID of the screening run.</summary>
    public Guid RunId { get; init; }

    /// <summary>The ID of the candidate being evaluated.</summary>
    public Guid CandidateId { get; init; }

    /// <summary>The validated answer or summary provided by the Copilot.</summary>
    public string Answer { get; init; } = string.Empty;

    /// <summary>Key candidate strengths identified from grounded evidence.</summary>
    public IReadOnlyList<string> Strengths { get; init; } = Array.Empty<string>();

    /// <summary>Candidate gaps or concerns relative to job requirements.</summary>
    public IReadOnlyList<string> Gaps { get; init; } = Array.Empty<string>();

    /// <summary>Validated citations linking findings to specific requirements and evidence.</summary>
    public IReadOnlyList<CopilotCitationDto> Citations { get; init; } = Array.Empty<CopilotCitationDto>();

    /// <summary>Suggested follow-up interview questions.</summary>
    public IReadOnlyList<string> SuggestedInterviewQuestions { get; init; } = Array.Empty<string>();

    /// <summary>Context coverage metric (e.g. 'Standard', 'Partial (Resume Truncated)', 'Fallback').</summary>
    public string ContextCoverage { get; init; } = string.Empty;
}

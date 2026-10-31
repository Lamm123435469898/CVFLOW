using CVFlow.Application.AI.Models;
using CVFlow.Application.Copilot.Models;

namespace CVFlow.Application.AI;

public interface IAIService
{
    Task<ExtractedJobRequirementsResult> ExtractJobRequirementsAsync(string jobDescription, CancellationToken cancellationToken);
    Task<ExtractedCandidateProfileResult> ExtractCandidateProfileAsync(string resumeText, CancellationToken cancellationToken);
    Task<CopilotAnalysisResult> GenerateCopilotResponseAsync(CopilotPromptContext context, string? question, CancellationToken cancellationToken = default);
}

using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Copilot.Models;

namespace CVFlow.Application.Copilot.Services;

public interface IRecruiterCopilotService
{
    Task<CopilotAnalysisResult> AskAsync(
        Guid runId,
        Guid candidateId,
        string? question,
        CancellationToken cancellationToken = default);
}

using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Copilot.Models;

namespace CVFlow.Application.Interfaces;

public interface ICopilotContextQueryService
{
    /// <summary>
    /// Retrieves grounded context for a Recruiter Copilot session.
    /// Ensures historical consistency and data minimization.
    /// </summary>
    Task<CopilotPromptContext> GetContextAsync(
        Guid runId,
        Guid candidateId,
        CancellationToken cancellationToken = default);
}

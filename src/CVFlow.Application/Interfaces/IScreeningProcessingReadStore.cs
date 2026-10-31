using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;

namespace CVFlow.Application.Interfaces;

public interface IScreeningProcessingReadStore
{
    Task<ScreeningRun?> GetScreeningRunAsync(Guid screeningRunId, CancellationToken cancellationToken = default);
    Task<Candidate?> GetCandidateAsync(Guid candidateId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Resume>> GetParsedResumesAsync(Guid candidateId, Guid jobId, CancellationToken cancellationToken = default);
}

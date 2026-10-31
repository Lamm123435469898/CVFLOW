using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Enums;

namespace CVFlow.Application.Interfaces;

public interface ICandidateDecisionService
{
    Task<Guid> RecordDecisionAsync(
        Guid jobId,
        Guid candidateId,
        DecisionType decisionType,
        string evidenceSnapshot,
        string? notes = null,
        CancellationToken cancellationToken = default);
}

using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;

namespace CVFlow.Application.Interfaces;

public interface ICandidateDecisionPersistence
{
    Task<CandidateDecision?> GetLatestDecisionAsync(Guid jobId, Guid candidateId, CancellationToken cancellationToken);
    Task<CandidateDecision> RecordDecisionAsync(
        Guid jobId, 
        Guid candidateId, 
        Guid userId, 
        DecisionType decisionType, 
        string? notes, 
        string evidenceSnapshot, 
        CancellationToken cancellationToken);

    Task<bool> HasCandidateBeenScreenedForJobAsync(Guid jobId, Guid candidateId, CancellationToken cancellationToken);
}

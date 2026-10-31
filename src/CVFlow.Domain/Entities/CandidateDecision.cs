using System;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Entities;

public class CandidateDecision
{
    public Guid Id { get; init; }
    public Guid CandidateId { get; init; }
    public Guid JobId { get; init; }
    public Guid UserId { get; init; }
    public DecisionType DecisionType { get; init; }
    public string EvidenceSnapshot { get; init; }
    public string? Notes { get; init; }

    public CandidateDecision(Guid id, Guid candidateId, Guid jobId, Guid userId, DecisionType decisionType, string evidenceSnapshot)
    {
        Id = id;
        CandidateId = candidateId;
        JobId = jobId;
        UserId = userId;
        DecisionType = decisionType;
        EvidenceSnapshot = evidenceSnapshot;
    }
}

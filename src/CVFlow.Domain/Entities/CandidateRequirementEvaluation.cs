using System;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Entities;

public class CandidateRequirementEvaluation
{
    public Guid Id { get; private set; }
    public Guid CandidateScreeningResultId { get; private set; }
    public Guid JobRequirementId { get; private set; }
    public HardFilterStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public CandidateScreeningResult Result { get; private set; } = null!;
    public JobRequirement JobRequirement { get; private set; } = null!;

    private CandidateRequirementEvaluation()
    {
    }

    public CandidateRequirementEvaluation(
        Guid id,
        Guid candidateScreeningResultId,
        Guid jobRequirementId,
        HardFilterStatus status)
    {
        Id = id;
        CandidateScreeningResultId = candidateScreeningResultId;
        JobRequirementId = jobRequirementId;
        Status = status;
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

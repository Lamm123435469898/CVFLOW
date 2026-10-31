using System;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Entities;

public class CandidateScreeningResult
{
    public Guid Id { get; init; }
    public Guid RunId { get; init; }
    public Guid CandidateId { get; init; }
    
    private decimal? _overallScore;
    public decimal? OverallScore 
    { 
        get => _overallScore; 
        set 
        {
            if (value.HasValue && (value.Value < 0m || value.Value > 100m))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "OverallScore must be between 0 and 100.");
            }
            _overallScore = value;
        }
    }
    
    public HardFilterStatus HardRequirementResult { get; set; }
    public int? Rank { get; set; }

    public CandidateScreeningResult(Guid id, Guid runId, Guid candidateId, HardFilterStatus hardRequirementResult)
    {
        Id = id;
        RunId = runId;
        CandidateId = candidateId;
        
        HardRequirementResult = hardRequirementResult;
        OverallScore = null;
    }
}

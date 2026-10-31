using System;

namespace CVFlow.Application.Screening;

public class RequirementSemanticMatch
{
    public Guid JobRequirementId { get; init; }
    public float BestSimilarity { get; init; }
    public int BestResumeChunkIndex { get; init; }
    public string BestResumeChunkContent { get; init; } = string.Empty;
}

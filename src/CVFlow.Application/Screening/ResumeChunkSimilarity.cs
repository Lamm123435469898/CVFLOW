namespace CVFlow.Application.Screening;

public class ResumeChunkSimilarity
{
    public int ChunkIndex { get; init; }
    public string Content { get; init; } = string.Empty;
    public double CosineDistance { get; init; }
}

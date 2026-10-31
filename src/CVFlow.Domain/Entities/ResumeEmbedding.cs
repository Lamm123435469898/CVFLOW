using System;
using System.Collections.Generic;
using System.Linq;

namespace CVFlow.Domain.Entities;

public class ResumeEmbedding
{
    private float[] _embedding = null!;

    public Guid Id { get; private set; }
    public Guid ResumeId { get; private set; }
    public int ChunkIndex { get; private set; }
    public string Content { get; private set; } = null!;
    public IReadOnlyList<float> Embedding => Array.AsReadOnly(_embedding);

    private ResumeEmbedding() { }

    public ResumeEmbedding(Guid id, Guid resumeId, int chunkIndex, string content, float[] embedding)
    {
        if (chunkIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(chunkIndex), "ChunkIndex must be non-negative.");
        }
        
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new ArgumentException("Content cannot be null, empty, or whitespace-only.", nameof(content));
        }

        if (embedding == null)
        {
            throw new ArgumentNullException(nameof(embedding));
        }

        if (embedding.Length != 768)
        {
            throw new ArgumentException($"Embedding must be exactly 768 dimensions, but was {embedding.Length}.", nameof(embedding));
        }

        Id = id;
        ResumeId = resumeId;
        ChunkIndex = chunkIndex;
        Content = content;
        _embedding = embedding.ToArray(); // Defensive copy
    }
}

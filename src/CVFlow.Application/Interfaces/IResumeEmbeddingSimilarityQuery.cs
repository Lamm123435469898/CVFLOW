using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Screening;

namespace CVFlow.Application.Interfaces;

public interface IResumeEmbeddingSimilarityQuery
{
    Task<ResumeChunkSimilarity?> FindBestMatchAsync(
        Guid resumeId,
        float[] queryEmbedding,
        CancellationToken cancellationToken);
}

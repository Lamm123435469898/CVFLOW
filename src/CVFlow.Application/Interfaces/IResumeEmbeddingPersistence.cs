using CVFlow.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CVFlow.Application.Interfaces;

public interface IResumeEmbeddingPersistence
{
    Task ReplaceEmbeddingsAsync(Guid resumeId, IReadOnlyList<ResumeEmbedding> embeddings, CancellationToken cancellationToken);
}

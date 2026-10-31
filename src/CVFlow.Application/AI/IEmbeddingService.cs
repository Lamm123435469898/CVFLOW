using System;
using System.Threading;
using System.Threading.Tasks;

namespace CVFlow.Application.AI;

public interface IEmbeddingService
{
    Task<ReadOnlyMemory<float>> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken);
}

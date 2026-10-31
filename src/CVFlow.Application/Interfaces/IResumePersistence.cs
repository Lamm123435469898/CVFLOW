using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;

namespace CVFlow.Application.Interfaces;

public interface IResumePersistence
{
    Task CreateResumeAndJobAsync(Resume resume, AIProcessingJob job, CancellationToken cancellationToken);
    Task CompleteResumeProcessingAsync(Guid aiProcessingJobId, string claimToken, Resume updatedResume, Candidate newCandidate, System.Collections.Generic.IReadOnlyList<ResumeEmbedding> embeddings, CancellationToken cancellationToken);
    Task<bool> ExistsByFileHashAsync(string fileHash, CancellationToken cancellationToken);
}

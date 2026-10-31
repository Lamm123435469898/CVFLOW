using CVFlow.Domain.Entities;

namespace CVFlow.Application.Interfaces;

public interface IAIProcessingJobRepository
{
    Task EnqueueAsync(AIProcessingJob job, CancellationToken cancellationToken);
    Task<Guid> EnqueueJobAnalysisAsync(AIProcessingJob job, string expectedDescription, CancellationToken cancellationToken);
    Task<AIProcessingJob?> ClaimNextJobAsync(string jobType, string entityType, string claimToken, CancellationToken cancellationToken);
    Task FailJobAsync(Guid processingJobId, string claimToken, string errorMessage, CancellationToken cancellationToken);
    Task RecoverStaleJobsAsync(CancellationToken cancellationToken);
}

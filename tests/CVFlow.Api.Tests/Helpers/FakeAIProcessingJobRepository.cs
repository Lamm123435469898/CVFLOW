using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;

namespace CVFlow.Api.Tests.Helpers;

public class FakeAIProcessingJobRepository : IAIProcessingJobRepository
{
    public readonly List<AIProcessingJob> Jobs = new();

    public Task<Guid> EnqueueJobAnalysisAsync(AIProcessingJob job, string expectedDescription, CancellationToken cancellationToken)
    {
        Jobs.Add(job);
        return Task.FromResult(job.Id);
    }

    public Task EnqueueAsync(AIProcessingJob job, CancellationToken cancellationToken)
    {
        Jobs.Add(job);
        return Task.CompletedTask;
    }

    public Task<AIProcessingJob?> ClaimNextJobAsync(string jobType, string entityType, string claimToken, CancellationToken cancellationToken)
    {
        return Task.FromResult<AIProcessingJob?>(null);
    }

    public Task FailJobAsync(Guid processingJobId, string claimToken, string errorMessage, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    public Task RecoverStaleJobsAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}

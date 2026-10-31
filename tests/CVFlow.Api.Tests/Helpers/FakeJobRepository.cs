using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Jobs;
using CVFlow.Domain.Entities;

namespace CVFlow.Api.Tests.Helpers;

public class FakeJobRepository : IJobRepository
{
    private readonly ConcurrentDictionary<Guid, Job> _jobs = new();

    public Task AddAsync(Job job, CancellationToken cancellationToken)
    {
        _jobs.TryAdd(job.Id, job);
        return Task.CompletedTask;
    }

    public Task<Job?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _jobs.TryGetValue(id, out var job);
        return Task.FromResult(job);
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken)
    {
        return Task.FromResult(_jobs.ContainsKey(id));
    }

    public Task UpdateAsync(Job job, CancellationToken cancellationToken)
    {
        _jobs[job.Id] = job;
        return Task.CompletedTask;
    }
}

using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Jobs;
using CVFlow.Domain.Entities;
using CVFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Jobs;

public class JobRepository : IJobRepository
{
    private readonly CVFlowDbContext _dbContext;

    public JobRepository(CVFlowDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(Job job, CancellationToken cancellationToken)
    {
        await _dbContext.Jobs.AddAsync(job, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<Job?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _dbContext.Jobs.FindAsync(new object[] { id }, cancellationToken);
    }

    public async Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken)
    {
        return await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync(_dbContext.Jobs, j => j.Id == id, cancellationToken);
    }

    public async Task UpdateAsync(Job job, CancellationToken cancellationToken)
    {
        // Callers load through GetByIdAsync in this scope. Update() marks every column
        // modified and can reopen a concurrently closed Job from an old editor snapshot.
        if (_dbContext.Entry(job).State == EntityState.Detached)
            throw new InvalidOperationException("Job updates require the tracked instance loaded by this repository.");
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _dbContext.Entry(job).ReloadAsync(cancellationToken);
    }
}

using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;

namespace CVFlow.Application.Jobs;

public interface IJobRepository
{
    Task AddAsync(Job job, CancellationToken cancellationToken);
    Task<Job?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);
    // Mutate an instance obtained from GetByIdAsync in this scope. Only changed fields
    // are persisted; detached full-row replacements are deliberately unsupported.
    Task UpdateAsync(Job job, CancellationToken cancellationToken);
}

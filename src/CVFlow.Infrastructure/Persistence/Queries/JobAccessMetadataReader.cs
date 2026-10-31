using CVFlow.Application.Auth;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Persistence.Queries;

public sealed class JobAccessMetadataReader : IJobAccessMetadataReader
{
    private readonly CVFlowDbContext _context;

    public JobAccessMetadataReader(CVFlowDbContext context) => _context = context;

    public Task<JobAccessMetadata?> GetJobAsync(Guid jobId, CancellationToken cancellationToken) =>
        _context.Jobs.AsNoTracking().Where(j => j.Id == jobId)
            .Select(j => new JobAccessMetadata(j.Id, j.CreatedBy))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<JobParentMetadata?> GetRunJobIdAsync(Guid runId, CancellationToken cancellationToken) =>
        _context.ScreeningRuns.AsNoTracking().Where(r => r.Id == runId)
            .Select(r => new JobParentMetadata(r.JobId))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<JobParentMetadata?> GetInterviewJobIdAsync(Guid interviewId, CancellationToken cancellationToken) =>
        _context.Interviews.AsNoTracking().Where(i => i.Id == interviewId)
            .Select(i => new JobParentMetadata(i.JobId))
            .SingleOrDefaultAsync(cancellationToken);
}

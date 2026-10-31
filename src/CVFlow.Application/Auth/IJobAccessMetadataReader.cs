namespace CVFlow.Application.Auth;

// A null record means missing Job; a record with null CreatedBy means a legacy Job.
public sealed record JobAccessMetadata(Guid JobId, Guid? CreatedBy);

// Null record means missing Run/Interview; null JobId means an existing orphan.
public sealed record JobParentMetadata(Guid? JobId);

public interface IJobAccessMetadataReader
{
    Task<JobAccessMetadata?> GetJobAsync(Guid jobId, CancellationToken cancellationToken);
    Task<JobParentMetadata?> GetRunJobIdAsync(Guid runId, CancellationToken cancellationToken);
    Task<JobParentMetadata?> GetInterviewJobIdAsync(Guid interviewId, CancellationToken cancellationToken);
}

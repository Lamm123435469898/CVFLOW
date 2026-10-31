using CVFlow.Application.Exceptions;

namespace CVFlow.Application.Auth;

public sealed class JobAccessAuthorizer : IJobAccessAuthorizer
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobAccessMetadataReader _metadata;

    public JobAccessAuthorizer(ICurrentUser currentUser, IJobAccessMetadataReader metadata)
    {
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
    }

    public Guid RequireRecruitmentActor()
    {
        if (!_currentUser.IsAuthenticated)
            throw new RecruitmentAccessException(RecruitmentAccessFailure.Unauthenticated);

        var actorId = _currentUser.UserId;
        if (actorId == Guid.Empty)
            throw new RecruitmentAccessException(RecruitmentAccessFailure.Unauthenticated);

        if (!_currentUser.IsInRole("Admin") && !_currentUser.IsInRole("Recruiter"))
            throw new RecruitmentAccessException(RecruitmentAccessFailure.UnsupportedRole);

        return actorId;
    }

    public async Task RequireJobAccessAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var actorId = RequireRecruitmentActor();
        await RequireExistingJobAsync(jobId, actorId, cancellationToken);
    }

    public async Task<Guid> RequireRunAccessAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        var actorId = RequireRecruitmentActor();
        cancellationToken.ThrowIfCancellationRequested();
        if (runId == Guid.Empty) throw NotFound();
        var parent = await _metadata.GetRunJobIdAsync(runId, cancellationToken);
        var jobId = parent?.JobId;
        if (!jobId.HasValue || jobId.Value == Guid.Empty) throw NotFound();
        await RequireExistingJobAsync(jobId.Value, actorId, cancellationToken);
        return jobId.Value;
    }

    public async Task<Guid> RequireInterviewAccessAsync(Guid interviewId, CancellationToken cancellationToken = default)
    {
        var actorId = RequireRecruitmentActor();
        cancellationToken.ThrowIfCancellationRequested();
        if (interviewId == Guid.Empty) throw NotFound();
        var parent = await _metadata.GetInterviewJobIdAsync(interviewId, cancellationToken);
        var jobId = parent?.JobId;
        if (!jobId.HasValue || jobId.Value == Guid.Empty) throw NotFound();
        await RequireExistingJobAsync(jobId.Value, actorId, cancellationToken);
        return jobId.Value;
    }

    private async Task RequireExistingJobAsync(Guid jobId, Guid actorId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (jobId == Guid.Empty) throw NotFound();
        var job = await _metadata.GetJobAsync(jobId, cancellationToken);
        if (job == null || job.JobId != jobId) throw NotFound();
        if (!_currentUser.IsInRole("Admin") && job.CreatedBy != actorId) throw NotFound();
    }

    private static RecruitmentAccessException NotFound() =>
        new(RecruitmentAccessFailure.ResourceNotFound);
}

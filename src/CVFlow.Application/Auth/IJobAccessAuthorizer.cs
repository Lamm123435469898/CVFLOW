namespace CVFlow.Application.Auth;

public interface IJobAccessAuthorizer
{
    Guid RequireRecruitmentActor();
    Task RequireJobAccessAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<Guid> RequireRunAccessAsync(Guid runId, CancellationToken cancellationToken = default);
    Task<Guid> RequireInterviewAccessAsync(Guid interviewId, CancellationToken cancellationToken = default);
}

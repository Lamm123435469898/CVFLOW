using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Auth;

namespace CVFlow.Infrastructure.Tests;

/// <summary>
/// Test-only permissive authorizer for tests that exercise logic downstream of authorization.
/// Authorization enforcement itself is covered by the dedicated authorization test suites.
/// </summary>
public sealed class AllowAllJobAccessAuthorizer : IJobAccessAuthorizer
{
    public Guid ActorId { get; set; } = Guid.NewGuid();
    public Guid RunJobId { get; set; }
    public Guid RequireRecruitmentActor() => ActorId;

    public Task RequireJobAccessAsync(Guid jobId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<Guid> RequireRunAccessAsync(Guid runId, CancellationToken cancellationToken = default) =>
        Task.FromResult(RunJobId);

    public Task<Guid> RequireInterviewAccessAsync(Guid interviewId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Guid.NewGuid());
}

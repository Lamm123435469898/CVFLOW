using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Jobs;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using CVFlow.Application.AI.Models;
using CVFlow.Application.Exceptions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence;

[Collection("PostgreSQL Integration")]
public class JobUpdateIsolationIntegrationTests : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        Assert.True(PostgreSqlTestDatabase.IsOwnedVerificationTarget(new NpgsqlConnectionStringBuilder(TestConnectionHelper.GetConnectionString()),
            Environment.GetEnvironmentVariable("CVFLOW_TEST_SESSION")));
        await PostgreSqlTestDatabase.ResetAsync();
    }
    public Task DisposeAsync() => Task.CompletedTask;
    private static CVFlowDbContext Context() => TestConnectionHelper.CreateContext();
    private static async Task<(Guid Job, Guid Owner)> Seed()
    {
        await using var db = Context(); var owner = Guid.NewGuid(); var id = Guid.NewGuid();
        db.Users.Add(new User { Id = owner, Email = "synthetic-owner@example.invalid", PasswordHash = "not-a-credential", Role = UserRole.Recruiter });
        await db.SaveChangesAsync(); db.Jobs.Add(new Job(id, "Original title") { CreatedBy = owner, Description = "Original JD", Status = JobStatus.Published });
        await db.SaveChangesAsync(); return (id, owner);
    }

    [Fact]
    public async Task StaleDetailsEditor_CannotReopenConcurrentlyClosedJob_AndReloadsCanonicalStatus()
    {
        var seed = await Seed(); await using var editor = Context(); var repository = new JobRepository(editor);
        var stale = (await repository.GetByIdAsync(seed.Job, CancellationToken.None))!;
        await using (var closer = Context())
        {
            var other = new JobRepository(closer); var latest = (await other.GetByIdAsync(seed.Job, CancellationToken.None))!;
            latest.Status = JobStatus.Closed; await other.UpdateAsync(latest, CancellationToken.None);
        }
        stale.Title = "Edited title"; stale.Description = "Edited private JD";
        await repository.UpdateAsync(stale, CancellationToken.None);
        Assert.Equal(JobStatus.Closed, stale.Status);
        await using var verify = Context(); var durable = await verify.Jobs.AsNoTracking().SingleAsync();
        Assert.Equal(JobStatus.Closed, durable.Status); Assert.Equal("Edited title", durable.Title); Assert.Equal(seed.Owner, durable.CreatedBy);
    }

    [Fact]
    public async Task StaleStatusWriter_DoesNotEraseNewerDetailsOrCreator()
    {
        var seed = await Seed(); await using var statusScope = Context(); var statusRepository = new JobRepository(statusScope);
        var stale = (await statusRepository.GetByIdAsync(seed.Job, CancellationToken.None))!;
        await using (var editor = Context())
        {
            var repository = new JobRepository(editor); var latest = (await repository.GetByIdAsync(seed.Job, CancellationToken.None))!;
            latest.Title = "Newer title"; latest.Department = "New department"; latest.Description = "Newer JD";
            await repository.UpdateAsync(latest, CancellationToken.None);
        }
        stale.Status = JobStatus.Closed; await statusRepository.UpdateAsync(stale, CancellationToken.None);
        Assert.Equal("Newer title", stale.Title);
        await using var verify = Context(); var durable = await verify.Jobs.AsNoTracking().SingleAsync();
        Assert.Equal(JobStatus.Closed, durable.Status); Assert.Equal("Newer JD", durable.Description);
        Assert.Equal("New department", durable.Department); Assert.Equal(seed.Owner, durable.CreatedBy);
    }

    [Fact]
    public async Task DetachedFullRowReplacement_IsRejectedWithoutMutation()
    {
        var seed = await Seed();
        await using (var caller = Context())
            await Assert.ThrowsAsync<InvalidOperationException>(() => new JobRepository(caller).UpdateAsync(
                new Job(seed.Job, "Untrusted replacement") { CreatedBy = Guid.NewGuid(), Status = JobStatus.Draft }, CancellationToken.None));
        await using var verify = Context(); var durable = await verify.Jobs.AsNoTracking().SingleAsync();
        Assert.Equal(seed.Owner, durable.CreatedBy); Assert.Equal("Original title", durable.Title); Assert.Equal(JobStatus.Published, durable.Status);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task AnalysisCompletion_UsesFreshLockedDescriptionAndExactJobType(bool editedDuringProviderCall, bool wrongJobType)
    {
        var seed = await Seed(); var queueId = Guid.NewGuid();
        await using (var setup = Context())
        {
            setup.AIProcessingJobs.Add(new AIProcessingJob(queueId, AIProcessingEntityType.Job, seed.Job,
                wrongJobType ? "ProcessResume" : "AnalyzeJobDescription", "{}")
            { Status = AIProcessingJobStatus.Processing, ClaimToken = "analysis-generation", ClaimedAt = DateTimeOffset.UtcNow });
            await setup.SaveChangesAsync();
        }
        await using var analysis = Context();
        // Deliberately retain the old tracked Job, as the real worker does during its provider call.
        var observed = (await new JobRepository(analysis).GetByIdAsync(seed.Job, CancellationToken.None))!;
        if (editedDuringProviderCall)
        {
            await using var editor = Context(); var repository = new JobRepository(editor);
            var latest = (await repository.GetByIdAsync(seed.Job, CancellationToken.None))!;
            latest.Description = "New JD while provider was running"; await repository.UpdateAsync(latest, CancellationToken.None);
        }
        var completion = new JobRequirementPersistence(analysis).CompleteJobAndSaveRequirementsAsync(queueId, seed.Job,
            "analysis-generation", observed.Description, new[] { new ExtractedJobRequirementDto("Skills", "Synthetic criterion", false) }, CancellationToken.None);
        if (editedDuringProviderCall) await Assert.ThrowsAsync<ConcurrencyConflictException>(() => completion); else await completion;
        await using var verify = Context(); var queue = await verify.AIProcessingJobs.AsNoTracking().SingleAsync();
        var committed = !editedDuringProviderCall && !wrongJobType;
        Assert.Equal(committed ? 1 : 0, await verify.JobRequirements.CountAsync());
        Assert.Equal(committed ? AIProcessingJobStatus.Completed : AIProcessingJobStatus.Processing, queue.Status);
        Assert.Equal(committed ? null : "analysis-generation", queue.ClaimToken);
        if (committed) Assert.Null(queue.ClaimedAt);
    }
}

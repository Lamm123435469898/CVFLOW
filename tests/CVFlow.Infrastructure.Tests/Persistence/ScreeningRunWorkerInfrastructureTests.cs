using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Screening.Models;
using CVFlow.Domain.Constants;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence;

[Collection("PostgreSQL Integration")]
public class ScreeningRunWorkerInfrastructureTests : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await PostgreSqlTestDatabase.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private CVFlowDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .Options;
        return new CVFlowDbContext(options);
    }

    private async Task<(Guid jobId, Guid screeningRunId, Guid aiProcessingJobId)> SetupScreeningRunAsync()
    {
        using var ctx = CreateContext();
        var jobId = Guid.NewGuid();
        ctx.Jobs.Add(new Job(jobId, "Test Job"));

        var screeningRunId = Guid.NewGuid();
        var screeningRun = new ScreeningRun(screeningRunId, jobId, 1);
        ctx.ScreeningRuns.Add(screeningRun);

        var aiProcessingJobId = Guid.NewGuid();
        var aiJob = new AIProcessingJob(
            aiProcessingJobId,
            AIProcessingEntityType.ScreeningRun,
            screeningRunId,
            AIJobTypes.ProcessScreeningRun,
            "{ \"candidateIds\": [] }"
        );
        ctx.AIProcessingJobs.Add(aiJob);

        await ctx.SaveChangesAsync();

        return (jobId, screeningRunId, aiProcessingJobId);
    }

    [Fact]
    public async Task ClaimNextJobAsync_ClaimsProcessScreeningRun_Successfully()
    {
        await SetupScreeningRunAsync();

        using var ctx = CreateContext();
        var repo = new AIProcessingJobRepository(ctx);
        var claimToken = Guid.NewGuid().ToString();

        var job = await repo.ClaimNextJobAsync(AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), claimToken, CancellationToken.None);

        Assert.NotNull(job);
        Assert.Equal(AIJobTypes.ProcessScreeningRun, job.JobType);
        Assert.Equal(AIProcessingEntityType.ScreeningRun, job.EntityType);
        Assert.Equal(claimToken, job.ClaimToken);
        Assert.Equal(AIProcessingJobStatus.Processing, job.Status);
    }

    [Fact]
    public async Task ClaimNextJobAsync_ScreeningClaimDoesNotStealProcessResume()
    {
        using var setupCtx = CreateContext();
        var resumeJobId = Guid.NewGuid();
        var resumeId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        setupCtx.Candidates.Add(new Candidate(candidateId, "Test Candidate", "test@example.com"));
        setupCtx.Jobs.Add(new Job(resumeJobId, "Resume Job"));
        setupCtx.Resumes.Add(new Resume(resumeId, resumeJobId, candidateId, "resume.pdf", "resumes/resume.pdf", "hash123"));
        setupCtx.AIProcessingJobs.Add(new AIProcessingJob(resumeJobId, AIProcessingEntityType.Resume, resumeId, AIJobTypes.ProcessResume, "{}"));
        await setupCtx.SaveChangesAsync();

        using var ctx = CreateContext();
        var repo = new AIProcessingJobRepository(ctx);
        var claimToken = Guid.NewGuid().ToString();

        var job = await repo.ClaimNextJobAsync(AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), claimToken, CancellationToken.None);

        Assert.Null(job);
    }

    [Fact]
    public async Task ConcurrentClaims_CannotObtainSameJob()
    {
        await SetupScreeningRunAsync();

        var task1 = Task.Run(async () =>
        {
            using var ctx = CreateContext();
            var repo = new AIProcessingJobRepository(ctx);
            return await repo.ClaimNextJobAsync(AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), Guid.NewGuid().ToString(), CancellationToken.None);
        });

        var task2 = Task.Run(async () =>
        {
            using var ctx = CreateContext();
            var repo = new AIProcessingJobRepository(ctx);
            return await repo.ClaimNextJobAsync(AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), Guid.NewGuid().ToString(), CancellationToken.None);
        });

        var results = await Task.WhenAll(task1, task2);

        Assert.True((results[0] != null && results[1] == null) || (results[0] == null && results[1] != null), "Exactly one worker should claim the job");
    }

    [Fact]
    public async Task FailJobAsync_WithRetriesRemaining_SetsPending()
    {
        var (_, srId, aiJobId) = await SetupScreeningRunAsync();
        
        using var ctx = CreateContext();
        var repo = new AIProcessingJobRepository(ctx);
        var claimToken = Guid.NewGuid().ToString();
        await repo.ClaimNextJobAsync(AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), claimToken, CancellationToken.None);

        await repo.FailJobAsync(aiJobId, claimToken, "Error", CancellationToken.None);

        using var verifyCtx = CreateContext();
        var aiJob = await verifyCtx.AIProcessingJobs.FindAsync(aiJobId);
        var sr = await verifyCtx.ScreeningRuns.FindAsync(srId);

        Assert.Equal(AIProcessingJobStatus.Pending, aiJob!.Status);
        Assert.Equal(1, aiJob.RetryCount);
        Assert.Null(aiJob.ClaimToken);
        Assert.Equal(ScreeningRunStatus.Pending, sr!.Status);
    }

    [Fact]
    public async Task FailJobAsync_WithMaxRetries_SetsDLQAndFailed()
    {
        var (_, srId, aiJobId) = await SetupScreeningRunAsync();
        
        using var setupCtx = CreateContext();
        var aiJobSetup = await setupCtx.AIProcessingJobs.FindAsync(aiJobId);
        aiJobSetup!.RetryCount = 2; // Next retry will be 3 (DLQ)
        await setupCtx.SaveChangesAsync();

        using var ctx = CreateContext();
        var repo = new AIProcessingJobRepository(ctx);
        var claimToken = Guid.NewGuid().ToString();
        await repo.ClaimNextJobAsync(AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), claimToken, CancellationToken.None);

        await repo.FailJobAsync(aiJobId, claimToken, "Fatal Error", CancellationToken.None);

        using var verifyCtx = CreateContext();
        var aiJob = await verifyCtx.AIProcessingJobs.FindAsync(aiJobId);
        var sr = await verifyCtx.ScreeningRuns.FindAsync(srId);

        Assert.Equal(AIProcessingJobStatus.DLQ, aiJob!.Status);
        Assert.Equal(ScreeningRunStatus.Failed, sr!.Status);
    }

    [Fact]
    public async Task FailJobAsync_StaleClaimToken_CannotMutateReclaimedJob()
    {
        var (_, srId, aiJobId) = await SetupScreeningRunAsync();
        
        using var ctx = CreateContext();
        var repo = new AIProcessingJobRepository(ctx);
        var claimToken = Guid.NewGuid().ToString();
        await repo.ClaimNextJobAsync(AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), claimToken, CancellationToken.None);

        // Another worker somehow gets it (e.g. stale recovery)
        var newClaimToken = Guid.NewGuid().ToString();
        using var stealCtx = CreateContext();
        await stealCtx.Database.ExecuteSqlAsync($"UPDATE ai_processing_jobs SET claim_token = {newClaimToken} WHERE id = {aiJobId}");

        // Stale worker tries to fail job
        await repo.FailJobAsync(aiJobId, claimToken, "Error", CancellationToken.None);

        // Verify state is unchanged by stale worker (retry count is still 0)
        using var verifyCtx = CreateContext();
        var aiJob = await verifyCtx.AIProcessingJobs.FindAsync(aiJobId);
        Assert.Equal(0, aiJob!.RetryCount);
    }

    [Fact]
    public async Task RecoverStaleJobsAsync_WithRetriesRemaining_SetsPending()
    {
        var (_, srId, aiJobId) = await SetupScreeningRunAsync();
        
        using var setupCtx = CreateContext();
        var repoSetup = new AIProcessingJobRepository(setupCtx);
        var claimToken = Guid.NewGuid().ToString();
        await repoSetup.ClaimNextJobAsync(AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), claimToken, CancellationToken.None);
        
        // Force it to be stale
        await setupCtx.Database.ExecuteSqlAsync($"UPDATE ai_processing_jobs SET claimed_at = claimed_at - interval '20 minutes' WHERE id = {aiJobId}");

        using var ctx = CreateContext();
        var repo = new AIProcessingJobRepository(ctx);
        await repo.RecoverStaleJobsAsync(CancellationToken.None);

        using var verifyCtx = CreateContext();
        var aiJob = await verifyCtx.AIProcessingJobs.FindAsync(aiJobId);
        var sr = await verifyCtx.ScreeningRuns.FindAsync(srId);

        Assert.Equal(AIProcessingJobStatus.Pending, aiJob!.Status);
        Assert.Equal(ScreeningRunStatus.Pending, sr!.Status);
    }

    [Fact]
    public async Task RecoverStaleJobsAsync_WithMaxRetries_SetsDLQ()
    {
        var (_, srId, aiJobId) = await SetupScreeningRunAsync();
        
        using var setupCtx = CreateContext();
        var repoSetup = new AIProcessingJobRepository(setupCtx);
        var claimToken = Guid.NewGuid().ToString();
        await repoSetup.ClaimNextJobAsync(AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), claimToken, CancellationToken.None);
        
        // Force it to be stale and at max retries
        await setupCtx.Database.ExecuteSqlAsync($"UPDATE ai_processing_jobs SET claimed_at = claimed_at - interval '20 minutes', retry_count = 2 WHERE id = {aiJobId}");

        using var ctx = CreateContext();
        var repo = new AIProcessingJobRepository(ctx);
        await repo.RecoverStaleJobsAsync(CancellationToken.None);

        using var verifyCtx = CreateContext();
        var aiJob = await verifyCtx.AIProcessingJobs.FindAsync(aiJobId);
        var sr = await verifyCtx.ScreeningRuns.FindAsync(srId);

        Assert.Equal(AIProcessingJobStatus.DLQ, aiJob!.Status);
        Assert.Equal(ScreeningRunStatus.Failed, sr!.Status);
    }
}

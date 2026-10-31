using System;
using System.Threading.Tasks;
using CVFlow.Domain.Constants;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence;

[Collection("PostgreSQL Integration")]
public class ScreeningFinalizationIntegrationTests : IAsyncLifetime
{
    private CVFlowDbContext _context = null!;
    private ScreeningRunPersistence _sut = null!;

    public async Task InitializeAsync()
    {
        await PostgreSqlTestDatabase.ResetAsync();
        
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .Options;
        _context = new CVFlowDbContext(options);
        _sut = new ScreeningRunPersistence(_context);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
    }

    [Fact]
    public async Task CompleteScreeningRunAndJobAsync_Successful_CompletesBothAtomically()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Test Title") { Description = "Desc", Department = "Comp" };
        _context.Jobs.Add(job);
        await _context.SaveChangesAsync();

        var screeningRunId = Guid.NewGuid();
        var run = new ScreeningRun(screeningRunId, jobId, 1);
        run.Status = ScreeningRunStatus.Processing;

        var processJobId = Guid.NewGuid();
        var aiJob = new AIProcessingJob(
            processJobId,
            AIProcessingEntityType.ScreeningRun,
            screeningRunId,
            AIJobTypes.ProcessScreeningRun,
            "{\"candidateIds\":[]}"
        );
        aiJob.Status = AIProcessingJobStatus.Processing;
        aiJob.ClaimToken = "test-token";

        await _sut.SaveScreeningRunAndJobAsync(run, aiJob);

        // Act
        await _sut.CompleteScreeningRunAndJobAsync(screeningRunId, processJobId, "test-token");

        // Assert
        await using var verifyContext = new CVFlowDbContext(
            new DbContextOptionsBuilder<CVFlowDbContext>().UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()).Options);
            
        var savedRun = await verifyContext.ScreeningRuns.FindAsync(screeningRunId);
        Assert.NotNull(savedRun);
        Assert.Equal(ScreeningRunStatus.Completed, savedRun.Status);

        var savedJob = await verifyContext.AIProcessingJobs.FindAsync(processJobId);
        Assert.NotNull(savedJob);
        Assert.Equal(AIProcessingJobStatus.Completed, savedJob.Status);
        Assert.Null(savedJob.ClaimToken);
    }

    [Fact]
    public async Task CompleteScreeningRunAndJobAsync_WrongToken_ThrowsAndMutatesNothing()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Test Title") { Description = "Desc", Department = "Comp" };
        _context.Jobs.Add(job);
        await _context.SaveChangesAsync();

        var screeningRunId = Guid.NewGuid();
        var run = new ScreeningRun(screeningRunId, jobId, 1);
        run.Status = ScreeningRunStatus.Processing;

        var processJobId = Guid.NewGuid();
        var aiJob = new AIProcessingJob(
            processJobId,
            AIProcessingEntityType.ScreeningRun,
            screeningRunId,
            AIJobTypes.ProcessScreeningRun,
            "{\"candidateIds\":[]}"
        );
        aiJob.Status = AIProcessingJobStatus.Processing;
        aiJob.ClaimToken = "test-token";

        await _sut.SaveScreeningRunAndJobAsync(run, aiJob);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => 
            _sut.CompleteScreeningRunAndJobAsync(screeningRunId, processJobId, "wrong-token"));

        // Verify no mutation
        await using var verifyContext = new CVFlowDbContext(
            new DbContextOptionsBuilder<CVFlowDbContext>().UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()).Options);
            
        var savedRun = await verifyContext.ScreeningRuns.FindAsync(screeningRunId);
        Assert.NotNull(savedRun);
        Assert.Equal(ScreeningRunStatus.Processing, savedRun.Status);

        var savedJob = await verifyContext.AIProcessingJobs.FindAsync(processJobId);
        Assert.NotNull(savedJob);
        Assert.Equal(AIProcessingJobStatus.Processing, savedJob.Status);
        Assert.Equal("test-token", savedJob.ClaimToken);
    }
    // Source prepared only in MP sprint 1. Requires separate isolated PostgreSQL/reset authorization.
    [Theory]
    [InlineData("success")]
    [InlineData("stale-token")]
    [InlineData("later-candidate-fk-failure")]
    public async Task CompleteBatch_OwnershipAndRollback(string scenario)
    {
        var job = new Job(Guid.NewGuid(), "Synthetic batch") { Description = "Fictional", Department = "Test" };
        var first = new Candidate(Guid.NewGuid(), "Synthetic first", "first@example.invalid");
        var second = new Candidate(Guid.NewGuid(), "Synthetic second", "second@example.invalid");
        _context.Jobs.Add(job);
        _context.Candidates.Add(first);
        if (scenario != "later-candidate-fk-failure") _context.Candidates.Add(second);
        await _context.SaveChangesAsync();
        var run = new ScreeningRun(Guid.NewGuid(), job.Id, 1) { Status = ScreeningRunStatus.Processing };
        var queue = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.ScreeningRun, run.Id,
            AIJobTypes.ProcessScreeningRun, System.Text.Json.JsonSerializer.Serialize(new { candidateIds = new[] { first.Id, second.Id } }))
            { Status = AIProcessingJobStatus.Processing, ClaimToken = "current-synthetic-generation" };
        await _sut.SaveScreeningRunAndJobAsync(run, queue);
        var batch = new[] { first, second }.Select((candidate, index) =>
            new CVFlow.Application.Interfaces.ScreeningCandidateWrite(
                new CandidateScreeningResult(Guid.NewGuid(), run.Id, candidate.Id, HardFilterStatus.Pass)
                    { OverallScore = 80m, Rank = index + 1 },
                Array.Empty<CandidateRequirementEvaluation>(), Array.Empty<MatchEvidence>())).ToArray();
        var token = scenario == "stale-token" ? "old-synthetic-generation" : queue.ClaimToken!;
        if (scenario == "success")
            await _sut.CompleteScreeningBatchAsync(run.Id, queue.Id, token, batch);
        else if (scenario == "stale-token")
            await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.CompleteScreeningBatchAsync(run.Id, queue.Id, token, batch));
        else
            await Assert.ThrowsAsync<DbUpdateException>(() => _sut.CompleteScreeningBatchAsync(run.Id, queue.Id, token, batch));

        await using var verify = new CVFlowDbContext(new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()).Options);
        var results = await verify.CandidateScreeningResults.Where(r => r.RunId == run.Id).ToListAsync();
        Assert.Equal(scenario == "success" ? 2 : 0, results.Count);
        Assert.Equal(scenario == "success" ? ScreeningRunStatus.Completed : ScreeningRunStatus.Processing,
            (await verify.ScreeningRuns.FindAsync(run.Id))!.Status);
        Assert.Equal(scenario == "success" ? AIProcessingJobStatus.Completed : AIProcessingJobStatus.Processing,
            (await verify.AIProcessingJobs.FindAsync(queue.Id))!.Status);
        if (scenario == "success") Assert.Equal(new[] { 1, 2 }, results.Select(r => r.Rank!.Value).OrderBy(x => x));
    }}

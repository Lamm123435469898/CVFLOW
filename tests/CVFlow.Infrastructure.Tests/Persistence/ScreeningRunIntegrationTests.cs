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
public class ScreeningRunIntegrationTests : IAsyncLifetime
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
    public async Task SaveScreeningRunAndJobAsync_Successful_PersistsBothAtomically()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Test Title") { Description = "Desc", Department = "Comp" };
        _context.Jobs.Add(job);
        await _context.SaveChangesAsync();

        var screeningRunId = Guid.NewGuid();
        var run = new ScreeningRun(screeningRunId, jobId, 1);

        var processJobId = Guid.NewGuid();
        var aiJob = new AIProcessingJob(
            processJobId,
            AIProcessingEntityType.ScreeningRun,
            screeningRunId,
            AIJobTypes.ProcessScreeningRun,
            "{\"candidateIds\":[]}"
        );

        // Act
        await _sut.SaveScreeningRunAndJobAsync(run, aiJob);

        // Assert - Use a fresh DbContext to verify durable state
        await using var verifyContext = new CVFlowDbContext(
            new DbContextOptionsBuilder<CVFlowDbContext>().UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()).Options);
            
        var savedRun = await verifyContext.ScreeningRuns.FindAsync(screeningRunId);
        Assert.NotNull(savedRun);
        Assert.Equal(jobId, savedRun.JobId);
        Assert.Equal(ScreeningRunStatus.Pending, savedRun.Status);

        var savedJob = await verifyContext.AIProcessingJobs.FindAsync(processJobId);
        Assert.NotNull(savedJob);
        Assert.Equal(AIProcessingEntityType.ScreeningRun, savedJob.EntityType);
        Assert.Equal(screeningRunId, savedJob.EntityId);
    }

    [Fact]
    public async Task SaveScreeningRunAndJobAsync_CalledTwice_CreatesDistinctRuns()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Test Title") { Description = "Desc", Department = "Comp" };
        _context.Jobs.Add(job);
        await _context.SaveChangesAsync();

        var screeningRunId1 = Guid.NewGuid();
        var run1 = new ScreeningRun(screeningRunId1, jobId, 1);
        var aiJob1 = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.ScreeningRun, screeningRunId1, AIJobTypes.ProcessScreeningRun, "{}");

        var screeningRunId2 = Guid.NewGuid();
        var run2 = new ScreeningRun(screeningRunId2, jobId, 2);
        var aiJob2 = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.ScreeningRun, screeningRunId2, AIJobTypes.ProcessScreeningRun, "{}");

        // Act
        await _sut.SaveScreeningRunAndJobAsync(run1, aiJob1);
        await _sut.SaveScreeningRunAndJobAsync(run2, aiJob2);

        // Assert - Use a fresh DbContext
        await using var verifyContext = new CVFlowDbContext(
            new DbContextOptionsBuilder<CVFlowDbContext>().UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()).Options);
            
        var runs = await verifyContext.ScreeningRuns.ToListAsync();
        Assert.Equal(2, runs.Count);
        
        var savedRun1 = await verifyContext.ScreeningRuns.FindAsync(screeningRunId1);
        Assert.NotNull(savedRun1);
        Assert.Equal(1, savedRun1.RequirementVersion);

        var savedRun2 = await verifyContext.ScreeningRuns.FindAsync(screeningRunId2);
        Assert.NotNull(savedRun2);
        Assert.Equal(2, savedRun2.RequirementVersion);

        var aiJobs = await verifyContext.AIProcessingJobs.ToListAsync();
        Assert.Equal(2, aiJobs.Count);
    }

    [Fact]
    public async Task SaveScreeningRunAndJobAsync_TransactionFails_RollsBackBoth()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Test Title") { Description = "Desc", Department = "Comp" };
        _context.Jobs.Add(job);
        await _context.SaveChangesAsync();

        var screeningRunId = Guid.NewGuid();
        var run = new ScreeningRun(screeningRunId, jobId, 1);

        // Force a constraint violation by setting an invalid EntityType (length violation or invalid constraint)
        // Or duplicate the AIProcessingJob ID that already exists. Let's just create an AIProcessingJob with a duplicate ID.
        var aiJobId = Guid.NewGuid();
        var aiJob = new AIProcessingJob(aiJobId, AIProcessingEntityType.ScreeningRun, screeningRunId, AIJobTypes.ProcessScreeningRun, "{}");
        var existingJob = new AIProcessingJob(aiJobId, AIProcessingEntityType.Job, Guid.NewGuid(), AIJobTypes.AnalyzeJobDescription, "{}");
        _context.AIProcessingJobs.Add(existingJob);
        await _context.SaveChangesAsync();

        // Act
        // This should fail when saving aiJob due to duplicate key constraint, rolling back the ScreeningRun
        await Assert.ThrowsAnyAsync<Exception>(async () => await _sut.SaveScreeningRunAndJobAsync(run, aiJob));

        // Assert - Use a fresh DbContext
        await using var verifyContext = new CVFlowDbContext(
            new DbContextOptionsBuilder<CVFlowDbContext>().UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()).Options);
            
        var runs = await verifyContext.ScreeningRuns.ToListAsync();
        Assert.DoesNotContain(runs, r => r.Id == screeningRunId);
        
        // AIProcessingJobs count should be 1 (the one we seeded), not 2
        var aiJobs = await verifyContext.AIProcessingJobs.ToListAsync();
        Assert.DoesNotContain(aiJobs, j => j.EntityId == screeningRunId);
    }

    [Fact]
    public async Task PrintDatabaseIdentity()
    {
        await using var verifyContext = new CVFlowDbContext(
            new DbContextOptionsBuilder<CVFlowDbContext>().UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()).Options);
        
        var conn = (Npgsql.NpgsqlConnection)verifyContext.Database.GetDbConnection();
        await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT current_database(), current_user, inet_server_port()";
        using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            var db = reader.GetString(0);
            var user = reader.GetString(1);
            var port = reader.GetInt32(2);
            System.IO.File.WriteAllText("D:\\CVFlow\\db_identity.txt", $"{db},{user},{port}");
        }
    }
}

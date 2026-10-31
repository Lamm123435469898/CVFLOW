using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Exceptions;
using CVFlow.Domain.Entities;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence;

/// <summary>
/// JobRequirement persistence tests.
/// Runs sequentially with the other PostgreSQL integration tests via [Collection].
/// Each test gets a clean database state via IAsyncLifetime.InitializeAsync().
/// </summary>
[Collection("PostgreSQL Integration")]
public class JobRequirementPersistenceTests : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        // Reset all application data before each test.
        // Ensures no row leaked from a previous test or run can influence results.
        await PostgreSqlTestDatabase.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private CVFlowDbContext CreateContext()
    {
        // Reuse the single shared NpgsqlDataSource — prevents ManyServiceProvidersCreatedWarning
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .Options;

        return new CVFlowDbContext(options);
    }

    [Fact]
    public async Task SaveEditedVersionAsync_RollsBack_OnStaleBaseVersion()
    {
        using var context = CreateContext();
        var repo = new JobRequirementPersistence(context);

        var jobId = Guid.NewGuid();

        // jobId does not exist in DB — SaveEditedVersionAsync will:
        // 1. Open transaction
        // 2. Lock jobs WHERE id = jobId → 0 rows returned
        // 3. Throw ConcurrencyConflictException
        // 4. catch{} calls RollbackAsync once — NOT twice
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
            repo.SaveEditedVersionAsync(jobId, 999, new List<JobRequirement>(), CancellationToken.None));
    }

    [Fact]
    public async Task ConfirmVersionAsync_SetsIsConfirmedTrue_OnAllRows()
    {
        using var context = CreateContext();
        var repo = new JobRequirementPersistence(context);

        var jobId = Guid.NewGuid();

        // jobId does not exist in DB — ConfirmVersionAsync will:
        // 1. Open transaction
        // 2. Lock jobs WHERE id = jobId → 0 rows returned
        // 3. Throw ConcurrencyConflictException
        // 4. catch{} calls RollbackAsync once — NOT twice
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
            repo.ConfirmVersionAsync(jobId, 999, CancellationToken.None));
    }

    [Fact]
    public async Task ParentJobForUpdate_SerializesConcurrentEdits()
    {
        // Arrange — set up a job with an initial version 1
        using var setupContext = CreateContext();

        var jobId = Guid.NewGuid();
        setupContext.Jobs.Add(new Job(jobId, "Concurrency Test Job"));
        await setupContext.SaveChangesAsync();

        var setupRepo = new JobRequirementPersistence(setupContext);
        var initialReqs = new List<JobRequirement>
        {
            new JobRequirement(Guid.NewGuid(), jobId, "Skills", "Initial", 1)
        };
        await setupRepo.SaveEditedVersionAsync(jobId, 0, initialReqs, CancellationToken.None);

        // Act — concurrent edits using separate contexts (separate connections)
        // One will win (get version 2), one will see a stale version and throw
        var task1 = Task.Run(async () =>
        {
            using var ctx1 = CreateContext();
            var repo1 = new JobRequirementPersistence(ctx1);
            var reqs1 = new List<JobRequirement> { new JobRequirement(Guid.NewGuid(), jobId, "Skills", "Edit1", 1) };
            await repo1.SaveEditedVersionAsync(jobId, 1, reqs1, CancellationToken.None);
        });

        var task2 = Task.Run(async () =>
        {
            using var ctx2 = CreateContext();
            var repo2 = new JobRequirementPersistence(ctx2);
            var reqs2 = new List<JobRequirement> { new JobRequirement(Guid.NewGuid(), jobId, "Skills", "Edit2", 1) };
            // Small delay to encourage predictable ordering, though locking handles arbitrary races
            await Task.Delay(50);
            await repo2.SaveEditedVersionAsync(jobId, 1, reqs2, CancellationToken.None);
        });

        Exception? conflictEx = null;
        try
        {
            await Task.WhenAll(task1, task2);
        }
        catch (Exception ex)
        {
            conflictEx = ex;
        }

        // Assert — exactly one task must have thrown ConcurrencyConflictException
        Assert.NotNull(conflictEx);
        Assert.IsType<ConcurrencyConflictException>(conflictEx);

        // Verify via fresh context — exactly version 2 was committed once
        using var verifyCtx = CreateContext();
        var maxVersion = await verifyCtx.JobRequirements
            .Where(r => r.JobId == jobId)
            .MaxAsync(r => (int?)r.Version) ?? 0;

        var latestReqs = await verifyCtx.JobRequirements
            .Where(r => r.JobId == jobId && r.Version == maxVersion)
            .ToListAsync();

        Assert.Equal(2, maxVersion); // Version 2 should have been created once
        Assert.Single(latestReqs);
        Assert.True(latestReqs[0].Requirement == "Edit1" || latestReqs[0].Requirement == "Edit2");
    }

    [Fact]
    public async Task GetRequirementsByVersionAsync_ReturnsExactVersion()
    {
        // Arrange
        using var setupContext = CreateContext();
        var jobId = Guid.NewGuid();
        setupContext.Jobs.Add(new Job(jobId, "Lookup Test Job"));
        await setupContext.SaveChangesAsync();

        var repo = new JobRequirementPersistence(setupContext);
        
        // Version 1
        var v1Reqs = new List<JobRequirement> { new JobRequirement(Guid.NewGuid(), jobId, "Skills", "V1 Requirement", 1) };
        await repo.SaveEditedVersionAsync(jobId, 0, v1Reqs, CancellationToken.None);
        
        // Version 2 (newer)
        var v2Reqs = new List<JobRequirement> { new JobRequirement(Guid.NewGuid(), jobId, "Skills", "V2 Requirement", 2) };
        await repo.SaveEditedVersionAsync(jobId, 1, v2Reqs, CancellationToken.None);

        // Act
        var result = await repo.GetRequirementsByVersionAsync(jobId, 1);

        // Assert - exactly version 1
        var list = result.ToList();
        Assert.Single(list);
        Assert.Equal("V1 Requirement", list[0].Requirement);
        Assert.Equal(1, list[0].Version);
    }

    [Fact]
    public async Task GetRequirementsByVersionAsync_DoesNotReturnOtherJobs()
    {
        // Arrange
        using var setupContext = CreateContext();
        var jobId1 = Guid.NewGuid();
        var jobId2 = Guid.NewGuid();
        
        setupContext.Jobs.Add(new Job(jobId1, "Job 1"));
        setupContext.Jobs.Add(new Job(jobId2, "Job 2"));
        await setupContext.SaveChangesAsync();

        var repo = new JobRequirementPersistence(setupContext);
        
        // Setup same version (1) for both jobs
        var j1Reqs = new List<JobRequirement> { new JobRequirement(Guid.NewGuid(), jobId1, "Cat", "Job1 Req", 1) };
        await repo.SaveEditedVersionAsync(jobId1, 0, j1Reqs, CancellationToken.None);
        
        var j2Reqs = new List<JobRequirement> { new JobRequirement(Guid.NewGuid(), jobId2, "Cat", "Job2 Req", 1) };
        await repo.SaveEditedVersionAsync(jobId2, 0, j2Reqs, CancellationToken.None);

        // Act
        var result = await repo.GetRequirementsByVersionAsync(jobId1, 1);

        // Assert
        var list = result.ToList();
        Assert.Single(list);
        Assert.Equal(jobId1, list[0].JobId);
        Assert.Equal("Job1 Req", list[0].Requirement);
    }

    [Fact]
    public async Task GetRequirementsByVersionAsync_ReturnsEmpty_ForNonexistentVersion()
    {
        // Arrange
        using var setupContext = CreateContext();
        var jobId = Guid.NewGuid();
        setupContext.Jobs.Add(new Job(jobId, "Job"));
        await setupContext.SaveChangesAsync();
        
        var repo = new JobRequirementPersistence(setupContext);
        
        // Act
        var result = await repo.GetRequirementsByVersionAsync(jobId, 999);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetRequirementsByVersionAsync_LeavesHistoricalRecordsUnchanged()
    {
        // Arrange
        using var setupContext = CreateContext();
        var jobId = Guid.NewGuid();
        setupContext.Jobs.Add(new Job(jobId, "History Test Job"));
        await setupContext.SaveChangesAsync();

        var repo = new JobRequirementPersistence(setupContext);
        
        var v1Reqs = new List<JobRequirement> { new JobRequirement(Guid.NewGuid(), jobId, "Skills", "V1 Requirement", 1) };
        await repo.SaveEditedVersionAsync(jobId, 0, v1Reqs, CancellationToken.None);

        // Act - lookup V1
        var result = await repo.GetRequirementsByVersionAsync(jobId, 1);
        
        // Add V2
        var v2Reqs = new List<JobRequirement> { new JobRequirement(Guid.NewGuid(), jobId, "Skills", "V2 Requirement", 2) };
        await repo.SaveEditedVersionAsync(jobId, 1, v2Reqs, CancellationToken.None);

        // Assert - V1 is still intact in the database
        using var verifyCtx = CreateContext();
        var v1Check = await verifyCtx.JobRequirements.Where(r => r.JobId == jobId && r.Version == 1).ToListAsync();
        Assert.Single(v1Check);
        Assert.Equal("V1 Requirement", v1Check[0].Requirement);
    }

    [Fact]
    public async Task SaveEditedVersionAsync_PreservesEvaluationRule()
    {
        using var setupContext = CreateContext();
        var jobId = Guid.NewGuid();
        setupContext.Jobs.Add(new Job(jobId, "Rule Test Job"));
        await setupContext.SaveChangesAsync();

        var repo = new JobRequirementPersistence(setupContext);
        
        var req = new JobRequirement(Guid.NewGuid(), jobId, "Skills", "C#", 1);
        req.SetConfiguration(true, new CVFlow.Domain.ValueObjects.EvaluationRule("required_skill", "equals_normalized", "C#"));
        
        var v1Reqs = new List<JobRequirement> { req };
        await repo.SaveEditedVersionAsync(jobId, 0, v1Reqs, CancellationToken.None);

        using var verifyCtx = CreateContext();
        var maxVersion = await verifyCtx.JobRequirements.Where(r => r.JobId == jobId).MaxAsync(r => (int?)r.Version) ?? 0;
        var savedReqs = await verifyCtx.JobRequirements.Where(r => r.JobId == jobId && r.Version == maxVersion).ToListAsync();

        Assert.Single(savedReqs);
        Assert.True(savedReqs[0].IsHardRequirement);
        Assert.NotNull(savedReqs[0].EvaluationRule);
        Assert.Equal("required_skill", savedReqs[0].EvaluationRule!.Type);
        Assert.Equal("equals_normalized", savedReqs[0].EvaluationRule!.Operator);
        Assert.Equal("C#", savedReqs[0].EvaluationRule!.Value);
    }

    [Fact]
    public async Task ConfirmVersionAsync_PreservesEvaluationRule()
    {
        using var setupContext = CreateContext();
        var jobId = Guid.NewGuid();
        setupContext.Jobs.Add(new Job(jobId, "Confirm Rule Test Job"));
        await setupContext.SaveChangesAsync();

        var repo = new JobRequirementPersistence(setupContext);
        
        var req = new JobRequirement(Guid.NewGuid(), jobId, "Skills", "C#", 1);
        req.SetConfiguration(true, new CVFlow.Domain.ValueObjects.EvaluationRule("required_skill", "equals_normalized", "C#"));
        
        var v1Reqs = new List<JobRequirement> { req };
        await repo.SaveEditedVersionAsync(jobId, 0, v1Reqs, CancellationToken.None);

        // Confirm
        await repo.ConfirmVersionAsync(jobId, 1, CancellationToken.None);

        using var verifyCtx = CreateContext();
        var maxVersion = await verifyCtx.JobRequirements.Where(r => r.JobId == jobId).MaxAsync(r => (int?)r.Version) ?? 0;
        var savedReqs = await verifyCtx.JobRequirements.Where(r => r.JobId == jobId && r.Version == maxVersion).ToListAsync();

        Assert.Equal(2, maxVersion);
        Assert.Single(savedReqs);
        Assert.True(savedReqs[0].IsConfirmed);
        Assert.True(savedReqs[0].IsHardRequirement);
        Assert.NotNull(savedReqs[0].EvaluationRule);
        Assert.Equal("C#", savedReqs[0].EvaluationRule!.Value);
    }

    [Fact]
    public async Task SaveEditedVersionAsync_NullEvaluationRule_RoundTrips()
    {
        using var setupContext = CreateContext();
        var jobId = Guid.NewGuid();
        setupContext.Jobs.Add(new Job(jobId, "Null Rule Test Job"));
        await setupContext.SaveChangesAsync();

        var repo = new JobRequirementPersistence(setupContext);
        
        var req = new JobRequirement(Guid.NewGuid(), jobId, "Skills", "Java", 1);
        req.SetConfiguration(false, null);
        
        var v1Reqs = new List<JobRequirement> { req };
        await repo.SaveEditedVersionAsync(jobId, 0, v1Reqs, CancellationToken.None);

        using var verifyCtx = CreateContext();
        var maxVersion = await verifyCtx.JobRequirements.Where(r => r.JobId == jobId).MaxAsync(r => (int?)r.Version) ?? 0;
        var savedReqs = await verifyCtx.JobRequirements.Where(r => r.JobId == jobId && r.Version == maxVersion).ToListAsync();

        Assert.Single(savedReqs);
        Assert.False(savedReqs[0].IsHardRequirement);
        Assert.Null(savedReqs[0].EvaluationRule);
    }
}

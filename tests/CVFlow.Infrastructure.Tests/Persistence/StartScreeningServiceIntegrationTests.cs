using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Jobs;
using CVFlow.Application.Jobs.Requirements;
using CVFlow.Application.Jobs.Requirements.Models;
using CVFlow.Application.Screening;
using CVFlow.Domain.Constants;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence;

[Collection("PostgreSQL Integration")]
public class StartScreeningServiceIntegrationTests : IAsyncLifetime
{
    private CVFlowDbContext _context = null!;
    private StartScreeningService _sut = null!;
    private Mock<IJobRepository> _mockJobRepo = null!;
    private Mock<IJobRequirementService> _mockReqService = null!;

    public async Task InitializeAsync()
    {
        await PostgreSqlTestDatabase.ResetAsync();
        
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .Options;
        _context = new CVFlowDbContext(options);
        
        _mockJobRepo = new Mock<IJobRepository>();
        _mockReqService = new Mock<IJobRequirementService>();
        
        var eligibilityService = new CandidateEligibilityService(_context);
        var persistence = new ScreeningRunPersistence(_context);
        
        _sut = new StartScreeningService(_mockJobRepo.Object, _mockReqService.Object, eligibilityService, persistence, new AllowAllJobAccessAuthorizer());
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
    }

    [Fact]
    public async Task StartScreeningAsync_ValidRequest_PersistsExactPayloadContract()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Test Job") { Status = JobStatus.Published, Description = "Desc", Department = "Dep" };
        _context.Jobs.Add(job);
        
        _mockJobRepo.Setup(x => x.GetByIdAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        
        var reqs = new JobRequirementSetDto
        {
            Version = 1,
            IsConfirmed = true,
            Requirements = new List<JobRequirementDto> { new JobRequirementDto { Category = "cat", Requirement = "req" } }
        };
        _mockReqService.Setup(x => x.GetLatestRequirementsAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync(reqs);

        var candidate1Id = Guid.NewGuid();
        var candidate2Id = Guid.NewGuid();
        var candidate1 = new Candidate(candidate1Id, "Jane Doe", "jane@example.com");
        var candidate2 = new Candidate(candidate2Id, "John Doe", "john@example.com");
        _context.Candidates.AddRange(candidate1, candidate2);
        
        var resume1 = new Resume(Guid.NewGuid(), jobId, candidate1Id, "f1.pdf", "s1", "h1") { ParsingStatus = ResumeParsingStatus.Parsed };
        var resume2 = new Resume(Guid.NewGuid(), jobId, candidate2Id, "f2.pdf", "s2", "h2") { ParsingStatus = ResumeParsingStatus.Parsed };
        _context.Resumes.AddRange(resume1, resume2);
        await _context.SaveChangesAsync();
        
        var requestIds = new List<Guid> { candidate1Id, candidate2Id, candidate1Id }; // duplicate C1

        // Act
        var result = await _sut.StartScreeningAsync(jobId, requestIds);

        // Assert - fresh DB context
        await using var verifyContext = new CVFlowDbContext(
            new DbContextOptionsBuilder<CVFlowDbContext>().UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()).Options);
            
        var savedJob = await verifyContext.AIProcessingJobs.FirstOrDefaultAsync(j => j.EntityId == result!.ScreeningRunId);
        
        Assert.NotNull(savedJob);
        Assert.Equal(AIProcessingEntityType.ScreeningRun, savedJob.EntityType);
        Assert.Equal(result!.ScreeningRunId, savedJob.EntityId);
        Assert.Equal(AIProcessingJobStatus.Pending, savedJob.Status);
        
        var payloadDict = JsonSerializer.Deserialize<Dictionary<string, object>>(savedJob.Payload);
        Assert.NotNull(payloadDict);
        
        // Exact structure: {"candidateIds": ["guid1", "guid2"]}
        Assert.Single(payloadDict); // Only one key
        Assert.True(payloadDict.ContainsKey("candidateIds"));
        
        var jsonElement = (JsonElement)payloadDict["candidateIds"];
        Assert.Equal(JsonValueKind.Array, jsonElement.ValueKind);
        Assert.Equal(2, jsonElement.GetArrayLength()); // Unique IDs only
        
        var ids = new List<Guid>();
        foreach (var item in jsonElement.EnumerateArray())
        {
            ids.Add(item.GetGuid());
        }
        
        Assert.Contains(candidate1Id, ids);
        Assert.Contains(candidate2Id, ids);
    }

    [Fact]
    public async Task StartScreeningAsync_HistoricalVersions_RejectsUnconfirmedLatestWithoutFallback()
    {
        // 1. We need to use the real JobRequirementService here to prove retrieval semantics,
        // rather than mocking it. We'll instantiate the real service stack.
        var reqPersistence = new JobRequirementPersistence(_context);
        var reqService = new JobRequirementService(reqPersistence, _mockJobRepo.Object, new AllowAllJobAccessAuthorizer());
        var sutWithRealReqs = new StartScreeningService(
            _mockJobRepo.Object, 
            reqService, 
            new CandidateEligibilityService(_context), 
            new ScreeningRunPersistence(_context),
            new AllowAllJobAccessAuthorizer());

        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Test Job") { Status = JobStatus.Published, Description = "Desc", Department = "Dep" };
        _context.Jobs.Add(job);
        await _context.SaveChangesAsync();
        
        _mockJobRepo.Setup(x => x.GetByIdAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        // Seed Version 1 (Confirmed)
        var reqV1 = new JobRequirement(Guid.NewGuid(), jobId, "cat", "v1 req", 1);
        reqV1.IsConfirmed = true; // IsConfirmed = true
        _context.JobRequirements.Add(reqV1);
        
        // Seed Version 2 (Draft / Unconfirmed)
        var reqV2 = new JobRequirement(Guid.NewGuid(), jobId, "cat", "v2 req", 2);
        // Do NOT confirm V2, so IsConfirmed = false
        reqV2.IsConfirmed = false;
        _context.JobRequirements.Add(reqV2);
        
        await _context.SaveChangesAsync();

        // Act & Assert
        // We expect it to retrieve V2 (latest), see it is unconfirmed, and throw.
        // It must NOT fall back to V1.
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () => await sutWithRealReqs.StartScreeningAsync(jobId, null));
        Assert.Equal($"The latest requirement version for Job {jobId} is not confirmed.", ex.Message);

        // Verify no persistence occurred in a fresh DB Context
        await using var verifyContext = new CVFlowDbContext(
            new DbContextOptionsBuilder<CVFlowDbContext>().UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()).Options);
            
        var runs = await verifyContext.ScreeningRuns.CountAsync(r => r.JobId == jobId);
        Assert.Equal(0, runs);
        
        // And no jobs linked to it
        var aiJobs = await verifyContext.AIProcessingJobs.CountAsync();
        Assert.Equal(0, aiJobs);
    }
}

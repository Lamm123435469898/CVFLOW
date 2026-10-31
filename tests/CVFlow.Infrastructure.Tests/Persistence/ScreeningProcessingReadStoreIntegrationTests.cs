using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence;

[Collection("PostgreSQL Integration")]
public class ScreeningProcessingReadStoreIntegrationTests : IAsyncLifetime
{
    private CVFlowDbContext _context = null!;
    private ScreeningProcessingReadStore _sut = null!;

    public async Task InitializeAsync()
    {
        await PostgreSqlTestDatabase.ResetAsync();

        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .Options;
        _context = new CVFlowDbContext(options);
        _sut = new ScreeningProcessingReadStore(_context);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
    }

    [Fact]
    public async Task GetScreeningRunAsync_ExistingRun_ReturnsRun()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Software Engineer") { Description = "Backend engineer", Department = "Engineering" };
        _context.Jobs.Add(job);

        var runId = Guid.NewGuid();
        var run = new ScreeningRun(runId, jobId, 1);
        _context.ScreeningRuns.Add(run);
        await _context.SaveChangesAsync();

        // Act
        var result = await _sut.GetScreeningRunAsync(runId);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(runId, result!.Id);
        Assert.Equal(jobId, result.JobId);
        Assert.Equal(1, result.RequirementVersion);
    }

    [Fact]
    public async Task GetScreeningRunAsync_NonExistent_ReturnsNull()
    {
        // Act
        var result = await _sut.GetScreeningRunAsync(Guid.NewGuid());

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetCandidateAsync_ExistingCandidate_ReturnsCandidate()
    {
        // Arrange
        var candidateId = Guid.NewGuid();
        var candidate = new Candidate(candidateId, "Alice Smith", "alice@example.com")
        {
            Phone = "123-456-7890",
            Skills = new List<string> { "C#", "PostgreSQL" }
        };
        _context.Candidates.Add(candidate);
        await _context.SaveChangesAsync();

        // Act
        var result = await _sut.GetCandidateAsync(candidateId);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(candidateId, result!.Id);
        Assert.Equal("Alice Smith", result.FullName);
        Assert.Equal("alice@example.com", result.Email);
        Assert.Contains("C#", result.Skills);
    }

    [Fact]
    public async Task GetCandidateAsync_NonExistent_ReturnsNull()
    {
        // Act
        var result = await _sut.GetCandidateAsync(Guid.NewGuid());

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetParsedResumesAsync_ExcludesOtherJobsCandidatesAndNonParsedStatuses_AndReturnsMultipleForCardinality()
    {
        // Arrange
        var job1Id = Guid.NewGuid();
        var job2Id = Guid.NewGuid();
        _context.Jobs.Add(new Job(job1Id, "Role 1") { Description = "D1", Department = "E1" });
        _context.Jobs.Add(new Job(job2Id, "Role 2") { Description = "D2", Department = "E2" });

        var candidate1Id = Guid.NewGuid();
        var candidate2Id = Guid.NewGuid();
        _context.Candidates.Add(new Candidate(candidate1Id, "Candidate One", "c1@example.com"));
        _context.Candidates.Add(new Candidate(candidate2Id, "Candidate Two", "c2@example.com"));

        // Candidate 1, Job 1: 2 parsed resumes (to verify multiple returned for worker cardinality check)
        var c1j1Parsed1 = new Resume(Guid.NewGuid(), job1Id, candidate1Id, "r1.pdf", "k1", "h1")
        {
            ParsingStatus = ResumeParsingStatus.Parsed,
            ParsedText = "Resume text 1"
        };
        var c1j1Parsed2 = new Resume(Guid.NewGuid(), job1Id, candidate1Id, "r2.pdf", "k2", "h2")
        {
            ParsingStatus = ResumeParsingStatus.Parsed,
            ParsedText = "Resume text 2"
        };

        // Candidate 1, Job 1: non-parsed resumes (must be excluded)
        var c1j1Pending = new Resume(Guid.NewGuid(), job1Id, candidate1Id, "pending.pdf", "kp", "hp")
        {
            ParsingStatus = ResumeParsingStatus.Pending
        };
        var c1j1Processing = new Resume(Guid.NewGuid(), job1Id, candidate1Id, "proc.pdf", "kpr", "hpr")
        {
            ParsingStatus = ResumeParsingStatus.Processing
        };
        var c1j1Failed = new Resume(Guid.NewGuid(), job1Id, candidate1Id, "failed.pdf", "kf", "hf")
        {
            ParsingStatus = ResumeParsingStatus.Failed
        };

        // Candidate 1, Job 2: Parsed resume for another Job (must be excluded)
        var c1j2Parsed = new Resume(Guid.NewGuid(), job2Id, candidate1Id, "other_job.pdf", "koj", "hoj")
        {
            ParsingStatus = ResumeParsingStatus.Parsed
        };

        // Candidate 2, Job 1: Parsed resume for another Candidate (must be excluded from candidate 1 query)
        var c2j1Parsed = new Resume(Guid.NewGuid(), job1Id, candidate2Id, "other_cand.pdf", "koc", "hoc")
        {
            ParsingStatus = ResumeParsingStatus.Parsed
        };

        _context.Resumes.AddRange(c1j1Parsed1, c1j1Parsed2, c1j1Pending, c1j1Processing, c1j1Failed, c1j2Parsed, c2j1Parsed);
        await _context.SaveChangesAsync();

        // Act - Query Candidate 1, Job 1
        var c1Results = await _sut.GetParsedResumesAsync(candidate1Id, job1Id);

        // Assert - exactly the 2 Parsed resumes for Candidate 1 and Job 1 are returned
        Assert.Equal(2, c1Results.Count);
        Assert.Contains(c1Results, r => r.Id == c1j1Parsed1.Id);
        Assert.Contains(c1Results, r => r.Id == c1j1Parsed2.Id);

        // Act - Query Candidate 2, Job 1
        var c2Results = await _sut.GetParsedResumesAsync(candidate2Id, job1Id);

        // Assert - exactly 1 Parsed resume for Candidate 2 and Job 1
        Assert.Single(c2Results);
        Assert.Equal(c2j1Parsed.Id, c2Results[0].Id);

        // Act - Query Non-existent Candidate or Job
        var emptyResults = await _sut.GetParsedResumesAsync(Guid.NewGuid(), job1Id);
        Assert.Empty(emptyResults);
    }
}

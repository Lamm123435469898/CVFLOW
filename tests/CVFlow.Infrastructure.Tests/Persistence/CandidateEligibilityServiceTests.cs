using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence;

[Collection("PostgreSQL Integration")]
public class CandidateEligibilityServiceTests : IAsyncLifetime
{
    private CVFlowDbContext _context = null!;
    private CandidateEligibilityService _sut = null!;

    public async Task InitializeAsync()
    {
        await PostgreSqlTestDatabase.ResetAsync();
        
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .Options;
        _context = new CVFlowDbContext(options);
        _sut = new CandidateEligibilityService(_context);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
    }

    [Fact]
    public async Task ValidateAndGetEligibleCandidateIdsAsync_DuplicateIds_NormalizesToUniqueSet()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Test Title") { Description = "Desc", Department = "Comp" };
        _context.Jobs.Add(job);

        var candidate1Id = Guid.NewGuid();
        var candidate2Id = Guid.NewGuid();
        var candidate1 = new Candidate(candidate1Id, "Jane Doe", "jane@example.com");
        var candidate2 = new Candidate(candidate2Id, "John Doe", "john@example.com");
        _context.Candidates.AddRange(candidate1, candidate2);
        
        var resume1 = new Resume(Guid.NewGuid(), jobId, candidate1Id, "f1.pdf", "s1", "h1") { ParsingStatus = ResumeParsingStatus.Parsed };
        var resume2 = new Resume(Guid.NewGuid(), jobId, candidate2Id, "f2.pdf", "s2", "h2") { ParsingStatus = ResumeParsingStatus.Parsed };
        _context.Resumes.AddRange(resume1, resume2);
        
        await _context.SaveChangesAsync();

        var requestIds = new List<Guid> { candidate1Id, candidate1Id, candidate2Id };

        // Act
        var result = await _sut.ValidateAndGetEligibleCandidateIdsAsync(jobId, requestIds);

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Contains(candidate1Id, result);
        Assert.Contains(candidate2Id, result);
    }

    [Fact]
    public async Task ValidateAndGetEligibleCandidateIdsAsync_OneIneligibleCandidate_ThrowsArgumentException()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Test Title") { Description = "Desc", Department = "Comp" };
        _context.Jobs.Add(job);

        var candidate1Id = Guid.NewGuid();
        var candidate2Id = Guid.NewGuid();
        var candidate1 = new Candidate(candidate1Id, "Jane Doe", "jane@example.com");
        var candidate2 = new Candidate(candidate2Id, "John Doe", "john@example.com");
        _context.Candidates.AddRange(candidate1, candidate2);

        // Candidate 1 has a Parsed resume, candidate 2 has an Unparsed resume (ineligible)
        var resume1 = new Resume(Guid.NewGuid(), jobId, candidate1Id, "f1.pdf", "s1", "h1") { ParsingStatus = ResumeParsingStatus.Parsed };
        var resume2 = new Resume(Guid.NewGuid(), jobId, candidate2Id, "f2.pdf", "s2", "h2") { ParsingStatus = ResumeParsingStatus.Pending };
        _context.Resumes.AddRange(resume1, resume2);
        
        await _context.SaveChangesAsync();

        var requestIds = new List<Guid> { candidate1Id, candidate2Id };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ArgumentException>(async () => await _sut.ValidateAndGetEligibleCandidateIdsAsync(jobId, requestIds));
        Assert.Contains("are not eligible", ex.Message);
    }
}

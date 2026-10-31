using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Decisions;

using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using CVFlow.Infrastructure.Tests.Persistence;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Decisions;

[Collection("PostgreSQL Integration")]
public class CandidateDecisionServiceTests : IAsyncLifetime
{
    private readonly CVFlowDbContext _context;
    private readonly CandidateDecisionPersistence _persistence;
    private readonly CandidateDecisionService _sut;
    private readonly AllowAllJobAccessAuthorizer _authorizer;

    public CandidateDecisionServiceTests()
    {
        _context = TestConnectionHelper.CreateContext();
        _persistence = new CandidateDecisionPersistence(_context);
        _authorizer = new AllowAllJobAccessAuthorizer();
        _sut = new CandidateDecisionService(_persistence, _authorizer);
    }

    public async Task InitializeAsync()
    {
        await PostgreSqlTestDatabase.ResetAsync();
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
    }

    [Fact]
    public async Task RecordDecisionAsync_WhenCandidateNotScreened_ShouldThrowValidationException()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        
        _context.Jobs.Add(new Job(jobId, "Test Job"));
        _context.Candidates.Add(new Candidate(candidateId, "John Doe", "john@example.com"));
        var userId = Guid.NewGuid();
        _authorizer.ActorId = userId;
        _context.Users.Add(new CVFlow.Domain.Entities.User { Id = userId, Email = "test@example.com", PasswordHash = "hash", Role = CVFlow.Domain.Enums.UserRole.Recruiter });
        await _context.SaveChangesAsync();
        
        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => 
            _sut.RecordDecisionAsync(jobId, candidateId, DecisionType.Shortlist, "{}", null, CancellationToken.None));
    }

    [Theory]
    [InlineData(ScreeningRunStatus.Completed, HardFilterStatus.Pass, true)]
    [InlineData(ScreeningRunStatus.Completed, HardFilterStatus.Fail, true)]
    [InlineData(ScreeningRunStatus.Completed, HardFilterStatus.Unknown, true)]
    [InlineData(ScreeningRunStatus.Pending, HardFilterStatus.Pass, false)]
    [InlineData(ScreeningRunStatus.Processing, HardFilterStatus.Pass, false)]
    [InlineData(ScreeningRunStatus.Failed, HardFilterStatus.Pass, false)]
    public async Task RecordDecisionAsync_PreconditionCombinations(ScreeningRunStatus runStatus, HardFilterStatus hardFilter, bool shouldSucceed)
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        _authorizer.ActorId = userId;
        
        var job = new Job(jobId, "Test Job");
        var candidate = new Candidate(candidateId, "John Doe", "john@example.com");
        var user = new CVFlow.Domain.Entities.User { Id = userId, Email = "recruiter@example.com", PasswordHash = "hash", Role = CVFlow.Domain.Enums.UserRole.Recruiter };
        
        var run = new ScreeningRun(Guid.NewGuid(), jobId, 1)
        {
            Status = runStatus
        };
        var result = new CandidateScreeningResult(Guid.NewGuid(), run.Id, candidateId, hardFilter)
        {
            OverallScore = 85.0m,
            Rank = 1
        };
        
        _context.Jobs.Add(job);
        _context.Candidates.Add(candidate);
        _context.Users.Add(user);
        _context.ScreeningRuns.Add(run);
        await _context.SaveChangesAsync();
        
        _context.CandidateScreeningResults.Add(result);
        await _context.SaveChangesAsync();
        
        // Act & Assert
        if (shouldSucceed)
        {
            var decisionId = await _sut.RecordDecisionAsync(jobId, candidateId, DecisionType.Shortlist, "{}", null, CancellationToken.None);
            Assert.NotEqual(Guid.Empty, decisionId);
            
            var savedCandidate = await _context.Candidates.FindAsync(candidateId);
            Assert.Equal(CandidateStatus.New, savedCandidate!.Status);
            
            var savedResult = await _context.CandidateScreeningResults.FindAsync(result.Id);
            Assert.Equal(85.0m, savedResult!.OverallScore);
            Assert.Equal(hardFilter, savedResult.HardRequirementResult);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => 
                _sut.RecordDecisionAsync(jobId, candidateId, DecisionType.Shortlist, "{}", null, CancellationToken.None));
        }
    }

    [Fact]
    public async Task RecordDecisionAsync_WhenResultIsForDifferentJob_ShouldThrowValidationException()
    {
        // Arrange
        var jobAId = Guid.NewGuid();
        var jobBId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        
        _context.Jobs.Add(new Job(jobAId, "Test Job A"));
        _context.Jobs.Add(new Job(jobBId, "Test Job B"));
        _context.Candidates.Add(new Candidate(candidateId, "John Doe", "john@example.com"));
        
        var run = new ScreeningRun(Guid.NewGuid(), jobAId, 1) // Run is for Job A
        {
            Status = ScreeningRunStatus.Completed
        };
        var result = new CandidateScreeningResult(Guid.NewGuid(), run.Id, candidateId, HardFilterStatus.Pass);
        
        _context.ScreeningRuns.Add(run);
        await _context.SaveChangesAsync();
        
        _context.CandidateScreeningResults.Add(result);
        var userId = Guid.NewGuid();
        _authorizer.ActorId = userId;
        _context.Users.Add(new CVFlow.Domain.Entities.User { Id = userId, Email = "test@example.com", PasswordHash = "hash", Role = CVFlow.Domain.Enums.UserRole.Recruiter });
        await _context.SaveChangesAsync();
        
        // Act & Assert
        // Trying to record decision for Job B, but the candidate only has a screening result for Job A
        await Assert.ThrowsAsync<InvalidOperationException>(() => 
            _sut.RecordDecisionAsync(jobBId, candidateId, DecisionType.Shortlist, "{}", null, CancellationToken.None));
    }
}

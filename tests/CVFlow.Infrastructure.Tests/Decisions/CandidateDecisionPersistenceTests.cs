using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using CVFlow.Infrastructure.Tests.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Decisions;

[Collection("PostgreSQL Integration")]
public class CandidateDecisionPersistenceTests : IAsyncLifetime
{
    private readonly CVFlowDbContext _context;
    private readonly CandidateDecisionPersistence _sut;

    public CandidateDecisionPersistenceTests()
    {
        _context = TestConnectionHelper.CreateContext();
        _sut = new CandidateDecisionPersistence(_context);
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
    public async Task RecordDecisionAsync_ShouldPersistFirstDecision()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        
        var job = new Job(jobId, "Test Job");
        var candidate = new Candidate(candidateId, "John Doe", "john@example.com");
        var user = new User { Id = userId, Email = "recruiter1@cvflow.com", PasswordHash = "hash", Role = UserRole.Recruiter };
        
        _context.Jobs.Add(job);
        _context.Candidates.Add(candidate);
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        // Act
        var result = await _sut.RecordDecisionAsync(jobId, candidateId, userId, DecisionType.Shortlist, "Nice", "{}", CancellationToken.None);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(DecisionType.Shortlist, result.DecisionType);

        var dbDecision = await _context.CandidateDecisions.SingleAsync();
        Assert.Equal(DecisionType.Shortlist, dbDecision.DecisionType);
        Assert.Equal(userId, dbDecision.UserId);
        Assert.Equal("Nice", dbDecision.Notes);
    }

    [Fact]
    public async Task RecordDecisionAsync_IdenticalConsecutiveDecision_ShouldBeNoOp()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        
        _context.Jobs.Add(new Job(jobId, "Test Job"));
        _context.Candidates.Add(new Candidate(candidateId, "John Doe", "john@example.com"));
        _context.Users.Add(new User { Id = userId, Email = "recruiter2@cvflow.com", PasswordHash = "hash", Role = UserRole.Recruiter });
        await _context.SaveChangesAsync();

        await _sut.RecordDecisionAsync(jobId, candidateId, userId, DecisionType.OnHold, null, "{}", CancellationToken.None);

        // Act - Idempotent
        var result = await _sut.RecordDecisionAsync(jobId, candidateId, userId, DecisionType.OnHold, "Diff note", "{}", CancellationToken.None);

        // Assert
        Assert.Equal(DecisionType.OnHold, result.DecisionType);
        Assert.Null(result.Notes); // should return original latest decision

        var historyCount = await _context.CandidateDecisions.CountAsync();
        Assert.Equal(1, historyCount); // No duplicate row
    }

    [Fact]
    public async Task RecordDecisionAsync_DifferentDecision_ShouldAppendHistory()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        
        _context.Jobs.Add(new Job(jobId, "Test Job"));
        _context.Candidates.Add(new Candidate(candidateId, "John Doe", "john@example.com"));
        _context.Users.Add(new User { Id = userId, Email = "recruiter3@cvflow.com", PasswordHash = "hash", Role = UserRole.Recruiter });
        await _context.SaveChangesAsync();

        await _sut.RecordDecisionAsync(jobId, candidateId, userId, DecisionType.Shortlist, null, "{}", CancellationToken.None);

        // Act
        var result = await _sut.RecordDecisionAsync(jobId, candidateId, userId, DecisionType.Reject, "Rejected now", "{}", CancellationToken.None);

        // Assert
        Assert.Equal(DecisionType.Reject, result.DecisionType);

        var historyCount = await _context.CandidateDecisions.CountAsync();
        Assert.Equal(2, historyCount); // Appended history row

        var latest = await _sut.GetLatestDecisionAsync(jobId, candidateId, CancellationToken.None);
        Assert.NotNull(latest);
        Assert.Equal(DecisionType.Reject, latest.DecisionType);
    }
}

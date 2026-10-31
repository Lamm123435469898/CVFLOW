using System;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;
using CVFlow.Infrastructure.Tests.Persistence;
using CVFlow.Infrastructure.Persistence;

namespace CVFlow.Infrastructure.Tests.Persistence;

[Collection("PostgreSQL Integration")]
public class UserPersistenceTests : IAsyncLifetime
{
    private readonly CVFlowDbContext _context;

    public UserPersistenceTests()
    {
        _context = TestConnectionHelper.CreateContext();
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
    public async Task User_WithRecruiterRole_ShouldPersistSuccessfully()
    {
        var id = Guid.NewGuid();
        var user = new User
        {
            Id = id,
            Email = "recruiter@cvflow.com",
            PasswordHash = "hashed",
            Role = UserRole.Recruiter
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        var dbUser = await _context.Users.FindAsync(id);
        Assert.NotNull(dbUser);
        Assert.Equal("recruiter@cvflow.com", dbUser.Email);
        Assert.Equal(UserRole.Recruiter, dbUser.Role);
        Assert.True(dbUser.IsActive);
        Assert.NotEqual(default, dbUser.CreatedAt);
        Assert.NotEqual(default, dbUser.UpdatedAt);
    }

    [Fact]
    public async Task User_WithAdminRole_ShouldPersistSuccessfully()
    {
        var id = Guid.NewGuid();
        var user = new User
        {
            Id = id,
            Email = "admin@cvflow.com",
            PasswordHash = "hashed",
            Role = UserRole.Admin
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        var dbUser = await _context.Users.FindAsync(id);
        Assert.NotNull(dbUser);
        Assert.Equal(UserRole.Admin, dbUser.Role);
    }

    [Fact]
    public async Task Email_UniqueConstraint_ShouldBeEnforced()
    {
        var email = "unique@cvflow.com";
        var user1 = new User { Id = Guid.NewGuid(), Email = email, PasswordHash = "hash1", Role = UserRole.Recruiter };
        var user2 = new User { Id = Guid.NewGuid(), Email = email, PasswordHash = "hash2", Role = UserRole.Admin };

        _context.Users.Add(user1);
        await _context.SaveChangesAsync();

        _context.Users.Add(user2);
        
        await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync());
    }

    [Fact]
    public async Task CandidateDecision_WithNonexistentUserId_ShouldBeRejected()
    {
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var nonexistentUserId = Guid.NewGuid();

        _context.Jobs.Add(new Job(jobId, "Test Job"));
        _context.Candidates.Add(new Candidate(candidateId, "Candidate", "candidate@test.com"));
        await _context.SaveChangesAsync();

        var decision = new CandidateDecision(Guid.NewGuid(), candidateId, jobId, nonexistentUserId, DecisionType.Shortlist, "{}");
        _context.CandidateDecisions.Add(decision);

        await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync());
    }

    [Fact]
    public async Task DeletingUser_ReferencedByCandidateDecision_ShouldBeRejected()
    {
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        _context.Jobs.Add(new Job(jobId, "Test Job"));
        _context.Candidates.Add(new Candidate(candidateId, "Candidate", "candidate@test.com"));
        var user = new User { Id = userId, Email = "test@test.com", PasswordHash = "hash", Role = UserRole.Recruiter };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        var decision = new CandidateDecision(Guid.NewGuid(), candidateId, jobId, userId, DecisionType.Shortlist, "{}");
        _context.CandidateDecisions.Add(decision);
        await _context.SaveChangesAsync();

        _context.ChangeTracker.Clear();
        _context.Users.Remove(new User { Id = userId, Email = "test@test.com", PasswordHash = "hash" });

        await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync());
    }

    [Fact]
    public async Task GetUserByEmailAsync_WithExistingEmail_ShouldReturnUser()
    {
        var id = Guid.NewGuid();
        var email = "lookup@cvflow.com";
        var user = new User { Id = id, Email = email, PasswordHash = "hash", Role = UserRole.Recruiter };
        
        _context.Users.Add(user);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var repository = new CVFlow.Infrastructure.Persistence.Repositories.UserPersistence(_context);
        var result = await repository.GetUserByEmailAsync(email, default);

        Assert.NotNull(result);
        Assert.Equal(id, result.Id);
    }

    [Fact]
    public async Task GetUserByEmailAsync_WithUnknownEmail_ShouldReturnNull()
    {
        var repository = new CVFlow.Infrastructure.Persistence.Repositories.UserPersistence(_context);
        var result = await repository.GetUserByEmailAsync("unknown@cvflow.com", default);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetUserByIdAsync_WithExistingId_ShouldReturnUser()
    {
        var id = Guid.NewGuid();
        var user = new User { Id = id, Email = "lookupid@cvflow.com", PasswordHash = "hash", Role = UserRole.Recruiter };
        
        _context.Users.Add(user);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var repository = new CVFlow.Infrastructure.Persistence.Repositories.UserPersistence(_context);
        var result = await repository.GetUserByIdAsync(id, default);

        Assert.NotNull(result);
        Assert.Equal("lookupid@cvflow.com", result.Email);
    }
}

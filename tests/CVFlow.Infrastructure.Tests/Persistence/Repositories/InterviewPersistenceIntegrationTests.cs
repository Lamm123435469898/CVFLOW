using System;
using System.Collections.Generic;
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

namespace CVFlow.Infrastructure.Tests.Persistence.Repositories;

[Collection("PostgreSQL Integration")]
public class InterviewPersistenceIntegrationTests : IAsyncLifetime
{
    private readonly CVFlowDbContext _context;
    private readonly InterviewPersistence _repo;

    public InterviewPersistenceIntegrationTests()
    {
        _context = TestConnectionHelper.CreateContext();
        _repo = new InterviewPersistence(_context);
    }

    public async Task InitializeAsync()
    {
        await PostgreSqlTestDatabase.ResetAsync();
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
    }

    private async Task<(Guid interviewId, Guid slot1Id, Guid slot2Id)> CreateTestInterviewAsync()
    {
        var userId = Guid.NewGuid();
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();

        var user = new User { Id = userId, Email = "recruiter" + Guid.NewGuid() + "@test.com", PasswordHash = "hash", Role = UserRole.Recruiter };
        var job = new Job(jobId, "Test Job");
        var candidate = new Candidate(candidateId, "Test Candidate", "candidate" + Guid.NewGuid() + "@test.com");

        _context.Users.Add(user);
        _context.Jobs.Add(job);
        _context.Candidates.Add(candidate);
        await _context.SaveChangesAsync();

        var interviewId = Guid.NewGuid();
        var interview = new Interview(interviewId, candidateId, jobId, userId);
        
        var slot1Id = Guid.NewGuid();
        var slot2Id = Guid.NewGuid();
        
        var slots = new List<InterviewSlot>
        {
            new InterviewSlot(slot1Id, interviewId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1)),
            new InterviewSlot(slot2Id, interviewId, DateTimeOffset.UtcNow.AddHours(2), DateTimeOffset.UtcNow.AddHours(3))
        };

        await _repo.CreateInterviewAsync(interview, slots, CancellationToken.None);

        return (interviewId, slot1Id, slot2Id);
    }

    [Fact]
    public async Task SelectSlotAtomicAsync_WhenSuccessful_ShouldBookSlotAndCancelSiblingsAndCreateOutbox()
    {
        var (interviewId, slot1Id, slot2Id) = await CreateTestInterviewAsync();
        var outbox = new InterviewOutbox(Guid.NewGuid(), interviewId, "Confirm", "key1", "{}");

        var result = await _repo.SelectSlotAtomicAsync(interviewId, slot1Id, 1, outbox, CancellationToken.None);

        Assert.True(result);

        var slots = await _context.InterviewSlots.AsNoTracking().Where(s => s.InterviewId == interviewId).ToListAsync();
        
        var bookedSlot = slots.Single(s => s.Id == slot1Id);
        Assert.Equal(InterviewSlotStatus.Booked, bookedSlot.Status);
        Assert.Equal(2, bookedSlot.Version);

        var cancelledSlot = slots.Single(s => s.Id == slot2Id);
        Assert.Equal(InterviewSlotStatus.Cancelled, cancelledSlot.Status);
        Assert.Equal(1, cancelledSlot.Version);

        var outboxInDb = await _context.InterviewOutboxes.AsNoTracking().SingleOrDefaultAsync(o => o.IdempotencyKey == "key1");
        Assert.NotNull(outboxInDb);
    }

    [Fact]
    public async Task SelectSlotAtomicAsync_WhenVersionIsStale_ShouldReturnFalseAndNotMutate()
    {
        var (interviewId, slot1Id, slot2Id) = await CreateTestInterviewAsync();
        var outbox = new InterviewOutbox(Guid.NewGuid(), interviewId, "Confirm", "key2", "{}");

        var result = await _repo.SelectSlotAtomicAsync(interviewId, slot1Id, 999, outbox, CancellationToken.None);

        Assert.False(result);

        var slots = await _context.InterviewSlots.AsNoTracking().Where(s => s.InterviewId == interviewId).ToListAsync();
        
        Assert.Equal(InterviewSlotStatus.Available, slots.Single(s => s.Id == slot1Id).Status);
        Assert.Equal(1, slots.Single(s => s.Id == slot1Id).Version);

        Assert.Equal(InterviewSlotStatus.Available, slots.Single(s => s.Id == slot2Id).Status);

        var outboxInDb = await _context.InterviewOutboxes.AsNoTracking().SingleOrDefaultAsync(o => o.IdempotencyKey == "key2");
        Assert.Null(outboxInDb);
    }

    [Fact]
    public async Task SelectSlotAtomicAsync_ConcurrentRace_OnlyOneWins()
    {
        var (interviewId, slot1Id, slot2Id) = await CreateTestInterviewAsync();

        using var context1 = TestConnectionHelper.CreateContext();
        using var context2 = TestConnectionHelper.CreateContext();

        var repo1 = new InterviewPersistence(context1);
        var repo2 = new InterviewPersistence(context2);

        var outbox1 = new InterviewOutbox(Guid.NewGuid(), interviewId, "Confirm", "key-race-1", "{}");
        var outbox2 = new InterviewOutbox(Guid.NewGuid(), interviewId, "Confirm", "key-race-2", "{}");

        var task1 = repo1.SelectSlotAtomicAsync(interviewId, slot1Id, 1, outbox1, CancellationToken.None);
        var task2 = repo2.SelectSlotAtomicAsync(interviewId, slot1Id, 1, outbox2, CancellationToken.None);

        var results = await Task.WhenAll(task1, task2);

        Assert.Equal(1, results.Count(r => r));
        Assert.Equal(1, results.Count(r => !r));
    }
}

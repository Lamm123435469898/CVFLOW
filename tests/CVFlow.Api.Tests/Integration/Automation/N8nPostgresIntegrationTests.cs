using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace CVFlow.Api.Tests.Integration.Automation;

public class N8nPostgresIntegrationTests : AutomationPostgresTest
{
    [Fact]
    public async Task OutboxClaiming_ConcurrentRace_OnlyOneOwner()
    {
        var item = await SeedOutbox(await SeedInterview());
        await using var a = Context();
        await using var b = Context();
        var results = await Task.WhenAll(new InterviewPersistence(a).ClaimNextOutboxEventAsync(default),
            new InterviewPersistence(b).ClaimNextOutboxEventAsync(default));
        Assert.Single(results.Where(x => x != null));
        Assert.Equal(item.Id, results.Single(x => x != null)!.Id);
        Assert.Equal(1, (await ReadOutbox(item.Id)).AttemptCount);
    }

    [Fact]
    public async Task RetryPersistence_TerminalAndSuccessfulRowsAreNeverReclaimed()
    {
        var item = await SeedOutbox(await SeedInterview());
        await using var db = Context();
        var repo = new InterviewPersistence(db, Options.Create(DispatchOptions(2)));
        var first = (await repo.ClaimNextOutboxEventAsync(default))!;
        Assert.Equal(1, first.AttemptCount);
        Assert.True(await repo.FailOutboxEventAsync(item.Id, first.AttemptCount, "retry", DateTimeOffset.UtcNow.AddMinutes(1), default));
        Assert.Null(await repo.ClaimNextOutboxEventAsync(default));
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE interview_outbox SET next_attempt_at = NOW() WHERE id = {item.Id}");
        var second = (await repo.ClaimNextOutboxEventAsync(default))!;
        Assert.Equal(2, second.AttemptCount);
        Assert.True(await repo.FailOutboxEventAsync(item.Id, second.AttemptCount, "exhausted", DateTimeOffset.UtcNow, default));
        Assert.Null((await ReadOutbox(item.Id)).NextAttemptAt);
        Assert.Null(await repo.ClaimNextOutboxEventAsync(default));
        Assert.Equal(2, (await ReadOutbox(item.Id)).AttemptCount);

        var successful = await SeedOutbox(await SeedInterview());
        var claim = (await repo.ClaimNextOutboxEventAsync(default))!;
        Assert.True(await repo.CompleteOutboxEventAsync(successful.Id, claim.AttemptCount, default));
        Assert.Null(await repo.ClaimNextOutboxEventAsync(default));
    }

    [Fact]
    public async Task PermanentFailure_NullRetryDateIsTerminalBeforeMaximum()
    {
        var item = await SeedOutbox(await SeedInterview());
        await using var db = Context();
        var repo = new InterviewPersistence(db);
        var claim = (await repo.ClaimNextOutboxEventAsync(default))!;
        Assert.True(await repo.FailOutboxEventAsync(item.Id, claim.AttemptCount, "permanent", null, default));
        Assert.Null(await repo.ClaimNextOutboxEventAsync(default));
        Assert.Equal(1, (await ReadOutbox(item.Id)).AttemptCount);
    }

    [Fact]
    public async Task Recovery_HonorsTimeoutAndPreservesActiveLease()
    {
        var item = await SeedOutbox(await SeedInterview());
        await using var db = Context();
        var repo = new InterviewPersistence(db);
        await repo.ClaimNextOutboxEventAsync(default);
        await repo.RecoverAbandonedProcessingEventsAsync(TimeSpan.FromSeconds(1), default);
        Assert.Equal(InterviewOutboxStatus.Processing, (await ReadOutbox(item.Id)).Status);
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE interview_outbox SET next_attempt_at = NOW() - INTERVAL '1 minute' WHERE id = {item.Id}");
        await repo.RecoverAbandonedProcessingEventsAsync(TimeSpan.FromMinutes(10), default);
        Assert.Equal(InterviewOutboxStatus.Processing, (await ReadOutbox(item.Id)).Status);
        await repo.RecoverAbandonedProcessingEventsAsync(TimeSpan.FromMinutes(5), default);
        Assert.Equal(InterviewOutboxStatus.Uncertain, (await ReadOutbox(item.Id)).Status);
        Assert.Null((await ReadOutbox(item.Id)).NextAttemptAt);
    }

    [Fact]
    public async Task RecoveredClaim_StaleOwnerCannotCompleteOrFailNewGeneration()
    {
        var item = await SeedOutbox(await SeedInterview());
        await using var oldDb = Context();
        await using var newDb = Context();
        var oldRepo = new InterviewPersistence(oldDb);
        var newRepo = new InterviewPersistence(newDb);
        var oldClaim = (await oldRepo.ClaimNextOutboxEventAsync(default))!;
        Assert.True(await oldRepo.FailOutboxEventAsync(item.Id, oldClaim.AttemptCount, "known retryable failure", DateTimeOffset.UtcNow, default));
        var newClaim = (await newRepo.ClaimNextOutboxEventAsync(default))!;
        Assert.Equal(oldClaim.AttemptCount + 1, newClaim.AttemptCount);
        var staleResults = await Task.WhenAll(
            oldRepo.CompleteOutboxEventAsync(item.Id, oldClaim.AttemptCount, default),
            newRepo.FailOutboxEventAsync(item.Id, oldClaim.AttemptCount, "stale", null, default));
        Assert.All(staleResults, result => Assert.False(result));
        Assert.Equal(InterviewOutboxStatus.Processing, (await ReadOutbox(item.Id)).Status);
        Assert.True(await newRepo.CompleteOutboxEventAsync(item.Id, newClaim.AttemptCount, default));
    }

    [Fact]
    public async Task CrashAtFinalAttempt_RecoveryDoesNotReactivateEvent()
    {
        var item = await SeedOutbox(await SeedInterview());
        await using var db = Context();
        var repo = new InterviewPersistence(db, Options.Create(DispatchOptions(1)));
        await repo.ClaimNextOutboxEventAsync(default);
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE interview_outbox SET next_attempt_at = NOW() - INTERVAL '1 minute' WHERE id = {item.Id}");
        await repo.RecoverAbandonedProcessingEventsAsync(TimeSpan.FromMinutes(5), default);
        var recovered = await ReadOutbox(item.Id);
        Assert.Equal(InterviewOutboxStatus.Uncertain, recovered.Status);
        Assert.Null(recovered.NextAttemptAt);
        Assert.Null(await repo.ClaimNextOutboxEventAsync(default));
        Assert.Equal(1, recovered.AttemptCount);
    }

    [Fact]
    public async Task PendingScheduledForFuture_IsNotClaimed()
    {
        var item = await SeedOutbox(await SeedInterview());
        await using var db = Context();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE interview_outbox SET next_attempt_at = NOW() + INTERVAL '1 hour' WHERE id = {item.Id}");
        Assert.Null(await new InterviewPersistence(db).ClaimNextOutboxEventAsync(default));
        Assert.Equal(InterviewOutboxStatus.Pending, (await ReadOutbox(item.Id)).Status);
    }
}


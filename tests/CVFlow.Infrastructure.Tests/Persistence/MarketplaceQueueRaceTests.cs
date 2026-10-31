using System.Data.Common;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Constants;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence;

[Collection("PostgreSQL Integration")]
public class MarketplaceQueueRaceTests : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        // This new class cannot reset Development or opt into the legacy database.
        Assert.True(PostgreSqlTestDatabase.IsOwnedVerificationTarget(new NpgsqlConnectionStringBuilder(TestConnectionHelper.GetConnectionString()),
            Environment.GetEnvironmentVariable("CVFLOW_TEST_SESSION")));
        await PostgreSqlTestDatabase.ResetAsync();
    }
    public Task DisposeAsync() => Task.CompletedTask;

    private static CVFlowDbContext Context(params IInterceptor[] interceptors) => new(
        new DbContextOptionsBuilder<CVFlowDbContext>().UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .AddInterceptors(interceptors).Options);

    private static async Task<(Guid Run, Guid Queue)> Seed()
    {
        await using var db = Context();
        var job = new Job(Guid.NewGuid(), "Synthetic race");
        var run = new ScreeningRun(Guid.NewGuid(), job.Id, 1) { Status = ScreeningRunStatus.Processing };
        var queue = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.ScreeningRun, run.Id,
            AIJobTypes.ProcessScreeningRun, "{\"candidateIds\":[]}")
        { Status = AIProcessingJobStatus.Processing, ClaimToken = "old-generation", ClaimedAt = DateTimeOffset.UtcNow.AddMinutes(-20) };
        db.AddRange(job, run, queue); await db.SaveChangesAsync(); return (run.Id, queue.Id);
    }

    [Fact]
    public async Task WrongSessionReset_IsDeniedBeforeDeletingSentinel()
    {
        var seeded = await Seed(); var original = Environment.GetEnvironmentVariable("CVFLOW_TEST_SESSION");
        try
        {
            Environment.SetEnvironmentVariable("CVFLOW_TEST_SESSION", "00000000000000000000000000000000");
            await Assert.ThrowsAsync<InvalidOperationException>(() => PostgreSqlTestDatabase.ResetAsync());
            await using var verify = Context(); Assert.True(await verify.AIProcessingJobs.AnyAsync(j => j.Id == seeded.Queue));
        }
        finally { Environment.SetEnvironmentVariable("CVFLOW_TEST_SESSION", original); }
    }

    [Fact]
    public async Task RuntimePrincipal_CannotForgeOwnedDatabaseMarker()
    {
        var target = new NpgsqlConnectionStringBuilder(TestConnectionHelper.GetConnectionString()).Database!;
        await using var db = Context();
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(
            "COMMENT ON DATABASE " + target + " IS 'unauthorized-marker-replacement'"));
        Assert.Equal("42501", error.SqlState);
    }

    [Fact]
    public async Task OldRecoverySnapshot_DoesNotResetNewClaim_AfterAnotherRecoveryAndClaimant()
    {
        var seeded = await Seed();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var pause = SnapshotPause(); await using var actorA = Context(pause);
        var staleRecovery = new AIProcessingJobRepository(actorA).RecoverStaleJobsAsync(deadline.Token);
        try
        {
            await pause.Seen.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await using (var actorB = Context()) await new AIProcessingJobRepository(actorB).RecoverStaleJobsAsync(deadline.Token);
            await using (var claimant = Context())
            {
                var claimed = await new AIProcessingJobRepository(claimant).ClaimNextJobAsync(AIJobTypes.ProcessScreeningRun,
                    "ScreeningRun", "new-generation", deadline.Token);
                Assert.Equal(seeded.Queue, claimed!.Id);
            }
            pause.Release.TrySetResult(); await staleRecovery;
            await using var verify = Context();
            var queue = await verify.AIProcessingJobs.SingleAsync(j => j.Id == seeded.Queue);
            Assert.Equal(AIProcessingJobStatus.Processing, queue.Status); Assert.Equal("new-generation", queue.ClaimToken);
            Assert.Equal(1, queue.RetryCount); Assert.True(queue.ClaimedAt > DateTimeOffset.UtcNow.AddMinutes(-1));
            Assert.Equal(ScreeningRunStatus.Processing, (await verify.ScreeningRuns.FindAsync(seeded.Run))!.Status);
        }
        finally { pause.Release.TrySetResult(); deadline.Cancel(); try { await staleRecovery; } catch (OperationCanceledException) { } }
    }

    [Fact]
    public async Task TwoRecoverers_ObserveSameGeneration_IncrementRetryExactlyOnce()
    {
        var seeded = await Seed(); using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var pauseA = SnapshotPause(); var pauseB = SnapshotPause();
        await using var actorA = Context(pauseA); await using var actorB = Context(pauseB);
        var recoveryA = new AIProcessingJobRepository(actorA).RecoverStaleJobsAsync(deadline.Token);
        var recoveryB = new AIProcessingJobRepository(actorB).RecoverStaleJobsAsync(deadline.Token);
        try
        {
            await Task.WhenAll(pauseA.Seen.Task, pauseB.Seen.Task).WaitAsync(TimeSpan.FromSeconds(5));
            pauseA.Release.TrySetResult(); pauseB.Release.TrySetResult(); await Task.WhenAll(recoveryA, recoveryB);
            await using var verify = Context(); var queue = await verify.AIProcessingJobs.SingleAsync(j => j.Id == seeded.Queue);
            Assert.Equal(1, queue.RetryCount); Assert.Equal(AIProcessingJobStatus.Pending, queue.Status);
            Assert.Null(queue.ClaimToken); Assert.Null(queue.ClaimedAt);
            Assert.Equal(ScreeningRunStatus.Pending, (await verify.ScreeningRuns.FindAsync(seeded.Run))!.Status);
        }
        finally
        {
            pauseA.Release.TrySetResult(); pauseB.Release.TrySetResult(); deadline.Cancel();
            try { await Task.WhenAll(recoveryA, recoveryB); } catch (OperationCanceledException) { }
        }
    }

    [Fact]
    public async Task LostClaimBatch_PreservesExistingNewGenerationResultAndRank()
    {
        var seeded = await Seed(); Guid candidateId; Guid resultId;
        await using (var setup = Context())
        {
            var candidate = new Candidate(Guid.NewGuid(), "Synthetic", "synthetic@example.invalid"); candidateId = candidate.Id;
            setup.Candidates.Add(candidate); await setup.SaveChangesAsync();
            var result = new CandidateScreeningResult(Guid.NewGuid(), seeded.Run, candidate.Id, HardFilterStatus.Pass) { OverallScore = 91m, Rank = 1 };
            resultId = result.Id; setup.Add(result);
            var queue = await setup.AIProcessingJobs.SingleAsync(j => j.Id == seeded.Queue); queue.ClaimToken = "new-generation";
            await setup.SaveChangesAsync();
        }
        await using (var stale = Context())
            await Assert.ThrowsAsync<InvalidOperationException>(() => new ScreeningRunPersistence(stale).CompleteScreeningBatchAsync(
                seeded.Run, seeded.Queue, "old-generation", new[] { new ScreeningCandidateWrite(
                    new CandidateScreeningResult(Guid.NewGuid(), seeded.Run, candidateId, HardFilterStatus.Fail) { OverallScore = null, Rank = null },
                    Array.Empty<CandidateRequirementEvaluation>(), Array.Empty<MatchEvidence>()) }));
        await using var verify = Context(); var saved = await verify.CandidateScreeningResults.SingleAsync(r => r.RunId == seeded.Run);
        Assert.Equal(resultId, saved.Id); Assert.Equal(91m, saved.OverallScore); Assert.Equal(1, saved.Rank); Assert.Equal(HardFilterStatus.Pass, saved.HardRequirementResult);
    }

    [Fact]
    public async Task RecoveryWaitsForOwnedBatch_AndCannotResetItsCommittedResults()
    {
        var seeded = await Seed(); ScreeningCandidateWrite[] batch;
        await using (var setup = Context())
        {
            var candidates = new[] { new Candidate(Guid.NewGuid(), "Synthetic A", "a@example.invalid"), new Candidate(Guid.NewGuid(), "Synthetic B", "b@example.invalid") };
            setup.Candidates.AddRange(candidates);
            // Payload is immutable in production; rebuild this isolated fixture's queue before Act.
            var queue = await setup.AIProcessingJobs.SingleAsync(j => j.Id == seeded.Queue);
            setup.AIProcessingJobs.Remove(queue); await setup.SaveChangesAsync();
            setup.AIProcessingJobs.Add(new AIProcessingJob(seeded.Queue, AIProcessingEntityType.ScreeningRun, seeded.Run,
                AIJobTypes.ProcessScreeningRun, System.Text.Json.JsonSerializer.Serialize(new { candidateIds = candidates.Select(c => c.Id).ToArray() }))
            { Status = AIProcessingJobStatus.Processing, ClaimToken = "old-generation", ClaimedAt = DateTimeOffset.UtcNow.AddMinutes(-20) });
            await setup.SaveChangesAsync();
            batch = candidates.Select((c, i) => new ScreeningCandidateWrite(
                new CandidateScreeningResult(Guid.NewGuid(), seeded.Run, c.Id, HardFilterStatus.Pass) { OverallScore = 90m - i, Rank = i + 1 },
                Array.Empty<CandidateRequirementEvaluation>(), Array.Empty<MatchEvidence>())).ToArray();
        }
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var writes = new PauseReader(sql => sql.Contains("INSERT INTO candidate_screening_results", StringComparison.Ordinal));
        var lockAttempt = new ObserveLock(); await using var writer = Context(writes); await using var recovery = Context(lockAttempt);
        var completion = new ScreeningRunPersistence(writer).CompleteScreeningBatchAsync(seeded.Run, seeded.Queue, "old-generation", batch, deadline.Token);
        Task? recover = null;
        try
        {
            await writes.Seen.Task.WaitAsync(TimeSpan.FromSeconds(5));
            recover = new AIProcessingJobRepository(recovery).RecoverStaleJobsAsync(deadline.Token);
            await lockAttempt.Seen.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await RequireOwnedBackendLock(lockAttempt.BackendPid, deadline.Token);
            Assert.False(completion.IsCompleted); // SQL write really paused while holding ownership lock.
            writes.Release.TrySetResult(); await Task.WhenAll(completion, recover);
            await using var verify = Context(); var queue = await verify.AIProcessingJobs.SingleAsync(j => j.Id == seeded.Queue);
            Assert.Equal(AIProcessingJobStatus.Completed, queue.Status); Assert.Equal(0, queue.RetryCount);
            Assert.Equal(ScreeningRunStatus.Completed, (await verify.ScreeningRuns.FindAsync(seeded.Run))!.Status);
            var rows = await verify.CandidateScreeningResults.Where(r => r.RunId == seeded.Run).OrderBy(r => r.Rank).ToListAsync();
            Assert.Equal(new[] { 1, 2 }, rows.Select(r => r.Rank!.Value)); Assert.Equal(new[] { 90m, 89m }, rows.Select(r => r.OverallScore!.Value));
        }
        finally
        {
            writes.Release.TrySetResult(); deadline.Cancel();
            try { await completion; if (recover != null) await recover; } catch (OperationCanceledException) { }
        }
    }

    private static PauseReader SnapshotPause() => new(sql => sql.Contains("claimed_at", StringComparison.Ordinal)
        && sql.Contains("claim_token", StringComparison.Ordinal) && !sql.Contains("FOR UPDATE", StringComparison.Ordinal));

    private static async Task RequireOwnedBackendLock(int pid, CancellationToken ct)
    {
        Assert.True(pid > 0);
        await using var observer = Context(); await observer.Database.OpenConnectionAsync(ct);
        await using var command = observer.Database.GetDbConnection().CreateCommand(); command.CommandTimeout = 2;
        // Only the independently obtained backend PID of this test's recovery connection.
        // Never enumerate other sessions, inspect SQL text or terminate a backend.
        command.CommandText = "SELECT wait_event_type FROM pg_stat_activity WHERE pid=@pid AND datname=current_database()";
        var parameter = command.CreateParameter(); parameter.ParameterName = "pid"; parameter.Value = pid; command.Parameters.Add(parameter);
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (await command.ExecuteScalarAsync(ct) as string == "Lock") return;
            await Task.Delay(20, ct);
        }
        Assert.Fail("Owned recovery backend never demonstrated its expected row-lock wait.");
    }

    private sealed class PauseReader(Func<string, bool> matches) : DbCommandInterceptor
    {
        private int observed;
        public TaskCompletionSource Seen { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken ct = default)
        {
            if (matches(command.CommandText) && Interlocked.Exchange(ref observed, 1) == 0)
            { Seen.TrySetResult(); await Release.Task.WaitAsync(TimeSpan.FromSeconds(8), ct); }
            return result; // Real provider reader, never suppressed or fabricated.
        }
    }

    private sealed class ObserveLock : DbCommandInterceptor
    {
        public TaskCompletionSource Seen { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int BackendPid { get; private set; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (command.CommandText.Contains("FOR UPDATE", StringComparison.Ordinal))
            { BackendPid = ((NpgsqlConnection)command.Connection!).ProcessID; Seen.TrySetResult(); }
            return ValueTask.FromResult(result);
        }
    }
}

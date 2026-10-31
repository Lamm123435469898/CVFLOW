using CVFlow.Application.Auth;
using CVFlow.Application.Exceptions;
using CVFlow.Domain.Constants;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Auth;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using CVFlow.Infrastructure.Tests.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace CVFlow.Api.Tests.PostgresAcceptance;

// Explicit opt-in. Never resets a database or edits records from another test session.
public partial class CoreDatabaseAcceptanceTests
{
    internal static async Task Guard()
    {
        var connection = new NpgsqlConnectionStringBuilder(TestConnectionHelper.GetConnectionString());
        var session = Environment.GetEnvironmentVariable("CVFLOW_TEST_SESSION");
        Assert.True(PostgreSqlTestDatabase.IsOwnedVerificationTarget(connection, session), "Owned synthetic target required");
        await using var db = TestConnectionHelper.CreateContext();
        db.Database.SetCommandTimeout(5);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var allowed = await db.Database.SqlQuery<bool>($"""
            SELECT current_database() = {connection.Database} AND current_user = 'cvflow_dev_app'
              AND current_setting('server_version_num')::int / 10000 = 16
              AND EXISTS (SELECT 1 FROM pg_database WHERE datname = current_database()
                AND pg_get_userbyid(datdba) = 'postgres'
                AND shobj_description(oid, 'pg_database') = {"cvflow-verify-session:" + session}) AS "Value"
            """).SingleAsync(deadline.Token);
        Assert.True(allowed, "Synthetic target identity mismatch");
    }

    private static AIProcessingJob Queue(Guid job) => new(Guid.NewGuid(), AIProcessingEntityType.Job,
        job, AIJobTypes.AnalyzeJobDescription, "{}");

    private static async Task<Guid> SeedJob()
    {
        await Guard();
        await using var db = TestConnectionHelper.CreateContext();
        var job = new Job(Guid.NewGuid(), "Synthetic queue acceptance") { Description = "Synthetic C# API requirement" };
        db.Jobs.Add(job);
        await db.SaveChangesAsync();
        return job.Id;
    }

    [Fact]
    public async Task ConcurrentEnqueue_IndependentPostgresConnections_CoalesceToOnePersistedQueue()
    {
        var job = await SeedJob();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var count = 0;
        var calls = Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var db = TestConnectionHelper.CreateContext();
            db.Database.SetCommandTimeout(10);
            await db.Database.OpenConnectionAsync(deadline.Token);
            var pid = await db.Database.SqlQuery<int>($"SELECT pg_backend_pid() AS \"Value\"").SingleAsync(deadline.Token);
            if (Interlocked.Increment(ref count) == 8) ready.SetResult();
            await ready.Task.WaitAsync(deadline.Token);
            var id = await new AIProcessingJobRepository(db).EnqueueJobAnalysisAsync(Queue(job), "Synthetic C# API requirement", deadline.Token);
            return (id, pid);
        }).ToArray();
        var results = await Task.WhenAll(calls);
        Assert.Equal(8, results.Select(x => x.pid).Distinct().Count());
        Assert.Single(results.Select(x => x.id).Distinct());
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.Equal(1, await verify.AIProcessingJobs.CountAsync(x => x.EntityId == job));
    }

    [Theory]
    [InlineData(AIProcessingJobStatus.Pending, true)]
    [InlineData(AIProcessingJobStatus.Processing, true)]
    [InlineData(AIProcessingJobStatus.Completed, false)]
    [InlineData(AIProcessingJobStatus.Failed, false)]
    [InlineData(AIProcessingJobStatus.DLQ, false)]
    public async Task QueueState_OnlyActiveWorkIsReused(AIProcessingJobStatus state, bool reuse)
    {
        var job = await SeedJob(); var prior = Queue(job); prior.Status = state;
        await using (var db = TestConnectionHelper.CreateContext())
        { db.AIProcessingJobs.Add(prior); await db.SaveChangesAsync(); }
        Guid actual;
        await using (var db = TestConnectionHelper.CreateContext())
            actual = await new AIProcessingJobRepository(db).EnqueueJobAnalysisAsync(Queue(job), "Synthetic C# API requirement", default);
        Assert.Equal(reuse, actual == prior.Id);
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.Equal(reuse ? 1 : 2, await verify.AIProcessingJobs.CountAsync(x => x.EntityId == job));
        Assert.Equal(state, (await verify.AIProcessingJobs.SingleAsync(x => x.Id == prior.Id)).Status);
    }

    [Fact]
    public async Task ChangedDescription_FailsBeforeQueueWrite()
    {
        var job = await SeedJob();
        await using (var db = TestConnectionHelper.CreateContext())
            await Assert.ThrowsAsync<ConcurrencyConflictException>(() => new AIProcessingJobRepository(db)
                .EnqueueJobAnalysisAsync(Queue(job), "Different synthetic requirement", default));
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.Equal(0, await verify.AIProcessingJobs.CountAsync(x => x.EntityId == job));
    }

    [Fact]
    public async Task LockedJob_CanceledEnqueue_DoesNotWrite_ThenRetryWorks()
    {
        var job = await SeedJob();
        await using var holder = TestConnectionHelper.CreateContext();
        await using var tx = await holder.Database.BeginTransactionAsync();
        await holder.Jobs.FromSqlInterpolated($"SELECT * FROM public.jobs WHERE id={job} FOR UPDATE").ToListAsync();
        await using (var waiting = TestConnectionHelper.CreateContext())
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new AIProcessingJobRepository(waiting)
                .EnqueueJobAnalysisAsync(Queue(job), "Synthetic C# API requirement", deadline.Token));
        }
        await tx.RollbackAsync();
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.Equal(0, await verify.AIProcessingJobs.CountAsync(x => x.EntityId == job));
        await new AIProcessingJobRepository(verify).EnqueueJobAnalysisAsync(Queue(job), "Synthetic C# API requirement", default);
        Assert.Equal(1, await verify.AIProcessingJobs.CountAsync(x => x.EntityId == job));
    }

    private static async Task<Guid> SeedAccount(bool active = true)
    {
        await Guard();
        await using var db = TestConnectionHelper.CreateContext();
        var id = Guid.NewGuid();
        db.Users.Add(new User { Id = id, Email = "synthetic-session-" + id.ToString("N") + "@example.invalid",
            PasswordHash = "synthetic-non-login-fixture", Role = UserRole.Candidate, IsActive = active,
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(); return id;
    }

    [Fact]
    public async Task ConcurrentRevocations_PersistMonotonicStamp_OldVersionInvalid_OtherUserUnchanged()
    {
        var id = await SeedAccount(); var other = await SeedAccount();
        await using var beforeDb = TestConnectionHelper.CreateContext();
        var before = await new AccountSessionStore(beforeDb).ReadAsync(id, default);
        var unrelated = await new AccountSessionStore(beforeDb).ReadAsync(other, default);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var calls = Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var db = TestConnectionHelper.CreateContext();
            Assert.True(await new AccountSessionStore(db).RevokeAllAsync(id, deadline.Token));
        });
        await Task.WhenAll(calls);
        await using var verify = TestConnectionHelper.CreateContext();
        var store = new AccountSessionStore(verify); var after = await store.ReadAsync(id, default);
        Assert.True(after!.UpdatedAt >= before!.UpdatedAt.AddTicks(40));
        var validator = new AccountSessionValidator(store);
        Assert.False(await validator.ValidateAsync(id, "Candidate", AccountSessionVersion.From(before.UpdatedAt), default));
        Assert.True(await validator.ValidateAsync(id, "Candidate", AccountSessionVersion.From(after.UpdatedAt), default));
        Assert.Equal(unrelated, await store.ReadAsync(other, default));
        Assert.False(await validator.ValidateAsync(id, "Recruiter", AccountSessionVersion.From(after.UpdatedAt), default));
    }

    [Fact]
    public async Task LockedAccount_CanceledRevocation_DoesNotAcknowledgeOrChangeStamp()
    {
        var id = await SeedAccount();
        await using var holder = TestConnectionHelper.CreateContext();
        var before = await new AccountSessionStore(holder).ReadAsync(id, default);
        await using var tx = await holder.Database.BeginTransactionAsync();
        await holder.Database.SqlQuery<AccountSessionState>($"""
            SELECT is_active AS "IsActive", role AS "Role", updated_at AS "UpdatedAt"
            FROM public.users WHERE id={id} FOR UPDATE
            """).ToListAsync();
        await using (var waiting = TestConnectionHelper.CreateContext())
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new AccountSessionStore(waiting).RevokeAllAsync(id, deadline.Token));
        }
        await tx.RollbackAsync();
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.Equal(before, await new AccountSessionStore(verify).ReadAsync(id, default));
    }

    [Fact]
    public async Task MissingOrInactiveAccount_IsNeverAcknowledgedOrValidated()
    {
        var inactive = await SeedAccount(false);
        await using var db = TestConnectionHelper.CreateContext(); var store = new AccountSessionStore(db);
        var before = await store.ReadAsync(inactive, default);
        Assert.False(await store.RevokeAllAsync(inactive, default));
        Assert.False(await store.RevokeAllAsync(Guid.NewGuid(), default));
        Assert.False(await new AccountSessionValidator(store).ValidateAsync(inactive, "Candidate", AccountSessionVersion.From(before!.UpdatedAt), default));
        Assert.Equal(before, await store.ReadAsync(inactive, default));
    }
}

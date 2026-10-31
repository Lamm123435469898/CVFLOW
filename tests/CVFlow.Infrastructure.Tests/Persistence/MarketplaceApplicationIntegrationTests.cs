using System.Data.Common;
using CVFlow.Application.Marketplace;
using CVFlow.Domain.Constants;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Marketplace;
using CVFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence;

[Collection("PostgreSQL Integration")]
public class MarketplaceApplicationIntegrationTests : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        Assert.True(PostgreSqlTestDatabase.IsOwnedVerificationTarget(
            new NpgsqlConnectionStringBuilder(TestConnectionHelper.GetConnectionString()),
            Environment.GetEnvironmentVariable("CVFLOW_TEST_SESSION")));
        await PostgreSqlTestDatabase.ResetAsync();
    }
    public Task DisposeAsync() => Task.CompletedTask;
    private static CVFlowDbContext Context(params IInterceptor[] interceptors) => new(
        new DbContextOptionsBuilder<CVFlowDbContext>().UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .AddInterceptors(interceptors).Options);

    private static async Task<(Guid Job, PrivateCvCheck First, PrivateCvCheck Second)> Seed()
    {
        await using var db = Context();
        var owner = new User { Id = Guid.NewGuid(), Email = "owner@example.invalid", PasswordHash = "not-a-credential",
            Role = UserRole.Recruiter, IsActive = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
        var candidate = new User { Id = Guid.NewGuid(), Email = "candidate@example.invalid", PasswordHash = "not-a-credential",
            Role = UserRole.Candidate, IsActive = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
        db.AddRange(owner, candidate); await db.SaveChangesAsync();
        var job = new Job(Guid.NewGuid(), "Synthetic application race") { CreatedBy = owner.Id, Description = "Synthetic JD" };
        job.Status = JobStatus.Published; db.Jobs.Add(job); await db.SaveChangesAsync();
        var requirement = new JobRequirement(Guid.NewGuid(), job.Id, "Skills", "C#") { IsConfirmed = true };
        db.JobRequirements.Add(requirement); await db.SaveChangesAsync();
        await new MarketplaceStore(db).PublishAsync(job.Id, CancellationToken.None);
        PrivateCvCheck Check(string suffix) => new() { Id = Guid.NewGuid(), JobId = job.Id, UserId = candidate.Id,
            PublicationRevision = 1, FileName = "synthetic-" + suffix + ".docx", StorageKey = "synthetic-" + suffix,
            FileHash = new string(suffix[0], 64), ResultJson = "{}", CreatedAt = DateTimeOffset.UtcNow };
        var first = Check("a"); var second = Check("b");
        db.PrivateCvChecks.AddRange(first, second); await db.SaveChangesAsync();
        return (job.Id, first, second);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrentApply_SameOrDifferentChecks_ReturnsOneCommittedApplication(bool differentChecks)
    {
        var seeded = await Seed(); using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<ApplicationView> Apply(int index)
        {
            await using var db = Context(); await start.Task.WaitAsync(deadline.Token);
            return await new MarketplaceStore(db).ApplyAsync(differentChecks && index % 2 == 1 ? seeded.Second : seeded.First, deadline.Token);
        }
        var tasks = Enumerable.Range(0, 8).Select(Apply).ToArray(); start.SetResult();
        var replies = await Task.WhenAll(tasks); Assert.Single(replies.Select(a => a.Id).Distinct());
        await using var verify = Context(); var application = await verify.JobApplications.SingleAsync(deadline.Token);
        Assert.Contains(application.CheckId, new[] { seeded.First.Id, seeded.Second.Id });
        Assert.All(replies, a => Assert.Equal(application.ResumeId, a.ResumeId));
        Assert.Equal(1, await verify.Resumes.CountAsync(deadline.Token));
        var queue = await verify.AIProcessingJobs.SingleAsync(deadline.Token);
        Assert.Equal(application.ResumeId, queue.EntityId); Assert.Equal(AIJobTypes.ProcessResume, queue.JobType);
        Assert.Equal(AIProcessingEntityType.Resume, queue.EntityType); Assert.Equal(AIProcessingJobStatus.Pending, queue.Status);
    }

    [Theory]
    [InlineData("closed")]
    [InlineData("unpublished")]
    [InlineData("republished")]
    public async Task CurrentPublicationMismatch_RejectsWithoutPartialSideEffects(string transition)
    {
        var seeded = await Seed();
        await using (var change = Context())
        {
            if (transition == "closed")
            {
                var job = await change.Jobs.SingleAsync(j => j.Id == seeded.Job); job.Status = JobStatus.Closed;
                await change.SaveChangesAsync();
            }
            else if (transition == "unpublished") await new MarketplaceStore(change).UnpublishAsync(seeded.Job, CancellationToken.None);
            else await new MarketplaceStore(change).PublishAsync(seeded.Job, CancellationToken.None);
        }
        await using (var submit = Context())
        {
            var error = await Assert.ThrowsAsync<MarketplaceException>(() => new MarketplaceStore(submit).ApplyAsync(seeded.First, CancellationToken.None));
            Assert.Equal(409, error.Status);
        }
        await AssertEmptySideEffects();
    }

    [Fact]
    public async Task CancelledSubmissionWhileWaitingForJobLock_LeavesNoPartialWrites()
    {
        var seeded = await Seed(); using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(budget.Token);
        await using var holder = Context(); await using var tx = await holder.Database.BeginTransactionAsync(budget.Token);
        await holder.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM public.jobs WHERE id={seeded.Job} FOR UPDATE", budget.Token);
        await using var submit = Context(); await submit.Database.OpenConnectionAsync(budget.Token);
        var pid = ((NpgsqlConnection)submit.Database.GetDbConnection()).ProcessID;
        var operation = new MarketplaceStore(submit).ApplyAsync(seeded.First, cancellation.Token);
        try
        {
            await ObserveOwnedLockWait(pid, budget.Token);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
        }
        finally
        {
            cancellation.Cancel(); await tx.RollbackAsync(budget.Token);
            try { await operation; } catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        }
        await AssertEmptySideEffects();
    }

    [Theory]
    [InlineData("closed")]
    [InlineData("unpublished")]
    [InlineData("republished")]
    public async Task SubmissionBlockedByTransition_RechecksCommittedEligibilityAfterLock(string transition)
    {
        var seeded = await Seed(); using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await using var holder = Context(); await using var tx = await holder.Database.BeginTransactionAsync(budget.Token);
        await holder.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM public.jobs WHERE id={seeded.Job} FOR UPDATE", budget.Token);
        if (transition == "closed")
        {
            var job = await holder.Jobs.SingleAsync(j => j.Id == seeded.Job, budget.Token); job.Status = JobStatus.Closed;
        }
        else
        {
            var publication = await holder.JobPublications.SingleAsync(p => p.JobId == seeded.Job, budget.Token);
            if (transition == "unpublished") publication.IsPublic = false;
            else
            {
                // Production PublishAsync also holds this exact Job lock. Build its next
                // immutable snapshot while the competing submitter is waiting.
                var snapshot = System.Text.Json.JsonSerializer.Deserialize<PublicJob>(publication.SnapshotJson)!;
                publication.Revision++; publication.SnapshotJson = System.Text.Json.JsonSerializer.Serialize(snapshot with { Revision = publication.Revision });
            }
        }
        await holder.SaveChangesAsync(budget.Token);
        await using var submit = Context(); await submit.Database.OpenConnectionAsync(budget.Token);
        var pid = ((NpgsqlConnection)submit.Database.GetDbConnection()).ProcessID;
        var operation = new MarketplaceStore(submit).ApplyAsync(seeded.First, budget.Token);
        var committed = false;
        try
        {
            await ObserveOwnedLockWait(pid, budget.Token); await tx.CommitAsync(budget.Token); committed = true;
            var error = await Assert.ThrowsAsync<MarketplaceException>(() => operation); Assert.Equal(409, error.Status);
        }
        finally
        {
            budget.Cancel();
            if (!committed) await tx.RollbackAsync(CancellationToken.None);
            try { await operation; } catch (MarketplaceException) { } catch (OperationCanceledException) when (budget.IsCancellationRequested) { }
        }
        await AssertEmptySideEffects();
    }

    private static async Task ObserveOwnedLockWait(int pid, CancellationToken ct)
    {
        await using var observer = Context(); await observer.Database.OpenConnectionAsync(ct);
        await using var command = observer.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT wait_event_type = 'Lock' FROM pg_stat_activity WHERE pid = @pid AND datname = current_database() AND usename = current_user";
        var parameter = command.CreateParameter(); parameter.ParameterName = "pid"; parameter.Value = pid; command.Parameters.Add(parameter);
        var until = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < until)
        {
            if (await command.ExecuteScalarAsync(ct) is true) return;
            await Task.Delay(25, ct);
        }
        Assert.Fail("Owned submitter did not reach the independently observed Job lock wait");
    }

    [Fact]
    public async Task DatabaseFailureAfterInserts_RollsBackResumeQueueAndApplication()
    {
        var seeded = await Seed(); var fault = new InsertAcknowledgementFault();
        await using (var submit = Context(fault))
            await Assert.ThrowsAnyAsync<Exception>(() => new MarketplaceStore(submit).ApplyAsync(seeded.First, CancellationToken.None));
        Assert.True(fault.Executed); await AssertEmptySideEffects();
    }

    [Fact]
    public async Task LostReply_RetryFromFreshContextReturnsOriginalReceipt_EvenAfterClose()
    {
        var seeded = await Seed(); ApplicationView committed;
        await using (var first = Context()) committed = await new MarketplaceStore(first).ApplyAsync(seeded.First, CancellationToken.None);
        // Drop the first caller's receipt and context; the retry must recover durable identity.
        await using (var change = Context())
        {
            var job = await change.Jobs.SingleAsync(j => j.Id == seeded.Job); job.Status = JobStatus.Closed;
            await change.SaveChangesAsync();
        }
        await using (var retry = Context())
        {
            var recovered = await new MarketplaceStore(retry).ApplyAsync(seeded.Second, CancellationToken.None);
            Assert.Equal(committed, recovered);
        }
        await using var verify = Context(); var application = await verify.JobApplications.SingleAsync();
        Assert.Equal(seeded.First.Id, application.CheckId); Assert.Equal(1, await verify.Resumes.CountAsync());
        Assert.Equal(1, await verify.AIProcessingJobs.CountAsync());
    }

    private static async Task AssertEmptySideEffects()
    {
        await using var verify = Context(); Assert.Equal(0, await verify.JobApplications.CountAsync());
        Assert.Equal(0, await verify.Resumes.CountAsync()); Assert.Equal(0, await verify.AIProcessingJobs.CountAsync());
        Assert.Equal(2, await verify.PrivateCvChecks.CountAsync());
    }
    private sealed class InsertAcknowledgementFault : DbCommandInterceptor
    {
        public bool Executed;
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO job_applications", StringComparison.Ordinal))
            {
                Executed = true; await result.DisposeAsync();
                throw new InvalidOperationException("Synthetic failure before transaction commit");
            }
            return result;
        }
    }
}

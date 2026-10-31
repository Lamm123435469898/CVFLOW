using CVFlow.Application.Marketplace;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Marketplace;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Tests.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace CVFlow.Api.Tests.PostgresAcceptance;

public partial class CoreDatabaseAcceptanceTests
{
    private static async Task<PrivateCvCheck> SeedApplicationCheck()
    {
        var job = await SeedJob(); var user = await SeedAccount();
        await using var db = TestConnectionHelper.CreateContext();
        await db.Jobs.Where(j => j.Id == job).ExecuteUpdateAsync(s => s.SetProperty(j => j.Status, JobStatus.Published));
        db.JobRequirements.Add(new JobRequirement(Guid.NewGuid(), job, "Skills", "Synthetic C#") { IsConfirmed = true });
        await db.SaveChangesAsync();
        var publication = await new MarketplaceStore(db).PublishAsync(job, default);
        var check = new PrivateCvCheck { Id = Guid.NewGuid(), UserId = user, JobId = job, PublicationRevision = publication.Revision,
            FileName = "synthetic-transaction-only.docx", StorageKey = "synthetic-no-physical-file-" + Guid.NewGuid().ToString("N"),
            FileHash = new string('a', 64), ResultJson = "{}", CreatedAt = DateTimeOffset.UtcNow };
        await new MarketplaceStore(db).SaveCheckAsync(check, default); return check;
    }
    private static async Task NoApplicationWrites(Guid job)
    {
        await using var db = TestConnectionHelper.CreateContext();
        Assert.Equal(0, await db.JobApplications.CountAsync(a => a.JobId == job));
        Assert.Equal(0, await db.Resumes.CountAsync(r => r.JobId == job));
    }

    [Fact]
    public async Task ConcurrentApply_AcrossEightConnections_PersistsExactlyOneSubmissionResumeAndQueue()
    {
        var check = await SeedApplicationCheck();
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var count = 0;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var calls = Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var db = TestConnectionHelper.CreateContext(); await db.Database.OpenConnectionAsync(deadline.Token);
            var pid = await db.Database.SqlQuery<int>($"SELECT pg_backend_pid() AS \"Value\"").SingleAsync(deadline.Token);
            if (Interlocked.Increment(ref count) == 8) ready.SetResult(); await ready.Task.WaitAsync(deadline.Token);
            return (view: await new MarketplaceStore(db).ApplyAsync(check, deadline.Token), pid);
        });
        var results = await Task.WhenAll(calls);
        Assert.Equal(8, results.Select(x => x.pid).Distinct().Count()); Assert.Single(results.Select(x => x.view).Distinct());
        await using var verify = TestConnectionHelper.CreateContext();
        var application = Assert.Single(await verify.JobApplications.Where(a => a.JobId == check.JobId).ToListAsync());
        Assert.Equal(check.UserId, application.UserId); Assert.Equal(check.Id, application.CheckId);
        Assert.Equal(1, await verify.Resumes.CountAsync(r => r.JobId == check.JobId));
        Assert.Equal(1, await verify.AIProcessingJobs.CountAsync(q => q.EntityType == AIProcessingEntityType.Resume && q.EntityId == application.ResumeId));
        Assert.NotNull(await new MarketplaceStore(verify).CheckAsync(check.Id, check.UserId, default));
        Assert.Null(await new MarketplaceStore(verify).CheckAsync(check.Id, Guid.NewGuid(), default));
    }

    [Fact]
    public async Task JobClosedWhileApplyWaitsForLock_DeniesWithoutPartialSubmission()
    {
        var check = await SeedApplicationCheck();
        await using var holder = TestConnectionHelper.CreateContext(); await using var tx = await holder.Database.BeginTransactionAsync();
        await holder.Jobs.FromSqlInterpolated($"SELECT * FROM public.jobs WHERE id={check.JobId} FOR UPDATE").AsNoTracking().ToListAsync();
        await using var waiting = TestConnectionHelper.CreateContext();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var apply = new MarketplaceStore(waiting).ApplyAsync(check, deadline.Token);
        await holder.Jobs.Where(j => j.Id == check.JobId).ExecuteUpdateAsync(s => s.SetProperty(j => j.Status, JobStatus.Closed), deadline.Token);
        Assert.False(apply.IsCompleted); await tx.CommitAsync(deadline.Token);
        var error = await Assert.ThrowsAsync<MarketplaceException>(() => apply); Assert.Equal(409, error.Status);
        await NoApplicationWrites(check.JobId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RepublishedOrUnpublishedJob_RejectsUnsubmittedOldCheck(bool republish)
    {
        var check = await SeedApplicationCheck();
        await using (var db = TestConnectionHelper.CreateContext())
        {
            var store = new MarketplaceStore(db);
            if (republish) Assert.True((await store.PublishAsync(check.JobId, default)).Revision > check.PublicationRevision);
            else await store.UnpublishAsync(check.JobId, default);
        }
        await using (var db = TestConnectionHelper.CreateContext())
        {
            var error = await Assert.ThrowsAsync<MarketplaceException>(() => new MarketplaceStore(db).ApplyAsync(check, default));
            Assert.Equal(409, error.Status);
        }
        await NoApplicationWrites(check.JobId);
    }

    [Fact]
    public async Task FailureAfterActualApplicationInserts_RollsBackSubmissionResumeQueue_LeavesPrivateCheck()
    {
        var check = await SeedApplicationCheck(); var fault = new FailAfterApplicationSave();
        var options = new DbContextOptionsBuilder<CVFlowDbContext>().UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()).AddInterceptors(fault).Options;
        await using (var db = new CVFlowDbContext(options))
            await Assert.ThrowsAsync<SyntheticApplicationSaveFailure>(() => new MarketplaceStore(db).ApplyAsync(check, default));
        Assert.Equal(1, fault.ActualSaves); await NoApplicationWrites(check.JobId);
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.Single(fault.QueueIds);
        Assert.False(await verify.AIProcessingJobs.AnyAsync(q => fault.QueueIds.Contains(q.Id)));
        Assert.NotNull(await new MarketplaceStore(verify).CheckAsync(check.Id, check.UserId, default));
    }
    private sealed class SyntheticApplicationSaveFailure : Exception { }
    private sealed class FailAfterApplicationSave : SaveChangesInterceptor
    {
        internal int ActualSaves;
        internal Guid[] QueueIds = Array.Empty<Guid>();
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data, int result, CancellationToken ct = default)
        {
            Assert.Equal(3, result); ActualSaves++;
            QueueIds = data.Context!.ChangeTracker.Entries<AIProcessingJob>().Select(e => e.Entity.Id).ToArray();
            throw new SyntheticApplicationSaveFailure();
        }
    }
}

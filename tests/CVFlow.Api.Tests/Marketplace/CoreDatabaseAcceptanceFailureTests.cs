using System.Data.Common;
using CVFlow.Application.Marketplace;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Auth;
using CVFlow.Infrastructure.Marketplace;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Tests.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace CVFlow.Api.Tests.PostgresAcceptance;

public partial class CoreDatabaseAcceptanceTests
{
    [Theory]
    [InlineData("count")]
    [InlineData("text")]
    [InlineData("aggregate")]
    [InlineData("description")]
    public async Task InvalidHistoricalCriteria_CannotReplacePersistedPublicSnapshot(string shape)
    {
        var job = await SeedJob();
        await using (var db = TestConnectionHelper.CreateContext())
        {
            await db.Jobs.Where(x => x.Id == job).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, JobStatus.Published));
            db.JobRequirements.Add(new JobRequirement(Guid.NewGuid(), job, "Skills", "Synthetic C#") { IsConfirmed = true });
            await db.SaveChangesAsync();
            await new MarketplaceStore(db).PublishAsync(job, default);
        }
        string snapshot; int revision;
        await using (var db = TestConnectionHelper.CreateContext())
        {
            var prior = await db.JobPublications.AsNoTracking().SingleAsync(x => x.JobId == job);
            snapshot = prior.SnapshotJson; revision = prior.Revision;
            if (shape == "description")
                await db.Jobs.Where(x => x.Id == job).ExecuteUpdateAsync(s => s.SetProperty(x => x.Description, new string('x', 20001)));
            else
            {
                var count = shape == "count" ? 21 : shape == "aggregate" ? 11 : 1;
                var length = shape == "text" ? 2001 : shape == "aggregate" ? 2000 : 10;
                for (var i = 0; i < count; i++)
                    db.JobRequirements.Add(new JobRequirement(Guid.NewGuid(), job, "Skills", new string('x', length), 2) { IsConfirmed = true });
                await db.SaveChangesAsync();
            }
        }
        await using (var db = TestConnectionHelper.CreateContext())
        {
            var error = await Assert.ThrowsAsync<MarketplaceException>(() => new MarketplaceStore(db).PublishAsync(job, default));
            Assert.Equal(409, error.Status);
        }
        await using var verify = TestConnectionHelper.CreateContext();
        var after = await verify.JobPublications.AsNoTracking().SingleAsync(x => x.JobId == job);
        Assert.True(after.IsPublic); Assert.Equal(revision, after.Revision); Assert.Equal(snapshot, after.SnapshotJson);
    }

    [Fact]
    public async Task FalseProviderUpdateAcknowledgement_DoesNotCommitOrReportRevocation()
    {
        var id = await SeedAccount();
        await using var initial = TestConnectionHelper.CreateContext();
        var before = await new AccountSessionStore(initial).ReadAsync(id, default);
        var fault = new FalseUpdateAcknowledgement();
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()).AddInterceptors(fault).Options;
        await using (var db = new CVFlowDbContext(options))
            await Assert.ThrowsAsync<InvalidOperationException>(() => new AccountSessionStore(db).RevokeAllAsync(id, default));
        Assert.Equal(1, fault.Interceptions);
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.Equal(before, await new AccountSessionStore(verify).ReadAsync(id, default));
    }

    // Fault injection only: no trigger, privilege or physical-schema modification.
    private sealed class FalseUpdateAcknowledgement : DbCommandInterceptor
    {
        public int Interceptions;
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData data,
            InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (command.CommandText.TrimStart().StartsWith("UPDATE public.users", StringComparison.Ordinal))
            { Interceptions++; return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1)); }
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task FailureAfterActualSessionUpdate_RollsBackAndDoesNotRevoke()
    {
        var id = await SeedAccount();
        await using var initial = TestConnectionHelper.CreateContext();
        var before = await new AccountSessionStore(initial).ReadAsync(id, default);
        var fault = new FailReadAfterUpdate();
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()).AddInterceptors(fault).Options;
        await using (var db = new CVFlowDbContext(options))
            await Assert.ThrowsAsync<InvalidOperationException>(() => new AccountSessionStore(db).RevokeAllAsync(id, default));
        Assert.Equal(1, fault.ActualUpdates); Assert.Equal(1, fault.ReadFailures);
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.Equal(before, await new AccountSessionStore(verify).ReadAsync(id, default));
    }

    private sealed class FailReadAfterUpdate : DbCommandInterceptor
    {
        public int ActualUpdates; public int ReadFailures;
        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData data,
            int result, CancellationToken ct = default)
        {
            if (command.CommandText.TrimStart().StartsWith("UPDATE public.users", StringComparison.Ordinal))
            { Assert.Equal(1, result); ActualUpdates++; }
            return ValueTask.FromResult(result);
        }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData data,
            InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (ActualUpdates == 1 && command.CommandText.Contains("FROM public.users", StringComparison.Ordinal))
            { ReadFailures++; throw new InvalidOperationException("Synthetic post-update read failure"); }
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task LostCommitAcknowledgement_IsAnError_ButFreshContextObservesRevokedSession()
    {
        var id = await SeedAccount();
        await using var initial = TestConnectionHelper.CreateContext();
        var before = await new AccountSessionStore(initial).ReadAsync(id, default);
        var fault = new LoseCommitAcknowledgement();
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()).AddInterceptors(fault).Options;
        await using (var db = new CVFlowDbContext(options))
            await Assert.ThrowsAsync<CommitAcknowledgementLostException>(() => new AccountSessionStore(db).RevokeAllAsync(id, default));
        Assert.True(fault.CommitObserved);
        await using var verify = TestConnectionHelper.CreateContext();
        var sessions = new AccountSessionStore(verify); var after = await sessions.ReadAsync(id, default);
        Assert.True(after!.UpdatedAt > before!.UpdatedAt);
        Assert.False(await new CVFlow.Application.Auth.AccountSessionValidator(sessions)
            .ValidateAsync(id, "Candidate", CVFlow.Application.Auth.AccountSessionVersion.From(before.UpdatedAt), default));
    }
    private sealed class CommitAcknowledgementLostException : Exception { }
    private sealed class LoseCommitAcknowledgement : DbTransactionInterceptor
    {
        public bool CommitObserved;
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData data, CancellationToken ct = default)
        {
            CommitObserved = true;
            throw new CommitAcknowledgementLostException();
        }
    }
}

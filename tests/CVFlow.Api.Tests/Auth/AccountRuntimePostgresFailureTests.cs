using System.Data.Common;
using System.Security.Cryptography;
using CVFlow.Application.Auth;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Auth;
using CVFlow.Infrastructure.AI;
using CVFlow.Infrastructure.Marketplace;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Tests.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace CVFlow.Api.Tests.Auth;

public sealed partial class AccountRuntimePostgresTests
{
    private static async Task<User> Pending()
    {
        await Guard();
        var user = new User { Id = Guid.NewGuid(), Email = "synthetic-fault-" + Guid.NewGuid().ToString("N") + "@example.invalid",
            PasswordHash = "synthetic-unusable-original", Role = UserRole.Candidate, IsActive = true,
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
        await using var db = TestConnectionHelper.CreateContext();
        Assert.True(await new MarketplaceStore(db, new() { Enabled = true }).RegisterCandidateAsync(user, default));
        return user;
    }
    private static async Task<(Guid Id, byte[] Digest)> Ticket(User user, AccountActionPurpose purpose)
    {
        var id = Guid.NewGuid(); var digest = SHA256.HashData(RandomNumberGenerator.GetBytes(32));
        await using var db = TestConnectionHelper.CreateContext(); var now = DateTimeOffset.UtcNow;
        Assert.NotNull(await new AccountActionStore(db).IssueAsync(user.Email, id, purpose, digest, now, now + AccountActionOptions.Lifetime(purpose), default));
        return (id, digest);
    }
    private static Task<bool> Consume(CVFlowDbContext db, (Guid Id, byte[] Digest) ticket, AccountActionPurpose purpose, CancellationToken ct = default) =>
        new AccountActionStore(db).ConsumeAsync(ticket.Id, purpose, ticket.Digest,
            purpose == AccountActionPurpose.ResetPassword ? "synthetic-unusable-replacement" : null, DateTimeOffset.UtcNow, ct);
    private static CVFlowDbContext FaultContext(IInterceptor fault) => new(new DbContextOptionsBuilder<CVFlowDbContext>()
        .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()).AddInterceptors(fault).Options);

    [Fact]
    public async Task ProviderCounter_RereadInSeparateAcceptanceProcess_RetainsExhaustedCap()
    {
        // Schema suite previously ran in a DIFFERENT dotnet test process. Do not reset its counter.
        await Guard(); await using var db = TestConnectionHelper.CreateContext();
        Assert.Equal(7, await db.Database.SqlQuery<int>($"SELECT used AS \"Value\" FROM public.provider_request_budgets WHERE utc_day=(clock_timestamp() AT TIME ZONE 'UTC')::date AND request_limit=7").SingleAsync());
        Assert.False(await new ProviderBudgetStore(db).TryReserveAsync(7, default));
        Assert.False(await new ProviderBudgetStore(db).TryReserveAsync(8, default));
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.Equal(7, await verify.Database.SqlQuery<int>($"SELECT used AS \"Value\" FROM public.provider_request_budgets WHERE utc_day=(clock_timestamp() AT TIME ZONE 'UTC')::date").SingleAsync());
    }

    [Fact]
    public async Task LegacyCaseCollidingAccounts_RequestFailsClosedWithoutTokens()
    {
        var user = await Pending();
        var collision = Guid.NewGuid();
        await using (var seed = TestConnectionHelper.CreateContext())
        {
            seed.Users.Add(new User { Id = collision, Email = user.Email.ToUpperInvariant(),
                PasswordHash = "synthetic-unusable-collision", Role = UserRole.Candidate, IsActive = true,
                CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
            await seed.SaveChangesAsync();
        }
        await using (var db = TestConnectionHelper.CreateContext())
        {
            var now = DateTimeOffset.UtcNow;
            Assert.Null(await new AccountActionStore(db).IssueAsync(user.Email, Guid.NewGuid(), AccountActionPurpose.ResetPassword,
                new byte[32], now, now.AddMinutes(30), default));
        }
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.Equal(0, await verify.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM public.account_action_tokens WHERE user_id={user.Id} OR user_id={collision}").SingleAsync());
    }

    [Theory]
    [InlineData(AccountActionPurpose.VerifyEmail)]
    [InlineData(AccountActionPurpose.ResetPassword)]
    public async Task ExpiredToken_DeniesUsingServerTime_DespiteForgedCallerTime(AccountActionPurpose purpose)
    {
        var user = await Pending(); var ticket = await Ticket(user, purpose);
        await using (var db = TestConnectionHelper.CreateContext())
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE public.account_action_tokens SET created_at=clock_timestamp()-INTERVAL '2 days',
                  expires_at=clock_timestamp()-INTERVAL '1 second' WHERE id={ticket.Id} AND user_id={user.Id}
                """);
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.False(await new AccountActionStore(verify).ConsumeAsync(ticket.Id, purpose, ticket.Digest,
            purpose == AccountActionPurpose.ResetPassword ? "synthetic-replacement" : null, DateTimeOffset.UtcNow.AddYears(-1), default));
        Assert.True(await verify.Database.SqlQuery<bool>($"SELECT consumed_at IS NULL AS \"Value\" FROM public.account_action_tokens WHERE id={ticket.Id}").SingleAsync());
        Assert.True(await verify.Database.SqlQuery<bool>($"SELECT password_hash='synthetic-unusable-original' AS \"Value\" FROM public.users WHERE id={user.Id}").SingleAsync());
        Assert.False(await new AccountActionStore(verify).MayLoginAsync(user.Id, default));
    }

    [Fact]
    public async Task ExpiryWhileWaitingForAccountLock_IsRecheckedAfterLockAcquisition()
    {
        var user = await Pending(); var ticket = await Ticket(user, AccountActionPurpose.ResetPassword);
        await using (var seed = TestConnectionHelper.CreateContext())
            await seed.Database.ExecuteSqlInterpolatedAsync($"UPDATE public.account_action_tokens SET expires_at=clock_timestamp()+INTERVAL '300 milliseconds' WHERE id={ticket.Id}");
        await using var holder = TestConnectionHelper.CreateContext(); await using var tx = await holder.Database.BeginTransactionAsync();
        await holder.Database.SqlQuery<Guid>($"SELECT id AS \"Value\" FROM public.users WHERE id={user.Id} FOR UPDATE").ToListAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var waiting = TestConnectionHelper.CreateContext();
        var consume = Consume(waiting, ticket, AccountActionPurpose.ResetPassword, deadline.Token);
        await Task.Delay(600, deadline.Token); Assert.False(consume.IsCompleted);
        await tx.RollbackAsync(deadline.Token);
        Assert.False(await consume);
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.True(await verify.Database.SqlQuery<bool>($"SELECT consumed_at IS NULL AS \"Value\" FROM public.account_action_tokens WHERE id={ticket.Id}").SingleAsync());
    }

    [Fact]
    public async Task CanceledLockWait_WritesNothing_ThenExplicitRetryCanConsume()
    {
        var user = await Pending(); var ticket = await Ticket(user, AccountActionPurpose.VerifyEmail);
        await using var holder = TestConnectionHelper.CreateContext(); await using var tx = await holder.Database.BeginTransactionAsync();
        await holder.Database.SqlQuery<Guid>($"SELECT id AS \"Value\" FROM public.users WHERE id={user.Id} FOR UPDATE").ToListAsync();
        await using (var waiting = TestConnectionHelper.CreateContext())
        {
            using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(350));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Consume(waiting, ticket, AccountActionPurpose.VerifyEmail, cancel.Token));
        }
        await tx.RollbackAsync(); await using var verify = TestConnectionHelper.CreateContext();
        Assert.False(await new AccountActionStore(verify).MayLoginAsync(user.Id, default));
        Assert.True(await verify.Database.SqlQuery<bool>($"SELECT consumed_at IS NULL AS \"Value\" FROM public.account_action_tokens WHERE id={ticket.Id}").SingleAsync());
        Assert.True(await Consume(verify, ticket, AccountActionPurpose.VerifyEmail));
    }

    [Theory]
    [InlineData(AccountActionPurpose.VerifyEmail, "UPDATE public.account_verification")]
    [InlineData(AccountActionPurpose.ResetPassword, "UPDATE public.users")]
    [InlineData(AccountActionPurpose.ResetPassword, "UPDATE public.account_action_tokens")]
    public async Task FaultAfterActualWrite_RollsBackAllAccountAndTokenChanges(AccountActionPurpose purpose, string statement)
    {
        var user = await Pending(); var ticket = await Ticket(user, purpose);
        await using var initial = TestConnectionHelper.CreateContext();
        var before = await new AccountSessionStore(initial).ReadAsync(user.Id, default);
        var fault = new FailAfterWrite(statement);
        await using (var db = FaultContext(fault))
            await Assert.ThrowsAsync<SyntheticWriteFailure>(() => Consume(db, ticket, purpose));
        Assert.Equal(1, fault.ActualWrites);
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.Equal(before, await new AccountSessionStore(verify).ReadAsync(user.Id, default));
        Assert.False(await new AccountActionStore(verify).MayLoginAsync(user.Id, default));
        Assert.True(await verify.Database.SqlQuery<bool>($"SELECT password_hash='synthetic-unusable-original' AS \"Value\" FROM public.users WHERE id={user.Id}").SingleAsync());
        Assert.True(await verify.Database.SqlQuery<bool>($"SELECT consumed_at IS NULL AS \"Value\" FROM public.account_action_tokens WHERE id={ticket.Id}").SingleAsync());
        Assert.True(await Consume(verify, ticket, purpose));
    }

    [Theory]
    [InlineData(AccountActionPurpose.VerifyEmail)]
    [InlineData(AccountActionPurpose.ResetPassword)]
    public async Task LostCommitAcknowledgement_ReturnsError_ButFreshContextSeesCompletedAction(AccountActionPurpose purpose)
    {
        var user = await Pending(); var ticket = await Ticket(user, purpose);
        await using var initial = TestConnectionHelper.CreateContext();
        var before = await new AccountSessionStore(initial).ReadAsync(user.Id, default);
        var fault = new LostCommit();
        await using (var db = FaultContext(fault))
            await Assert.ThrowsAsync<SyntheticCommitUnconfirmed>(() => Consume(db, ticket, purpose));
        Assert.True(fault.CommitObserved);
        await using var verify = TestConnectionHelper.CreateContext();
        var sessions = new AccountSessionStore(verify);
        Assert.True((await sessions.ReadAsync(user.Id, default))!.UpdatedAt > before!.UpdatedAt);
        Assert.True(await verify.Database.SqlQuery<bool>($"SELECT consumed_at IS NOT NULL AS \"Value\" FROM public.account_action_tokens WHERE id={ticket.Id}").SingleAsync());
        Assert.False(await Consume(verify, ticket, purpose));
        Assert.Equal(purpose == AccountActionPurpose.VerifyEmail, await new AccountActionStore(verify).MayLoginAsync(user.Id, default));
        if (purpose == AccountActionPurpose.ResetPassword)
            Assert.True(await verify.Database.SqlQuery<bool>($"SELECT password_hash='synthetic-unusable-replacement' AS \"Value\" FROM public.users WHERE id={user.Id}").SingleAsync());
    }

    [Fact]
    public async Task TwoDistinctResetTickets_RacingOnlyOneWins_AndInvalidatesTheOther()
    {
        var user = await Pending(); var a = await Ticket(user, AccountActionPurpose.ResetPassword); var b = await Ticket(user, AccountActionPurpose.ResetPassword);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var count = 0;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var calls = new[] { a, b }.Select(async ticket =>
        {
            await using var db = TestConnectionHelper.CreateContext(); await db.Database.OpenConnectionAsync(deadline.Token);
            if (Interlocked.Increment(ref count) == 2) ready.SetResult(); await ready.Task.WaitAsync(deadline.Token);
            return await Consume(db, ticket, AccountActionPurpose.ResetPassword, deadline.Token);
        });
        Assert.Equal(1, (await Task.WhenAll(calls)).Count(x => x));
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.Equal(1, await verify.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM public.account_action_tokens WHERE user_id={user.Id} AND consumed_at IS NOT NULL").SingleAsync());
        Assert.False(await Consume(verify, a, AccountActionPurpose.ResetPassword));
        Assert.False(await Consume(verify, b, AccountActionPurpose.ResetPassword));
    }

    [Fact]
    public async Task WrongDigest_DoesNotConsume_AndLogoutAllInvalidatesOutstandingToken()
    {
        var user = await Pending(); var ticket = await Ticket(user, AccountActionPurpose.ResetPassword);
        await using (var db = TestConnectionHelper.CreateContext())
        {
            Assert.False(await new AccountActionStore(db).ConsumeAsync(ticket.Id, AccountActionPurpose.ResetPassword,
                new byte[32], "synthetic-wrong-digest-hash", DateTimeOffset.UtcNow, default));
            Assert.True(await new AccountSessionStore(db).RevokeAllAsync(user.Id, default));
        }
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.False(await Consume(verify, ticket, AccountActionPurpose.ResetPassword));
        Assert.True(await verify.Database.SqlQuery<bool>($"SELECT consumed_at IS NULL AS \"Value\" FROM public.account_action_tokens WHERE id={ticket.Id}").SingleAsync());
    }

    [Theory]
    [InlineData(AccountActionPurpose.VerifyEmail, "UPDATE public.account_verification")]
    [InlineData(AccountActionPurpose.ResetPassword, "UPDATE public.users")]
    [InlineData(AccountActionPurpose.ResetPassword, "UPDATE public.account_action_tokens")]
    public async Task ClientDisconnectAfterActualWrite_FreshConnectionSeesNoPartialAction(AccountActionPurpose purpose, string statement)
    {
        var user = await Pending(); var ticket = await Ticket(user, purpose);
        await using var initial = TestConnectionHelper.CreateContext();
        var before = await new AccountSessionStore(initial).ReadAsync(user.Id, default);
        var fault = new DisconnectAfterWrite(statement);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await using (var db = FaultContext(fault))
        {
            // Only this test-owned client connection is closed. No server/backend kill,
            // transport mutation, or inference about a lost COMMIT acknowledgement.
            var error = await Record.ExceptionAsync(() => Consume(db, ticket, purpose, deadline.Token)
                .WaitAsync(deadline.Token));
            Assert.NotNull(error);
            Assert.False(deadline.IsCancellationRequested);
        }
        Assert.Equal(1, fault.ActualWrites);
        Assert.True(fault.ConnectionClosed);
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.Equal(before, await new AccountSessionStore(verify).ReadAsync(user.Id, deadline.Token));
        Assert.False(await new AccountActionStore(verify).MayLoginAsync(user.Id, deadline.Token));
        Assert.True(await verify.Database.SqlQuery<bool>($"SELECT password_hash='synthetic-unusable-original' AS \"Value\" FROM public.users WHERE id={user.Id}").SingleAsync(deadline.Token));
        Assert.True(await verify.Database.SqlQuery<bool>($"SELECT consumed_at IS NULL AS \"Value\" FROM public.account_action_tokens WHERE id={ticket.Id}").SingleAsync(deadline.Token));
        Assert.True(await Consume(verify, ticket, purpose, deadline.Token));
    }

    private sealed class DisconnectAfterWrite(string prefix) : DbCommandInterceptor
    {
        internal int ActualWrites;
        internal bool ConnectionClosed;
        public override async ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData data, int result, CancellationToken ct = default)
        {
            if (command.CommandText.TrimStart().StartsWith(prefix, StringComparison.Ordinal))
            {
                Assert.Equal(1, result); ActualWrites++;
                await command.Connection!.CloseAsync();
                ConnectionClosed = command.Connection.State == System.Data.ConnectionState.Closed;
                throw new SyntheticWriteFailure();
            }
            return result;
        }
    }

    private sealed class SyntheticWriteFailure : Exception { }
    private sealed class SyntheticCommitUnconfirmed : Exception { }
    private sealed class FailAfterWrite(string prefix) : DbCommandInterceptor
    {
        internal int ActualWrites;
        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData data, int result, CancellationToken ct = default)
        {
            if (command.CommandText.TrimStart().StartsWith(prefix, StringComparison.Ordinal))
            { Assert.Equal(1, result); ActualWrites++; throw new SyntheticWriteFailure(); }
            return ValueTask.FromResult(result);
        }
    }
    private sealed class LostCommit : DbTransactionInterceptor
    {
        internal bool CommitObserved;
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData data, CancellationToken ct = default)
        { CommitObserved = true; throw new SyntheticCommitUnconfirmed(); }
    }
}

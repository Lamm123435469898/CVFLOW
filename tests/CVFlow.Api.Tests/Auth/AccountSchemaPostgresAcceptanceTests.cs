using CVFlow.Api.Tests.PostgresAcceptance;
using CVFlow.Application.Auth;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.AI;
using CVFlow.Infrastructure.Auth;
using CVFlow.Infrastructure.Marketplace;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Tests.Persistence;
using Microsoft.EntityFrameworkCore;
using Moq;
using CVFlow.Infrastructure.Persistence.Repositories;
using Xunit;

namespace CVFlow.Api.Tests.Auth;

// NOT part of the Core suite. Requires separately approved schema + runtime grants.
// Prepared/compiled offline; do not claim PASS until actually executed after that approval.
public sealed class AccountSchemaPostgresAcceptanceTests
{
    private static async Task Guard()
    {
        await CoreDatabaseAcceptanceTests.Guard();
        await using var db = TestConnectionHelper.CreateContext();
        var schema = await db.Database.SqlQuery<bool>($"""
            SELECT to_regclass('public.account_verification') IS NOT NULL
              AND to_regclass('public.account_action_tokens') IS NOT NULL
              AND to_regclass('public.provider_request_budgets') IS NOT NULL AS "Value"
            """).SingleAsync();
        Assert.True(schema, "New schema not approved/installed; no fixture writes performed");
    }
    private static async Task<User> Seed()
    {
        await Guard();
        var user = new User { Id = Guid.NewGuid(), Email = "synthetic-account-" + Guid.NewGuid().ToString("N") + "@example.invalid",
            PasswordHash = "synthetic-non-login-fixture", Role = UserRole.Candidate, IsActive = true,
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
        await using var db = TestConnectionHelper.CreateContext();
        Assert.True(await new MarketplaceStore(db, new() { Enabled = true }).RegisterCandidateAsync(user, default));
        return user;
    }
    private static (Guid Id, byte[] Digest) Material(AccountActionPurpose purpose)
    {
        var id = Guid.NewGuid();
        var token = id.ToString("N") + "." + Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        return (id, AccountActionService.Digest(purpose, token));
    }
    private static async Task<(Guid Id, byte[] Digest)> Issue(User user, AccountActionPurpose purpose)
    {
        var material = Material(purpose); var now = DateTimeOffset.UtcNow;
        await using var db = TestConnectionHelper.CreateContext();
        var receipt = await new AccountActionStore(db).IssueAsync(user.Email, material.Id, purpose, material.Digest, now,
            now + AccountActionOptions.Lifetime(purpose), default);
        Assert.NotNull(receipt); Assert.Equal(user.Id, receipt.UserId); return material;
    }
    [Fact]
    public async Task NewAccountPending_ConcurrentVerificationConsumesOnce_PreservesSuspension()
    {
        var user = await Seed(); var ticket = await Issue(user, AccountActionPurpose.VerifyEmail);
        await using (var db = TestConnectionHelper.CreateContext())
        {
            Assert.False(await new AccountActionStore(db).MayLoginAsync(user.Id, default));
            await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));
        }
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var tasks = Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var db = TestConnectionHelper.CreateContext();
            return await new AccountActionStore(db).ConsumeAsync(ticket.Id, AccountActionPurpose.VerifyEmail, ticket.Digest, null,
                DateTimeOffset.UtcNow, deadline.Token);
        });
        Assert.Equal(1, (await Task.WhenAll(tasks)).Count(x => x));
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.False((await new AccountSessionStore(verify).ReadAsync(user.Id, default))!.IsActive);
    }
    [Fact]
    public async Task ResetChangesOnlySyntheticAccount_RevokesStamp_DoesNotVerify()
    {
        var user = await Seed(); var ticket = await Issue(user, AccountActionPurpose.ResetPassword);
        await using var initial = TestConnectionHelper.CreateContext();
        var before = await new AccountSessionStore(initial).ReadAsync(user.Id, default);
        const string replacementHash = "synthetic-updated-non-login-fixture";
        await using (var db = TestConnectionHelper.CreateContext())
            Assert.True(await new AccountActionStore(db).ConsumeAsync(ticket.Id, AccountActionPurpose.ResetPassword, ticket.Digest,
                replacementHash, DateTimeOffset.UtcNow, default));
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.True((await new AccountSessionStore(verify).ReadAsync(user.Id, default))!.UpdatedAt > before!.UpdatedAt);
        Assert.False(await new AccountActionStore(verify).MayLoginAsync(user.Id, default));
        Assert.True(await verify.Database.SqlQuery<bool>($"SELECT password_hash={replacementHash} AS \"Value\" FROM public.users WHERE id={user.Id}").SingleAsync());
        Assert.False(await new AccountActionStore(verify).ConsumeAsync(ticket.Id, AccountActionPurpose.ResetPassword, ticket.Digest,
            replacementHash, DateTimeOffset.UtcNow, default));
    }
    [Fact]
    public async Task RealPasswordRoundTrip_PendingDenied_VerifyAllows_ResetRejectsOldPassword()
    {
        var user = await Seed(); var hasher = new PasswordHasher();
        const string oldPassword = "synthetic-original-password-only";
        const string newPassword = "synthetic-replacement-password-only";
        var oldHash = hasher.HashPassword(oldPassword);
        await using (var db = TestConnectionHelper.CreateContext())
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE public.users SET password_hash={oldHash} WHERE id={user.Id}");
        var jwt = new Mock<IJwtTokenGenerator>();
        jwt.Setup(j => j.GenerateToken(It.IsAny<User>())).Returns(("synthetic-non-jwt-receipt", DateTime.UtcNow.AddMinutes(5)));
        async Task<bool> Login(string password)
        {
            await using var db = TestConnectionHelper.CreateContext();
            return (await new AuthService(new UserPersistence(db), hasher, jwt.Object,
                new() { Enabled = true }, new AccountActionStore(db)).LoginAsync(user.Email, password)).Success;
        }
        Assert.False(await Login(oldPassword));
        var verification = await Issue(user, AccountActionPurpose.VerifyEmail);
        await using (var db = TestConnectionHelper.CreateContext())
            Assert.True(await new AccountActionStore(db).ConsumeAsync(verification.Id, AccountActionPurpose.VerifyEmail,
                verification.Digest, null, DateTimeOffset.UtcNow, default));
        Assert.True(await Login(oldPassword));
        var reset = await Issue(user, AccountActionPurpose.ResetPassword);
        await using (var db = TestConnectionHelper.CreateContext())
            Assert.True(await new AccountActionStore(db).ConsumeAsync(reset.Id, AccountActionPurpose.ResetPassword,
                reset.Digest, hasher.HashPassword(newPassword), DateTimeOffset.UtcNow, default));
        Assert.False(await Login(oldPassword)); Assert.True(await Login(newPassword));
    }
    [Fact]
    public async Task ParallelRequests_ShareThreePerHourLimitAcrossIndependentContexts()
    {
        var user = await Seed();
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var count = 0;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var calls = Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var db = TestConnectionHelper.CreateContext(); await db.Database.OpenConnectionAsync(deadline.Token);
            if (Interlocked.Increment(ref count) == 8) ready.SetResult(); await ready.Task.WaitAsync(deadline.Token);
            var material = Material(AccountActionPurpose.ResetPassword); var now = DateTimeOffset.UtcNow;
            return await new AccountActionStore(db).IssueAsync(user.Email, material.Id, AccountActionPurpose.ResetPassword,
                material.Digest, now, now.AddMinutes(30), deadline.Token);
        });
        Assert.Equal(3, (await Task.WhenAll(calls)).Count(x => x != null));
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.Equal(3, await verify.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM public.account_action_tokens WHERE user_id={user.Id}").SingleAsync());
    }
    [Fact]
    public async Task WrongPurposeOrChangedEmail_Denies_ExistingVerificationBecomesPending()
    {
        var user = await Seed(); var verifyTicket = await Issue(user, AccountActionPurpose.VerifyEmail);
        await using (var db = TestConnectionHelper.CreateContext())
        {
            var store = new AccountActionStore(db);
            Assert.False(await store.ConsumeAsync(verifyTicket.Id, AccountActionPurpose.ResetPassword, verifyTicket.Digest,
                "synthetic-hash", DateTimeOffset.UtcNow, default));
            Assert.True(await store.ConsumeAsync(verifyTicket.Id, AccountActionPurpose.VerifyEmail, verifyTicket.Digest, null, DateTimeOffset.UtcNow, default));
            Assert.True(await store.MayLoginAsync(user.Id, default));
        }
        var reset = await Issue(user, AccountActionPurpose.ResetPassword);
        await using (var db = TestConnectionHelper.CreateContext())
            await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Email, "changed-" + user.Id.ToString("N") + "@example.invalid"));
        await using var verify = TestConnectionHelper.CreateContext(); var changed = new AccountActionStore(verify);
        Assert.False(await changed.MayLoginAsync(user.Id, default));
        Assert.False(await changed.ConsumeAsync(reset.Id, AccountActionPurpose.ResetPassword, reset.Digest, "synthetic-hash", DateTimeOffset.UtcNow, default));
    }
    [Fact]
    public async Task ProviderCounter_FirstRunOnly_PersistsAcrossContexts_ConcurrentCapSeven()
    {
        await Guard();
        await using (var db = TestConnectionHelper.CreateContext())
        {
            var occupied = await db.Database.SqlQuery<bool>($"""
                SELECT EXISTS(SELECT 1 FROM public.provider_request_budgets
                  WHERE utc_day=(clock_timestamp() AT TIME ZONE 'UTC')::date) AS "Value"
                """).SingleAsync();
            Assert.False(occupied, "Budget row already exists: require a fresh approved test target/day; never reset retained counters");
        }
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var count = 0;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var tasks = Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var db = TestConnectionHelper.CreateContext(); await db.Database.OpenConnectionAsync(deadline.Token);
            if (Interlocked.Increment(ref count) == 8) ready.SetResult(); await ready.Task.WaitAsync(deadline.Token);
            return await new ProviderBudgetStore(db).TryReserveAsync(7, deadline.Token);
        });
        Assert.Equal(7, (await Task.WhenAll(tasks)).Count(x => x));
        await using var verify = TestConnectionHelper.CreateContext();
        Assert.False(await new ProviderBudgetStore(verify).TryReserveAsync(7, default));
        Assert.False(await new ProviderBudgetStore(verify).TryReserveAsync(8, default));
        Assert.Equal(7, await verify.Database.SqlQuery<int>($"SELECT used AS \"Value\" FROM public.provider_request_budgets WHERE utc_day=(clock_timestamp() AT TIME ZONE 'UTC')::date").SingleAsync());
    }
}

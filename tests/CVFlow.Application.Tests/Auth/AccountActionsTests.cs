using CVFlow.Application.Auth;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace CVFlow.Application.Tests.Auth;

// All recipients, passwords and tokens are disposable synthetic test data. No network/DB.
public sealed class AccountActionsTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 10, 29, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private sealed class Hasher : IPasswordHasher
    {
        public int Hashes;
        public Action? AfterHash;
        public string HashPassword(string value) { Hashes++; AfterHash?.Invoke(); return "synthetic-hash"; }
        public bool VerifyHashedPassword(string hash, string value) => false;
    }
    private sealed class CapturedLog : ILogger<AccountActionService>
    {
        public readonly List<string> Lines = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> formatter) => Lines.Add(formatter(state, error));
    }
    private sealed class Mail : IAccountActionMail
    {
        public bool IsAvailable { get; set; } = true;
        public bool Fail;
        public Action? AfterSend;
        public readonly List<AccountActionMail> Messages = new();
        public Task SendAsync(AccountActionMail mail, CancellationToken ct)
        { Messages.Add(mail); if (Fail) throw new Exception("synthetic provider exception must not be logged"); AfterSend?.Invoke(); return Task.CompletedTask; }
    }
    private sealed class Store : IAccountActionStore
    {
        private readonly object gate = new();
        public string Email = "synthetic@example.invalid";
        public bool Exists = true, Active = true;
        public bool? Verified = false;
        public int Version, Changes, Requests;
        public Action? AfterIssue;
        public Action? AfterConsume;
        public string? PasswordHash;
        public readonly Dictionary<Guid, Entry> Tokens = new();
        public sealed record Entry(AccountActionPurpose Purpose, byte[] Digest, DateTimeOffset Created,
            DateTimeOffset Expires, string Email, int Version) { public bool Consumed; }
        public Task<AccountActionDelivery?> IssueAsync(string email, Guid id, AccountActionPurpose purpose, byte[] digest,
            DateTimeOffset now, DateTimeOffset expires, CancellationToken ct)
        {
            lock (gate)
            {
                Requests++;
                if (!Exists || !Active || email != Email || (purpose == AccountActionPurpose.VerifyEmail && Verified != false) ||
                    Tokens.Values.Count(t => t.Created > now.AddHours(-1)) >= 3) return Task.FromResult<AccountActionDelivery?>(null);
                Tokens.Add(id, new(purpose, digest.ToArray(), now, expires, Email, Version));
                AfterIssue?.Invoke();
                return Task.FromResult<AccountActionDelivery?>(new(Guid.Parse("00000000-0000-4000-8000-000000000001"), Email));
            }
        }
        public Task<bool> ConsumeAsync(Guid id, AccountActionPurpose purpose, byte[] digest, string? hash, DateTimeOffset now, CancellationToken ct)
        {
            lock (gate)
            {
                if (!Tokens.TryGetValue(id, out var row) || row.Consumed || row.Purpose != purpose || row.Expires <= now ||
                    row.Email != Email || row.Version != Version || !CryptographicOperations.FixedTimeEquals(row.Digest, digest) ||
                    (purpose == AccountActionPurpose.ResetPassword && !Active)) return Task.FromResult(false);
                if (purpose == AccountActionPurpose.VerifyEmail) Verified = true; else PasswordHash = hash;
                Version++; Changes++; row.Consumed = true; AfterConsume?.Invoke(); return Task.FromResult(true);
            }
        }
        public Task<bool> MayLoginAsync(Guid id, CancellationToken ct) => Task.FromResult(Exists && Active && Verified != false);
    }
    private sealed class Fixture
    {
        public readonly Store Store = new(); public readonly Mail Mail = new(); public readonly Hasher Hasher = new();
        public readonly Clock Clock = new(); public readonly CapturedLog Log = new();
        public readonly AccountActionOptions Options = new() { Enabled = true, PublicOrigin = "https://cvflow.example.invalid" };
        public AccountActionService Service => new(Store, Mail, Hasher, Options, Clock, Log);
        public string Token => Mail.Messages.Last().Link.Fragment.Split("&token=", StringSplitOptions.None)[1];
        public Task Issue(AccountActionPurpose purpose) => Service.RequestAsync(Store.Email, purpose, default);
        public Task<bool> Redeem(AccountActionPurpose purpose) => Service.RedeemAsync(Token, purpose,
            purpose == AccountActionPurpose.ResetPassword ? "synthetic-password-only" : null, default);
    }

    [Theory]
    [InlineData(AccountActionPurpose.VerifyEmail, 1440)]
    [InlineData(AccountActionPurpose.ResetPassword, 30)]
    public async Task ApprovedLifetime_DigestOnlyStorage_FixedHttpsFragment(AccountActionPurpose purpose, int minutes)
    {
        var f = new Fixture(); await f.Issue(purpose);
        var row = Assert.Single(f.Store.Tokens.Values); Assert.Equal(TimeSpan.FromMinutes(minutes), row.Expires - row.Created);
        Assert.Equal(32, row.Digest.Length);
        var link = Assert.Single(f.Mail.Messages).Link;
        Assert.Equal("https", link.Scheme); Assert.Equal("cvflow.example.invalid", link.Host); Assert.Empty(link.Query);
        Assert.Equal(76, f.Token.Length);
        Assert.True(CryptographicOperations.FixedTimeEquals(row.Digest, AccountActionService.Digest(purpose, f.Token)));
    }
    [Theory]
    [InlineData(AccountActionPurpose.VerifyEmail)]
    [InlineData(AccountActionPurpose.ResetPassword)]
    public async Task ConcurrentReplay_ExactlyOneChange(AccountActionPurpose purpose)
    {
        var f = new Fixture(); await f.Issue(purpose);
        var result = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => f.Redeem(purpose))));
        Assert.Equal(1, result.Count(x => x)); Assert.Equal(1, f.Store.Changes);
        Assert.False(await f.Redeem(purpose));
    }
    [Theory]
    [InlineData(AccountActionPurpose.VerifyEmail)]
    [InlineData(AccountActionPurpose.ResetPassword)]
    public async Task ExpiryAtExactBoundary_Denies(AccountActionPurpose purpose)
    { var f = new Fixture(); await f.Issue(purpose); f.Clock.Now += AccountActionOptions.Lifetime(purpose); Assert.False(await f.Redeem(purpose)); Assert.Equal(0, f.Store.Changes); }
    [Theory]
    [InlineData(AccountActionPurpose.VerifyEmail, AccountActionPurpose.ResetPassword)]
    [InlineData(AccountActionPurpose.ResetPassword, AccountActionPurpose.VerifyEmail)]
    public async Task PurposeSubstitution_DoesNotConsumeOriginal(AccountActionPurpose issued, AccountActionPurpose wrong)
    { var f = new Fixture(); await f.Issue(issued); Assert.False(await f.Redeem(wrong)); Assert.True(await f.Redeem(issued)); }
    [Fact]
    public async Task CombinedPersistentQuota_ResetsAndVerificationShareThreeRequests()
    {
        var f = new Fixture(); await f.Issue(AccountActionPurpose.VerifyEmail); await f.Issue(AccountActionPurpose.ResetPassword);
        await f.Issue(AccountActionPurpose.VerifyEmail); await f.Issue(AccountActionPurpose.ResetPassword);
        Assert.Equal(3, f.Mail.Messages.Count); Assert.Equal(3, f.Store.Tokens.Count);
        f.Clock.Now += TimeSpan.FromHours(1); await f.Issue(AccountActionPurpose.ResetPassword); Assert.Equal(4, f.Mail.Messages.Count);
    }
    [Theory]
    [InlineData("unknown")]
    [InlineData("inactive")]
    [InlineData("verified")]
    [InlineData("legacy")]
    public async Task IneligibleVerification_RequestReturnsNoIdentityAndNoMail(string condition)
    {
        var f = new Fixture(); if (condition == "unknown") f.Store.Exists = false;
        if (condition == "inactive") f.Store.Active = false; if (condition == "verified") f.Store.Verified = true;
        if (condition == "legacy") f.Store.Verified = null;
        await f.Issue(AccountActionPurpose.VerifyEmail); Assert.Empty(f.Mail.Messages); Assert.Empty(f.Store.Tokens);
    }
    [Fact]
    public async Task SuspensionIsNotReversedByVerification_ResetCannotChangeSuspendedPassword()
    {
        var f = new Fixture(); await f.Issue(AccountActionPurpose.VerifyEmail); f.Store.Active = false;
        Assert.True(await f.Redeem(AccountActionPurpose.VerifyEmail)); Assert.False(f.Store.Active);
        Assert.False(await f.Store.MayLoginAsync(Guid.NewGuid(), default));
        var g = new Fixture(); await g.Issue(AccountActionPurpose.ResetPassword); g.Store.Active = false;
        Assert.False(await g.Redeem(AccountActionPurpose.ResetPassword)); Assert.Null(g.Store.PasswordHash);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChangedEmailOrSessionStamp_InvalidatesPriorAction(bool email)
    {
        var f = new Fixture(); await f.Issue(AccountActionPurpose.ResetPassword);
        if (email) f.Store.Email = "changed@example.invalid"; else f.Store.Version++;
        Assert.False(await f.Redeem(AccountActionPurpose.ResetPassword)); Assert.Equal(0, f.Store.Changes);
    }
    [Fact]
    public async Task Reset_DoesNotVerifyOrAutoLogin_AndInvalidatesOtherIssuedTokens()
    {
        var f = new Fixture(); await f.Issue(AccountActionPurpose.VerifyEmail); var verifyToken = f.Token;
        await f.Issue(AccountActionPurpose.ResetPassword); Assert.True(await f.Redeem(AccountActionPurpose.ResetPassword));
        Assert.False(f.Store.Verified); Assert.False(await f.Store.MayLoginAsync(Guid.NewGuid(), default));
        Assert.Equal(1, f.Store.Version);
        Assert.False(await f.Service.RedeemAsync(verifyToken, AccountActionPurpose.VerifyEmail, null, default));
    }
    [Fact]
    public async Task UnavailableOrDisabled_DeniesBeforeLookup_ForEveryAddress()
    {
        var f = new Fixture(); f.Options.Enabled = false;
        await Assert.ThrowsAsync<AccountActionUnavailableException>(() => f.Issue(AccountActionPurpose.ResetPassword));
        f.Options.Enabled = true; f.Mail.IsAvailable = false;
        await Assert.ThrowsAsync<AccountActionUnavailableException>(() => f.Issue(AccountActionPurpose.ResetPassword));
        Assert.Equal(0, f.Store.Requests);
    }
    [Theory]
    [InlineData("http://cvflow.example.invalid")]
    [InlineData("https://user@cvflow.example.invalid")]
    [InlineData("https://cvflow.example.invalid/path")]
    [InlineData("https://cvflow.example.invalid/?next=other")]
    [InlineData("https://cvflow.example.invalid/#fragment")]
    [InlineData("https://cvflow.example.invalid:8443")]
    public async Task InvalidOrigin_RejectsBeforeLookup(string origin)
    { var f = new Fixture(); f.Options.PublicOrigin = origin; await Assert.ThrowsAsync<InvalidOperationException>(() => f.Issue(AccountActionPurpose.ResetPassword)); Assert.Equal(0, f.Store.Requests); }
    [Fact]
    public async Task FailedDelivery_NoAutomaticRetry_NoSecretsInLogsOrDtoSerialization()
    {
        var f = new Fixture(); f.Mail.Fail = true; await f.Issue(AccountActionPurpose.ResetPassword);
        Assert.Single(f.Mail.Messages); Assert.Single(f.Log.Lines);
        var output = string.Join(" ", f.Log.Lines) + f.Mail.Messages[0] + JsonSerializer.Serialize(f.Mail.Messages[0]);
        Assert.True(!output.Contains(f.Token) && !output.Contains(f.Store.Email) && !output.Contains("synthetic provider exception"), "Account mail data leaked");
    }
    [Theory]
    [InlineData(AccountActionPurpose.VerifyEmail)]
    [InlineData(AccountActionPurpose.ResetPassword)]
    public async Task CancellationAfterTokenPersistence_DoesNotBeginMailSend(AccountActionPurpose purpose)
    {
        var f = new Fixture(); using var cancel = new CancellationTokenSource();
        f.Store.AfterIssue = cancel.Cancel;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => f.Service.RequestAsync(f.Store.Email, purpose, cancel.Token));
        Assert.Single(f.Store.Tokens); // The committed digest is retained; no compensation/delete or retry.
        Assert.Empty(f.Mail.Messages); Assert.Empty(f.Log.Lines);
    }
    [Fact]
    public async Task AlreadyCanceledRequest_DoesNotLookupOrPersistToken()
    {
        var f = new Fixture(); using var cancel = new CancellationTokenSource(); cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => f.Service.RequestAsync(f.Store.Email, AccountActionPurpose.ResetPassword, cancel.Token));
        Assert.Equal(0, f.Store.Requests); Assert.Empty(f.Store.Tokens); Assert.Empty(f.Mail.Messages);
    }
    [Fact]
    public async Task AlreadyCanceledRedemption_DoesNotHashOrMutate_ExplicitRetryStillWorks()
    {
        var f = new Fixture(); await f.Issue(AccountActionPurpose.ResetPassword);
        using var cancel = new CancellationTokenSource(); cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => f.Service.RedeemAsync(f.Token, AccountActionPurpose.ResetPassword, "synthetic-password-only", cancel.Token));
        Assert.Equal(0, f.Hasher.Hashes); Assert.Equal(0, f.Store.Changes);
        Assert.True(await f.Redeem(AccountActionPurpose.ResetPassword));
    }
    [Fact]
    public async Task CancellationDuringSynchronousHash_DoesNotBeginStoreMutation()
    {
        var f = new Fixture(); await f.Issue(AccountActionPurpose.ResetPassword);
        using var cancel = new CancellationTokenSource(); f.Hasher.AfterHash = cancel.Cancel;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => f.Service.RedeemAsync(f.Token, AccountActionPurpose.ResetPassword, "synthetic-password-only", cancel.Token));
        Assert.Equal(1, f.Hasher.Hashes); Assert.Equal(0, f.Store.Changes);
        Assert.False(Assert.Single(f.Store.Tokens.Values).Consumed);
        f.Hasher.AfterHash = null;
        Assert.True(await f.Redeem(AccountActionPurpose.ResetPassword));
    }
    [Fact]
    public async Task MailReturnsSuccessAfterCancellation_DigestRemainsAndNoAutomaticResendOccurs()
    {
        var f = new Fixture(); using var cancel = new CancellationTokenSource(); f.Mail.AfterSend = cancel.Cancel;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => f.Service.RequestAsync(f.Store.Email, AccountActionPurpose.ResetPassword, cancel.Token));
        Assert.Single(f.Mail.Messages); Assert.Single(f.Store.Tokens); Assert.Empty(f.Log.Lines);
    }
    [Theory]
    [InlineData(AccountActionPurpose.VerifyEmail)]
    [InlineData(AccountActionPurpose.ResetPassword)]
    public async Task StoreReturnsSuccessAfterCanceledRedemption_StateIsRetainedAndNotReportedAsSuccess(AccountActionPurpose purpose)
    {
        var f = new Fixture(); await f.Issue(purpose);
        using var cancel = new CancellationTokenSource(); f.Store.AfterConsume = cancel.Cancel;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => f.Service.RedeemAsync(f.Token, purpose,
            purpose == AccountActionPurpose.ResetPassword ? "synthetic-only-password" : null, cancel.Token));
        Assert.Equal(1, f.Store.Changes); Assert.True(Assert.Single(f.Store.Tokens.Values).Consumed);
        f.Store.AfterConsume = null; Assert.False(await f.Redeem(purpose)); Assert.Equal(1, f.Store.Changes);
    }
    [Theory]
    [InlineData("")]
    [InlineData("not-a-token")]
    [InlineData("00000000000000000000000000000000.AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task InvalidTokenFormat_DeniesBeforePasswordHash(string token)
    { var f = new Fixture(); Assert.False(await f.Service.RedeemAsync(token, AccountActionPurpose.ResetPassword, "synthetic-password-only", default)); Assert.Equal(0, f.Hasher.Hashes); }
    [Theory]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("            ")]
    [InlineData(null)]
    public async Task InvalidResetPassword_CannotReachMutation(string? password)
    { var f = new Fixture(); await f.Issue(AccountActionPurpose.ResetPassword); await Assert.ThrowsAsync<AccountActionInputException>(() => f.Service.RedeemAsync(f.Token, AccountActionPurpose.ResetPassword, password, default)); Assert.Equal(0, f.Store.Changes); }
}

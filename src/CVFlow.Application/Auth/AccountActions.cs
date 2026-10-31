using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace CVFlow.Application.Auth;

public enum AccountActionPurpose { VerifyEmail, ResetPassword }

// Approved policy. Disabled until schema, mail adapter and rollout prerequisites are reviewed.
public sealed class AccountActionOptions
{
    public bool Enabled { get; set; }
    public string PublicOrigin { get; set; } = "";
    public static TimeSpan Lifetime(AccountActionPurpose purpose) => purpose switch
    {
        AccountActionPurpose.VerifyEmail => TimeSpan.FromHours(24),
        AccountActionPurpose.ResetPassword => TimeSpan.FromMinutes(30),
        _ => throw new ArgumentOutOfRangeException(nameof(purpose))
    };
    public const int RequestsPerHour = 3;
    public Uri TrustedOrigin()
    {
        if (!Uri.TryCreate(PublicOrigin, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.Port != 443 || uri.UserInfo.Length != 0 || uri.AbsolutePath != "/" ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidOperationException("A fixed HTTPS account origin is required.");
        return uri;
    }
}

public sealed class AccountActionDelivery(Guid userId, string recipient)
{
    public Guid UserId { get; } = userId;
    [JsonIgnore] public string Recipient { get; } = recipient;
    public override string ToString() => "AccountActionDelivery [REDACTED]";
}

public sealed class AccountActionMail(string recipient, Uri link, AccountActionPurpose purpose)
{
    [JsonIgnore] public string Recipient { get; } = recipient;
    [JsonIgnore] public Uri Link { get; } = link;
    public AccountActionPurpose Purpose { get; } = purpose;
    public override string ToString() => "AccountActionMail [REDACTED]";
}

public interface IAccountActionMail
{
    bool IsAvailable { get; }
    Task SendAsync(AccountActionMail mail, CancellationToken ct);
}

public interface IAccountActionStore
{
    // Transaction: lock account, enforce combined 3/hour, persist digest and account/email version.
    // Unknown/ineligible/quota-exhausted addresses all return null; never persist a raw token.
    Task<AccountActionDelivery?> IssueAsync(string email, Guid tokenId, AccountActionPurpose purpose,
        byte[] digest, DateTimeOffset now, DateTimeOffset expiresAt, CancellationToken ct);
    // Transaction: lock account then token, recheck purpose/email/version/expiry/consumption,
    // consume once, update verification OR password + monotonic session stamp; never activate a user.
    Task<bool> ConsumeAsync(Guid tokenId, AccountActionPurpose purpose, byte[] digest,
        string? newPasswordHash, DateTimeOffset now, CancellationToken ct);
    Task<bool> MayLoginAsync(Guid userId, CancellationToken ct);
}

public sealed class AccountActionUnavailableException() : Exception("Account action service unavailable.");
public sealed class AccountActionInputException() : Exception("Invalid account action input.");

public sealed class AccountActionService(IAccountActionStore store, IAccountActionMail mail,
    IPasswordHasher hasher, AccountActionOptions options, TimeProvider time, ILogger<AccountActionService> logger)
{
    public async Task RequestAsync(string email, AccountActionPurpose purpose, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        EnsureAvailable();
        if (!Enum.IsDefined(purpose)) throw new AccountActionInputException();
        email = Normalize(email);
        var id = Guid.NewGuid();
        var secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var token = id.ToString("N") + "." + secret;
        var now = time.GetUtcNow();
        var delivery = await store.IssueAsync(email, id, purpose, Digest(purpose, token), now,
            now + AccountActionOptions.Lifetime(purpose), ct);
        // Issuance may already have committed when cancellation arrives. Retain
        // that digest, but never begin a new mail side effect after cancellation.
        ct.ThrowIfCancellationRequested();
        if (delivery == null) return;
        var action = purpose == AccountActionPurpose.VerifyEmail ? "verify-email" : "reset-password";
        // Never derives the origin from request Host/Forwarded headers. No query-string token.
        var link = new Uri(options.TrustedOrigin(), "account#action=" + action + "&token=" + token);
        ct.ThrowIfCancellationRequested();
        try
        {
            await mail.SendAsync(new AccountActionMail(delivery.Recipient, link, purpose), ct);
            ct.ThrowIfCancellationRequested(); // Delivery may have happened; never resend or refund.
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception)
        {
            logger.LogWarning("Account mail outcome is unconfirmed; no automatic resend.");
            // Public acknowledgement is acceptance of the REQUEST, never proof of delivery.
            // Do not expose address existence via a different status on provider failure.
            // No automatic retry; digest expires normally, including uncertain delivery.
        }
    }

    public async Task<bool> RedeemAsync(string token, AccountActionPurpose purpose, string? password, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        EnsureAvailable();
        if (!Enum.IsDefined(purpose)) throw new AccountActionInputException();
        if (!TryToken(token, out var id)) return false;
        if (purpose == AccountActionPurpose.ResetPassword && (string.IsNullOrWhiteSpace(password) || password.Length is < 12 or > 128))
            throw new AccountActionInputException();
        if (purpose == AccountActionPurpose.VerifyEmail && password != null) throw new AccountActionInputException();
        var hash = purpose == AccountActionPurpose.ResetPassword ? hasher.HashPassword(password!) : null;
        ct.ThrowIfCancellationRequested();
        var consumed = await store.ConsumeAsync(id, purpose, Digest(purpose, token), hash, time.GetUtcNow(), ct);
        ct.ThrowIfCancellationRequested(); // A completed/uncertain commit is not undone on cancellation.
        return consumed;
    }

    private void EnsureAvailable()
    {
        if (!options.Enabled || !mail.IsAvailable) throw new AccountActionUnavailableException();
        options.TrustedOrigin();
    }
    public static string Normalize(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 255) throw new AccountActionInputException();
        var value = email.Trim().ToLowerInvariant();
        if (!MailAddress.TryCreate(value, out var parsed) || parsed.Address != value) throw new AccountActionInputException();
        return value;
    }
    private static bool TryToken(string? token, out Guid id)
    {
        id = Guid.Empty;
        return token is { Length: 76 } && token[32] == '.' && Guid.TryParseExact(token[..32], "N", out id) && id != Guid.Empty &&
            token[33..].All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
    }
    public static byte[] Digest(AccountActionPurpose purpose, string token) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(((int)purpose).ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + token));
}

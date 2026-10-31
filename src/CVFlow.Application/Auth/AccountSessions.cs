using System.Globalization;

namespace CVFlow.Application.Auth;

public sealed record AccountSessionState(bool IsActive, string Role, DateTime UpdatedAt);

public interface IAccountSessionStore
{
    // Metadata only: no password hash, email or other personal data.
    Task<AccountSessionState?> ReadAsync(Guid userId, CancellationToken ct);
    Task<bool> RevokeAllAsync(Guid userId, CancellationToken ct);
}

public interface IAccountSessionValidator
{
    Task<bool> ValidateAsync(Guid userId, string role, string version, CancellationToken ct);
}

public static class AccountSessionVersion
{
    public const string Claim = "cvflow_session_version";
    // PostgreSQL timestamps have microsecond precision. This is signed metadata, not a secret.
    public static string From(DateTime updatedAt) => (updatedAt.Ticks / 10).ToString(CultureInfo.InvariantCulture);
}

public sealed class AccountSessionValidator(IAccountSessionStore store, AccountActionOptions? actions = null,
    IAccountActionStore? actionStore = null) : IAccountSessionValidator
{
    public async Task<bool> ValidateAsync(Guid userId, string role, string version, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (userId == Guid.Empty || role is not ("Recruiter" or "Admin" or "Candidate") ||
            string.IsNullOrWhiteSpace(version) || version.Length > 18 ||
            !long.TryParse(version, NumberStyles.None, CultureInfo.InvariantCulture, out _)) return false;
        var state = await store.ReadAsync(userId, ct);
        ct.ThrowIfCancellationRequested();
        if (state is not { IsActive: true } || state.Role != role || AccountSessionVersion.From(state.UpdatedAt) != version) return false;
        var allowed = actions?.Enabled != true || (actionStore != null && await actionStore.MayLoginAsync(userId, ct));
        ct.ThrowIfCancellationRequested();
        return allowed;
    }
}

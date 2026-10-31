using System.Security.Cryptography;
using CVFlow.Application.Auth;
using CVFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Auth;

// Requires the separately approved account_actions_001.sql. No auto-provisioning.
public sealed class AccountActionStore(CVFlowDbContext db) : IAccountActionStore
{
    public sealed record Actor(Guid Id, string Email, string Role, bool IsActive, DateTime UpdatedAt);
    public sealed record Ticket(Guid UserId, string Purpose, byte[] Digest, string EmailSnapshot,
        DateTime VersionSnapshot, DateTimeOffset ExpiresAt, DateTimeOffset? ConsumedAt);

    public async Task<AccountActionDelivery?> IssueAsync(string email, Guid id, AccountActionPurpose purpose,
        byte[] digest, DateTimeOffset now, DateTimeOffset expiresAt, CancellationToken ct)
    {
        if (id == Guid.Empty || digest.Length != 32 || expiresAt - now != AccountActionOptions.Lifetime(purpose))
            throw new ArgumentException("Invalid account action metadata.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var matches = await db.Database.SqlQuery<Actor>($"""
            SELECT id AS "Id", email AS "Email", role AS "Role", is_active AS "IsActive", updated_at AS "UpdatedAt"
            FROM public.users WHERE lower(email)={email} ORDER BY id LIMIT 2 FOR UPDATE
            """).ToListAsync(ct);
        // Match login's fail-closed policy for case-colliding legacy identities.
        // Bound both result materialization and acquired account locks; never pick one.
        if (matches.Count != 1 || !matches[0].IsActive) return null;
        var actor = matches[0];
        if (purpose == AccountActionPurpose.VerifyEmail)
        {
            var pending = await db.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM public.account_verification
                WHERE user_id={actor.Id} AND (email_verified_at IS NULL OR email_snapshot <> {actor.Email})
                """).SingleAsync(ct);
            if (pending != 1) return null; // No implicit grandfathering or state creation.
        }
        // PostgreSQL time is authoritative across instances, including waits for locks.
        var clock = await Clock(ct);
        var count = await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM public.account_action_tokens
            WHERE user_id={actor.Id} AND created_at > {clock - TimeSpan.FromHours(1)}
            """).SingleAsync(ct);
        if (count >= AccountActionOptions.RequestsPerHour) return null;
        var expiry = clock + AccountActionOptions.Lifetime(purpose);
        var name = purpose.ToString();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO public.account_action_tokens
            (id,user_id,purpose,digest,email_snapshot,version_snapshot,created_at,expires_at)
            VALUES ({id},{actor.Id},{name},{digest},{actor.Email},{actor.UpdatedAt},{clock},{expiry})
            """, ct);
        await tx.CommitAsync(ct);
        return new AccountActionDelivery(actor.Id, actor.Email);
    }

    public async Task<bool> ConsumeAsync(Guid id, AccountActionPurpose purpose, byte[] digest,
        string? hash, DateTimeOffset now, CancellationToken ct)
    {
        if (digest.Length != 32 || !Enum.IsDefined(purpose) ||
            (purpose == AccountActionPurpose.ResetPassword) != !string.IsNullOrWhiteSpace(hash)) return false;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var target = await db.Database.SqlQuery<Guid>($"""
            SELECT user_id AS "Value" FROM public.account_action_tokens WHERE id={id}
            """).SingleOrDefaultAsync(ct);
        if (target == Guid.Empty) return false;
        // Same lock ordering as issuance and session revocation: account before action token.
        var actor = (await db.Database.SqlQuery<Actor>($"""
            SELECT id AS "Id", email AS "Email", role AS "Role", is_active AS "IsActive", updated_at AS "UpdatedAt"
            FROM public.users WHERE id={target} FOR UPDATE
            """).ToListAsync(ct)).SingleOrDefault();
        var ticket = (await db.Database.SqlQuery<Ticket>($"""
            SELECT user_id AS "UserId", purpose AS "Purpose", digest AS "Digest", email_snapshot AS "EmailSnapshot",
              version_snapshot AS "VersionSnapshot", expires_at AS "ExpiresAt", consumed_at AS "ConsumedAt"
            FROM public.account_action_tokens WHERE id={id} FOR UPDATE
            """).ToListAsync(ct)).SingleOrDefault();
        var clock = await Clock(ct);
        if (actor == null || ticket == null || ticket.UserId != actor.Id || ticket.ConsumedAt != null ||
            ticket.Purpose != purpose.ToString() || ticket.ExpiresAt <= clock || ticket.EmailSnapshot != actor.Email ||
            ticket.VersionSnapshot != actor.UpdatedAt || !CryptographicOperations.FixedTimeEquals(ticket.Digest, digest) ||
            (purpose == AccountActionPurpose.ResetPassword && !actor.IsActive)) return false;
        if (purpose == AccountActionPurpose.VerifyEmail)
        {
            var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE public.account_verification SET email_verified_at={clock},email_snapshot={actor.Email}
                WHERE user_id={actor.Id} AND (email_verified_at IS NULL OR email_snapshot <> {actor.Email})
                """, ct);
            if (changed != 1) return false;
        }
        var updated = purpose == AccountActionPurpose.ResetPassword
            ? await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE public.users SET password_hash={hash},
                  updated_at=GREATEST(updated_at+INTERVAL '1 microsecond',clock_timestamp()) WHERE id={actor.Id}
                """, ct)
            : await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE public.users SET updated_at=GREATEST(updated_at+INTERVAL '1 microsecond',clock_timestamp()) WHERE id={actor.Id}
                """, ct);
        var after = await new AccountSessionStore(db).ReadAsync(actor.Id, ct);
        if (updated != 1 || after == null || after.IsActive != actor.IsActive || after.Role != actor.Role || after.UpdatedAt <= actor.UpdatedAt)
            throw new InvalidOperationException("Account action postcondition not confirmed.");
        var confirmed = purpose == AccountActionPurpose.ResetPassword
            ? await db.Database.SqlQuery<bool>($"""
                SELECT EXISTS(SELECT 1 FROM public.users WHERE id={actor.Id} AND email={actor.Email}
                  AND password_hash={hash}) AS "Value"
                """).SingleAsync(ct)
            : await db.Database.SqlQuery<bool>($"""
                SELECT EXISTS(SELECT 1 FROM public.account_verification v JOIN public.users u ON u.id=v.user_id
                  WHERE v.user_id={actor.Id} AND v.email_verified_at={clock}
                    AND v.email_snapshot={actor.Email} AND u.email={actor.Email}) AS "Value"
                """).SingleAsync(ct);
        if (!confirmed) throw new InvalidOperationException("Account action state not confirmed.");
        var consumed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE public.account_action_tokens SET consumed_at={clock} WHERE id={id} AND consumed_at IS NULL
            """, ct);
        if (consumed != 1) throw new InvalidOperationException("Account action consumption not confirmed.");
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<bool> MayLoginAsync(Guid userId, CancellationToken ct) =>
        !await db.Database.SqlQuery<bool>($"""
            SELECT EXISTS(SELECT 1 FROM public.account_verification v JOIN public.users u ON u.id=v.user_id
              WHERE v.user_id={userId} AND (v.email_verified_at IS NULL OR v.email_snapshot <> u.email)) AS "Value"
            """).SingleAsync(ct);

    private Task<DateTimeOffset> Clock(CancellationToken ct) => db.Database
        .SqlQuery<DateTimeOffset>($"SELECT clock_timestamp() AS \"Value\"").SingleAsync(ct);
}

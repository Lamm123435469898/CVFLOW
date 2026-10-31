using CVFlow.Application.Auth;
using CVFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Auth;

public sealed class AccountSessionStore(CVFlowDbContext db) : IAccountSessionStore
{
    // Unmapped read-only DTO; pin the same physical relation as revocation, irrespective
    // of search_path. This query never materializes User/password/email columns.
    public IQueryable<AccountSessionState> MetadataQuery(Guid userId) => db.Database.SqlQuery<AccountSessionState>($"""
        SELECT is_active AS "IsActive", role AS "Role", updated_at AS "UpdatedAt"
        FROM public.users WHERE id = {userId}
        """);

    public Task<AccountSessionState?> ReadAsync(Guid userId, CancellationToken ct) =>
        MetadataQuery(userId).SingleOrDefaultAsync(ct);

    public async Task<bool> RevokeAllAsync(Guid userId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var before = await db.Database.SqlQuery<AccountSessionState>($"""
            SELECT is_active AS "IsActive", role AS "Role", updated_at AS "UpdatedAt"
            FROM public.users WHERE id = {userId} AND is_active = TRUE FOR UPDATE
            """).SingleOrDefaultAsync(ct);
        if (before == null) return false;
        // Monotonic even if the clock moves backwards or concurrent revocations occur.
        // Only the authenticated account is updated; no password or schema is changed.
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE public.users
            SET updated_at = GREATEST(updated_at + INTERVAL '1 microsecond', clock_timestamp())
            WHERE id = {userId} AND is_active = TRUE", ct);
        var after = await ReadAsync(userId, ct);
        // Row count alone cannot prove revocation if a physical trigger overrides the stamp.
        if (changed != 1 || after is not { IsActive: true } || after.Role != before.Role || after.UpdatedAt <= before.UpdatedAt)
            throw new InvalidOperationException("Account session revocation was not confirmed.");
        await tx.CommitAsync(ct);
        return true;
    }
}

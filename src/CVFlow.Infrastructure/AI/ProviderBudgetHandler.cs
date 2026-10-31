using CVFlow.Application.AI.Exceptions;
using CVFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CVFlow.Infrastructure.AI;

public sealed class ProviderBudgetOptions
{
    public bool Enabled { get; set; }
    public int MaxRequestsPerUtcDay { get; set; }
    public void ValidateRollout(bool workersEnabled)
    {
        if (!Enabled) return;
        if (MaxRequestsPerUtcDay <= 0) throw new InvalidOperationException("Provider budget requires a positive daily request cap.");
        // Existing workers retry/DLQ ordinary AI failures. Until budget-aware queue
        // backpressure has separate acceptance, refuse a rollout that can consume those retries.
        if (workersEnabled) throw new InvalidOperationException("Provider budget rollout requires Workers:Enabled=false until budget-aware worker recovery is verified.");
    }
}

public interface IProviderBudgetStore
{
    Task<bool> TryReserveAsync(int limit, CancellationToken ct);
}

// Counts attempted sends conservatively, not money/tokens. Never refunds an uncertain send.
public sealed class ProviderBudgetStore(CVFlowDbContext db) : IProviderBudgetStore
{
    public async Task<bool> TryReserveAsync(int limit, CancellationToken ct)
    {
        if (limit <= 0) return false;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = await db.Database.SqlQuery<DateTimeOffset>($"SELECT clock_timestamp() AS \"Value\"").SingleAsync(ct);
        var day = DateOnly.FromDateTime(now.UtcDateTime);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO public.provider_request_budgets(utc_day,request_limit,used)
            VALUES ({day},{limit},0) ON CONFLICT (utc_day) DO NOTHING
            """, ct);
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE public.provider_request_budgets SET used=used+1
            WHERE utc_day={day} AND request_limit={limit} AND used < request_limit
            """, ct);
        if (changed != 1) return false;
        await tx.CommitAsync(ct);
        return true;
    }
}

public sealed class ProviderBudgetHandler(IServiceScopeFactory scopes, ProviderBudgetOptions options) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (options.Enabled)
        {
            if (options.MaxRequestsPerUtcDay <= 0) throw new AIConfigurationException("Provider budget limit is required.");
            bool reserved;
            try
            {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
                deadline.CancelAfter(TimeSpan.FromSeconds(5));
                // Separate context for every concurrent request. No scoped DbContext held by a pooled handler.
                await using (var scope = scopes.CreateAsyncScope())
                {
                    reserved = await scope.ServiceProvider.GetRequiredService<IProviderBudgetStore>()
                        .TryReserveAsync(options.MaxRequestsPerUtcDay, deadline.Token);
                    // A late success does not authorize a send after this acquisition
                    // deadline. The reservation may have committed: never refund it.
                    deadline.Token.ThrowIfCancellationRequested();
                }
                // Scope disposal can itself outlive the acquisition deadline.
                deadline.Token.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception) { throw new AIRequestBudgetException(unconfirmed: true); }
            if (!reserved) throw new AIRequestBudgetException(unconfirmed: false);
        }
        // Commit/disposal must be acknowledged before the first possible network send.
        ct.ThrowIfCancellationRequested();
        return await base.SendAsync(request, ct);
    }
}

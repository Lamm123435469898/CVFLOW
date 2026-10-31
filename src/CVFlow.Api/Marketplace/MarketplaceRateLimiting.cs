using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace CVFlow.Api.Marketplace;

public static class MarketplaceRateLimiting
{
    public static void Configure(RateLimiterOptions options)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        // Preserve the established thresholds and per-identity/IP partitioning.
        options.AddPolicy("marketplace", context => RateLimitPartition.GetFixedWindowLimiter(
            Partition(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        options.AddPolicy("cv-check", context => RateLimitPartition.GetFixedWindowLimiter(
            Partition(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        options.AddPolicy("auth-login", context => RateLimitPartition.GetFixedWindowLimiter(
            ObservedIp(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        // One shared actor quota across Analyze, screening and Copilot; process-local only.
        options.AddPolicy("recruiter-ai", context => RateLimitPartition.GetFixedWindowLimiter(
            Partition(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        options.AddPolicy("auth-session", context => RateLimitPartition.GetFixedWindowLimiter(
            Partition(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        options.OnRejected = async (context, ct) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var delay))
                context.HttpContext.Response.Headers.RetryAfter = Math.Clamp((int)Math.Ceiling(delay.TotalSeconds), 1, 60).ToString(CultureInfo.InvariantCulture);
            await context.HttpContext.Response.WriteAsJsonAsync(new { error = "Đã đạt giới hạn yêu cầu. Hãy thử lại sau." }, ct);
        };
    }

    private static string Partition(HttpContext context) =>
        context.User.FindFirst("sub")?.Value ?? ObservedIp(context);

    // Login is anonymous-capable even when a bearer identity is present. An existing
    // token must not grant a fresh login quota by changing/omitting its subject.
    private static string ObservedIp(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}

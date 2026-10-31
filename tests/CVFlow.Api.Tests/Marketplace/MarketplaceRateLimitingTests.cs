using System.Net;
using System.Security.Claims;
using System.Text.Json;
using CVFlow.Api.Marketplace;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CVFlow.Api.Tests.Marketplace;

// Actual production policy/middleware, synthetic claims only; no JWT/DB/provider claim.
public class MarketplaceRateLimitingTests
{
    [Theory]
    [InlineData("marketplace", 30)]
    [InlineData("cv-check", 3)]
    [InlineData("auth-login", 5)]
    [InlineData("recruiter-ai", 5)]
    [InlineData("auth-session", 3)]
    public async Task ProductionPolicy_RejectsWithJsonRetryAfter_AndDoesNotTrustQueryIdentity(string policy, int permitted)
    {
        using var server = Server(policy); using var client = server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Synthetic-User", "synthetic-a");
        for (var i = 0; i < permitted; i++) Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/probe")).StatusCode);
        using var denied = await client.GetAsync("/probe?userId=synthetic-b");
        Assert.Equal(HttpStatusCode.TooManyRequests, denied.StatusCode); Assert.True(denied.Headers.CacheControl!.NoStore);
        Assert.NotNull(denied.Headers.RetryAfter?.Delta); Assert.InRange(denied.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 60);
        using var json = JsonDocument.Parse(await denied.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.TryGetProperty("error", out _));
        Assert.DoesNotContain("synthetic-a", json.RootElement.GetRawText());
        using var independent = server.CreateClient(); independent.DefaultRequestHeaders.Add("X-Synthetic-User", "synthetic-b");
        Assert.Equal(policy == "auth-login" ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK,
            (await independent.GetAsync("/probe")).StatusCode);
    }

    [Theory]
    [InlineData("cv-check", 3)]
    [InlineData("auth-login", 5)]
    public async Task AnonymousRequests_ShareTheObservedIpPartition_InsteadOfQueryOrClientHeaders(string policy, int permitted)
    {
        using var server = Server(policy); using var first = server.CreateClient();
        for (var i = 0; i < permitted; i++) Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("/probe")).StatusCode);
        using var other = server.CreateClient(); other.DefaultRequestHeaders.Add("X-Forwarded-For", "192.0.2.123");
        Assert.Equal(HttpStatusCode.TooManyRequests, (await other.GetAsync("/probe?userId=forged")).StatusCode);
    }

    private static TestServer Server(string policy) => new(new WebHostBuilder().ConfigureServices(services =>
    {
        services.AddRouting(); services.AddRateLimiter(MarketplaceRateLimiting.Configure);
    }).Configure(app =>
    {
        app.Use(async (context, next) =>
        {
            // Fixture-only identity injection; never installed in Program.
            if (context.Request.Headers.TryGetValue("X-Synthetic-User", out var user))
                context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", user.ToString()) }, "synthetic-fixture"));
            context.Connection.RemoteIpAddress = IPAddress.Loopback; await next();
        });
        app.UseRouting(); app.UseRateLimiter(); app.UseEndpoints(e => e.MapGet("/probe", () => "OK").RequireRateLimiting(policy));
    }));
}

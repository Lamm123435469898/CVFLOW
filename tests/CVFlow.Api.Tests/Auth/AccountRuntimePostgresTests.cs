using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CVFlow.Api.Auth;
using CVFlow.Api.Controllers;
using CVFlow.Api.Security;
using CVFlow.Api.Tests.PostgresAcceptance;
using CVFlow.Application.Auth;
using CVFlow.Application.Marketplace;
using CVFlow.Infrastructure;
using CVFlow.Infrastructure.Auth;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Storage;
using CVFlow.Infrastructure.Tests.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace CVFlow.Api.Tests.Auth;

// Explicit opt-in, owned PostgreSQL only. No resets, real mail/provider, or hosted workers.
public sealed partial class AccountRuntimePostgresTests
{
    internal sealed class SyntheticMail : IAccountActionMail
    {
        public bool IsAvailable => true;
        private readonly ConcurrentDictionary<string, ConcurrentQueue<AccountActionMail>> sent = new();
        public Task SendAsync(AccountActionMail message, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (!message.Recipient.EndsWith("@example.invalid", StringComparison.Ordinal))
                throw new InvalidOperationException("Synthetic recipients only");
            sent.GetOrAdd(message.Recipient, _ => new()).Enqueue(message);
            return Task.CompletedTask;
        }
        public AccountActionMail Take(string recipient)
        {
            Assert.True(sent.TryGetValue(recipient, out var queue) && queue.TryPeek(out _), "Expected fake delivery missing");
            Assert.True(queue!.TryDequeue(out var message));
            return message!;
        }
        public bool Empty(string recipient) => !sent.TryGetValue(recipient, out var queue) || queue.IsEmpty;
    }

    internal static string Token(AccountActionMail mail)
    {
        Assert.True(mail.Link.Scheme == "https" && mail.Link.Host == "cvflow.example.invalid" && mail.Link.Query == "",
            "Unexpected action origin");
        var pairs = mail.Link.Fragment.TrimStart('#').Split('&');
        Assert.True(pairs.Length == 2 && pairs[1].StartsWith("token=", StringComparison.Ordinal));
        return pairs[1][6..];
    }

    internal static async Task Guard()
    {
        await CoreDatabaseAcceptanceTests.Guard();
        await using var db = TestConnectionHelper.CreateContext();
        Assert.True(await db.Database.SqlQuery<bool>($"""
            SELECT to_regclass('public.account_verification') IS NOT NULL
              AND to_regclass('public.account_action_tokens') IS NOT NULL
              AND to_regclass('public.provider_request_budgets') IS NOT NULL AS "Value"
            """).SingleAsync(), "Approved account schema required");
    }

    internal sealed class Host : IAsyncDisposable
    {
        internal readonly SyntheticMail Mail = new();
        internal readonly IWebHost Server;
        internal string LastFailure = "none";
        internal string Origin => Server.ServerFeatures.Get<IServerAddressesFeature>()!.Addresses.Single();
        internal Host()
        {
            var signing = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(64));
            const string issuer = "synthetic-account-runtime";
            Server = new WebHostBuilder().UseKestrel(o => o.Listen(IPAddress.Loopback, 0))
                .ConfigureLogging(o => o.ClearProviders()).ConfigureServices(s =>
                {
                    s.AddLogging(); s.AddHttpContextAccessor();
                    s.AddControllers(o => o.Filters.Add<RecruitmentAccessExceptionFilter>()).AddApplicationPart(typeof(AuthController).Assembly);
                    s.AddInfrastructure(TestConnectionHelper.GetConnectionString());
                    s.AddSingleton(new AccountActionOptions { Enabled = true, PublicOrigin = "https://cvflow.example.invalid" });
                    s.AddSingleton<IAccountActionMail>(Mail);
                    s.Configure<StorageSettings>(o => o.RootPath = Path.Combine("D:\\CVFlow\\.tmp", "account-runtime-" + Guid.NewGuid().ToString("N")));
                    s.AddScoped<ICurrentUser, HttpContextCurrentUser>(); s.AddScoped<MarketplaceErrorFilter>();
                    s.AddSingleton(new MarketplaceOptions { Enabled = true, EnableSelfChecks = false });
                    s.AddSingleton<IOptions<JwtSettings>>(Options.Create(new JwtSettings
                        { Secret = signing, Issuer = issuer, Audience = issuer, ExpirationMinutes = 5 }));
                    s.ConfigureAll<HttpClientFactoryOptions>(o => o.HttpMessageHandlerBuilderActions.Add(b => b.PrimaryHandler = new DenyHttp()));
                    s.AddRateLimiter(o =>
                    {
                        // Threshold policy has separate HTTP tests; this fixture tests persistence and real JWTs.
                        foreach (var name in new[] { "auth-login", "auth-session", "marketplace", "cv-check", "recruiter-ai" })
                            o.AddFixedWindowLimiter(name, x => { x.PermitLimit = 200; x.Window = TimeSpan.FromMinutes(1); });
                    });
                    s.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
                    {
                        o.MapInboundClaims = false; o.Events = new() { OnTokenValidated = AccountBearerValidation.ValidateAsync };
                        o.TokenValidationParameters = new() { ValidateIssuer = true, ValidIssuer = issuer,
                            ValidateAudience = true, ValidAudience = issuer, ValidateLifetime = true, ValidateIssuerSigningKey = true,
                            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signing)), ClockSkew = TimeSpan.Zero,
                            NameClaimType = "sub", RoleClaimType = ClaimTypes.Role };
                    }); s.AddAuthorization();
                }).Configure(app =>
                {
                    app.UseMiddleware<ApiSecurityHeaders>();
                    // Non-development sanitized errors; do not echo exception/provider/token material.
                    app.UseExceptionHandler(e => e.Run(async context =>
                    {
                        var error = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
                        LastFailure = error?.GetType().Name ?? "unknown";
                        context.Response.StatusCode = 500; await context.Response.WriteAsync("Synthetic acceptance: operation unconfirmed");
                    }));
                    var files = new PhysicalFileProvider("D:\\CVFlow\\scratch\\release-account-frontend-recovery-2026-10-30");
                    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
                    app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
                    app.UseRouting(); app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter();
                    app.UseEndpoints(e =>
                    {
                        e.MapControllers();
                        e.MapGet("/account", async context =>
                        { context.Response.ContentType = "text/html"; await context.Response.SendFileAsync(files.GetFileInfo("index.html")); });
                    });
                }).Build();
        }
        internal async Task Start() => await Server.StartAsync();
        internal HttpClient Client(string? jwt = null)
        {
            var client = new HttpClient { BaseAddress = new Uri(Origin), Timeout = TimeSpan.FromSeconds(20) };
            if (jwt != null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
            return client;
        }
        public async ValueTask DisposeAsync() { await Server.StopAsync(); Server.Dispose(); }
    }

    private sealed class DenyHttp : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            throw new InvalidOperationException("External HTTP forbidden in synthetic account acceptance");
    }

    private static async Task<string> Login(HttpClient client, string email, string password)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.True(response.StatusCode == HttpStatusCode.OK, "Synthetic login did not succeed");
        Assert.True(response.Headers.CacheControl!.NoStore);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("accessToken").GetString()!;
    }

    [Fact]
    public async Task ActualHttp_RegisterVerifyReset_RevokesBothDevices_PreservesOtherAccount_AndRealReact()
    {
        await Guard(); await using var host = new Host(); await host.Start(); using var client = host.Client();
        var email = "synthetic-http-" + Guid.NewGuid().ToString("N") + "@example.invalid";
        const string oldPassword = "synthetic-original-password-only";
        const string newPassword = "synthetic-replacement-password-only";
        Assert.True((await client.PostAsJsonAsync("/api/auth/register-candidate", new { email, password = oldPassword })).StatusCode == HttpStatusCode.Accepted,
            "Registration failed; sanitized exception category=" + host.LastFailure);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = oldPassword })).StatusCode);
        var verify = Token(host.Mail.Take(email));
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.GetAsync("/api/auth/email-verification/confirm")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/password-reset/confirm", new { token = verify, password = newPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/email-verification/confirm", new { token = verify })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/email-verification/confirm", new { token = verify })).StatusCode);
        var oldJwtA = await Login(client, email, oldPassword); var oldJwtB = await Login(client, email, oldPassword);
        using var deviceA = host.Client(oldJwtA); using var deviceB = host.Client(oldJwtB);
        Assert.Equal(HttpStatusCode.OK, (await deviceA.GetAsync("/api/candidate/checks")).StatusCode);
        var other = "synthetic-unrelated-" + Guid.NewGuid().ToString("N") + "@example.invalid";
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/auth/register-candidate", new { email = other, password = oldPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/email-verification/confirm", new { token = Token(host.Mail.Take(other)) })).StatusCode);
        using var unrelated = host.Client(await Login(client, other, oldPassword));
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/auth/password-reset/request", new { email })).StatusCode);
        var reset = Token(host.Mail.Take(email));
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/password-reset/confirm", new { token = reset, password = newPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/password-reset/confirm", new { token = reset, password = oldPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await deviceA.GetAsync("/api/candidate/checks")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await deviceB.GetAsync("/api/candidate/checks")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await unrelated.GetAsync("/api/candidate/checks")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = oldPassword })).StatusCode);
        using var fresh = host.Client(await Login(client, email, newPassword));
        Assert.Equal(HttpStatusCode.OK, (await fresh.GetAsync("/api/candidate/checks")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await fresh.GetAsync("/api/jobs")).StatusCode);
        // Reload current metadata in a fresh DI scope, not a tracked pre-reset User.
        using (var scope = host.Server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CVFlowDbContext>();
            var id = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
            Assert.True(await new AccountActionStore(db).MayLoginAsync(id, default));
            Assert.Equal(2, await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM public.account_action_tokens WHERE user_id={id} AND consumed_at IS NOT NULL").SingleAsync());
        }
        await AccountRuntimeBrowserAcceptance.Run(host);
    }
}

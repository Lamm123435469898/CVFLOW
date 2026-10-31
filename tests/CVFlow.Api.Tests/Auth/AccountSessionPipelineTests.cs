using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using CVFlow.Api.Auth;
using CVFlow.Api.Controllers;
using CVFlow.Api.Marketplace;
using CVFlow.Application.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Auth;

// Production bearer hook + validator + JWT middleware + controller; synthetic metadata only.
// No SafeWebApplicationFactory validator substitution, SQL, external service or real credentials.
public sealed class AccountSessionPipelineTests
{
    private const string Key = "synthetic-session-test-signing-key-at-least-32-bytes";
    private static readonly DateTime Initial = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private sealed class Sessions : IAccountSessionStore
    {
        public readonly Dictionary<Guid, AccountSessionState> Rows = new();
        public int Reads, Writes, ProtectedCalls;
        public bool ThrowOnRead;
        public bool LateRevoke, RevokeDeadlineObserved;
        public Task<AccountSessionState?> ReadAsync(Guid id, CancellationToken ct)
        {
            Reads++; if (ThrowOnRead) throw new InvalidOperationException("SYNTHETIC_PRIVATE_DIAGNOSTIC");
            return Task.FromResult(Rows.GetValueOrDefault(id));
        }
        public async Task<bool> RevokeAllAsync(Guid id, CancellationToken ct)
        {
            Writes++;
            if (!Rows.TryGetValue(id, out var row) || !row.IsActive) return false;
            if (LateRevoke)
            {
                try { await Task.Delay(Timeout.Infinite, ct); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { RevokeDeadlineObserved = true; }
            }
            Rows[id] = row with { UpdatedAt = row.UpdatedAt.AddTicks(10) };
            return true;
        }
    }
    private static TestServer Server(Sessions state, IAccountSessionValidator? overrideValidator = null,
        Action<IServiceCollection>? configure = null) => new(new WebHostBuilder().ConfigureServices(s =>
    {
        s.AddLogging(); s.AddRouting(); s.AddHttpContextAccessor();
        s.AddControllers().AddApplicationPart(typeof(AuthController).Assembly);
        s.AddSingleton<IAuthService>(Mock.Of<IAuthService>(MockBehavior.Strict));
        s.AddSingleton<IAccountSessionStore>(state);
        s.AddScoped<IAccountSessionValidator, AccountSessionValidator>();
        if (overrideValidator != null) s.AddSingleton(overrideValidator);
        configure?.Invoke(s);
        s.AddScoped<ICurrentUser, HttpContextCurrentUser>();
        s.AddRateLimiter(MarketplaceRateLimiting.Configure);
        s.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.MapInboundClaims = false;
            o.Events = new() { OnTokenValidated = AccountBearerValidation.ValidateAsync };
            o.TokenValidationParameters = new()
            {
                ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)),
                ValidateIssuer = true, ValidIssuer = "synthetic", ValidateAudience = true, ValidAudience = "synthetic",
                ValidateLifetime = true, ClockSkew = TimeSpan.Zero, RoleClaimType = ClaimTypes.Role
            };
        });
        s.AddAuthorization();
    }).Configure(app =>
    {
        app.UseRouting(); app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter();
        app.UseEndpoints(e =>
        {
            e.MapControllers();
            e.MapGet("/protected", () => { state.ProtectedCalls++; return "OK"; }).RequireAuthorization();
        });
    }));
    private static string Token(Guid id, string role = "Candidate", string? version = null, bool omitVersion = false, bool duplicateVersion = false)
    {
        var claims = new List<Claim> { new("sub", id.ToString()), new(ClaimTypes.Role, role) };
        if (!omitVersion) claims.Add(new(AccountSessionVersion.Claim, version ?? AccountSessionVersion.From(Initial)));
        if (duplicateVersion) claims.Add(new(AccountSessionVersion.Claim, "123"));
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("synthetic", "synthetic", claims,
            expires: DateTime.UtcNow.AddMinutes(5), signingCredentials: new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256)));
    }
    private static async Task<HttpResponseMessage> Send(HttpClient client, string? token, bool logout = false, object? body = null)
    {
        using var request = new HttpRequestMessage(logout ? HttpMethod.Post : HttpMethod.Get, logout ? "/api/auth/logout-all" : "/protected");
        if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    private sealed class LateValidator : IAccountSessionValidator
    {
        public bool DeadlineObserved;
        public async Task<bool> ValidateAsync(Guid id, string role, string version, CancellationToken ct)
        {
            try { await Task.Delay(Timeout.Infinite, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { DeadlineObserved = true; }
            return true; // Deliberately late success, not caller-supplied production attestation.
        }
    }
    [Fact]
    public async Task MetadataSuccessAfterBearerDeadline_DeniesBeforeProtectedAction()
    {
        var state = new Sessions(); var late = new LateValidator();
        using var server = Server(state, late); using var client = server.CreateClient();
        using var response = await Send(client, Token(Guid.NewGuid())).WaitAsync(TimeSpan.FromSeconds(15));
        Assert.True(late.DeadlineObserved); Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, state.ProtectedCalls); Assert.Equal(0, state.Writes);
    }

    [Fact]
    public async Task MixedVerificationFlags_CharacterizesOpenRolloutGap_NotSecurityAcceptance()
    {
        // This intentionally documents an unresolved deployment gap. Do not turn
        // its passing characterization into a claim that mixed rollout is safe.
        var id = Guid.NewGuid(); var state = new Sessions(); state.Rows[id] = new(true, "Candidate", Initial);
        var user = new CVFlow.Domain.Entities.User { Id = id, Email = "synthetic@example.invalid", PasswordHash = "synthetic-unusable",
            Role = CVFlow.Domain.Enums.UserRole.Candidate, IsActive = true, CreatedAt = Initial, UpdatedAt = Initial };
        var users = new Mock<CVFlow.Application.Interfaces.IUserPersistence>();
        users.Setup(x => x.GetUserByEmailAsync(user.Email, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        var hasher = new Mock<IPasswordHasher>(); hasher.Setup(x => x.VerifyHashedPassword(It.IsAny<string>(), It.IsAny<string>())).Returns(true);
        var jwt = new Mock<IJwtTokenGenerator>(); jwt.Setup(x => x.GenerateToken(user)).Returns((Token(id), DateTime.UtcNow.AddMinutes(5)));
        var actions = new Mock<IAccountActionStore>(); actions.Setup(x => x.MayLoginAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        TestServer Host(bool enabled) => Server(state, configure: services =>
        {
            var options = new AccountActionOptions { Enabled = enabled };
            services.AddSingleton(options); services.AddSingleton(actions.Object);
            services.AddSingleton<IAuthService>(new AuthService(users.Object, hasher.Object, jwt.Object, options, actions.Object));
        });
        using var enabledHost = Host(true); using var disabledHost = Host(false);
        using var enabled = enabledHost.CreateClient(); using var disabled = disabledHost.CreateClient();
        using var deniedLogin = await enabled.PostAsJsonAsync("/api/auth/login", new { email = user.Email, password = "synthetic-only-password" });
        using var allowedLogin = await disabled.PostAsJsonAsync("/api/auth/login", new { email = user.Email, password = "synthetic-only-password" });
        Assert.Equal(HttpStatusCode.Unauthorized, deniedLogin.StatusCode); Assert.Equal(HttpStatusCode.OK, allowedLogin.StatusCode);
        using var deniedBearer = await Send(enabled, Token(id)); using var allowedBearer = await Send(disabled, Token(id));
        Assert.Equal(HttpStatusCode.Unauthorized, deniedBearer.StatusCode); Assert.Equal(HttpStatusCode.OK, allowedBearer.StatusCode);
        jwt.Verify(x => x.GenerateToken(user), Times.Once); Assert.Equal(1, state.ProtectedCalls);
    }

    [Fact]
    public async Task LogoutAcknowledgementAfterDeadline_IsUnconfirmedButDoesNotUndoRevocation()
    {
        var id = Guid.NewGuid(); var state = new Sessions { LateRevoke = true }; state.Rows[id] = new(true, "Candidate", Initial);
        using var server = Server(state); using var client = server.CreateClient(); var oldToken = Token(id);
        using var response = await Send(client, oldToken, logout: true).WaitAsync(TimeSpan.FromSeconds(20));
        Assert.True(state.RevokeDeadlineObserved); Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore); Assert.Equal(1, state.Writes);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, oldToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(client, Token(id, version: AccountSessionVersion.From(state.Rows[id].UpdatedAt)))).StatusCode);
    }

    [Theory]
    [InlineData("Candidate")]
    [InlineData("Recruiter")]
    [InlineData("Admin")]
    public async Task ValidAccount_CanRevokeOwnSessions_OldTokenDenied_NewTokenAccepted(string role)
    {
        var id = Guid.NewGuid(); var other = Guid.NewGuid(); var state = new Sessions();
        state.Rows[id] = new(true, role, Initial); state.Rows[other] = new(true, "Candidate", Initial);
        using var server = Server(state); using var client = server.CreateClient(); var old = Token(id, role);
        Assert.Equal(HttpStatusCode.OK, (await Send(client, old)).StatusCode);
        using var revoked = await Send(client, old, true, new { userId = other });
        Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode); Assert.True(revoked.Headers.CacheControl?.NoStore);
        Assert.Equal(1, state.Writes); Assert.Equal(Initial, state.Rows[other].UpdatedAt);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, old)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(client, Token(other))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(client, Token(id, role, AccountSessionVersion.From(state.Rows[id].UpdatedAt)))).StatusCode);
        Assert.Equal(3, state.ProtectedCalls);
    }

    [Theory]
    [InlineData("inactive")]
    [InlineData("deleted")]
    [InlineData("role-changed")]
    [InlineData("version-changed")]
    [InlineData("metadata-failure")]
    public async Task ChangedOrUnverifiableAccount_DeniedBeforeAction(string cause)
    {
        var id = Guid.NewGuid(); var state = new Sessions(); state.Rows[id] = new(true, "Candidate", Initial);
        if (cause == "inactive") state.Rows[id] = state.Rows[id] with { IsActive = false };
        if (cause == "deleted") state.Rows.Remove(id);
        if (cause == "role-changed") state.Rows[id] = state.Rows[id] with { Role = "Recruiter" };
        if (cause == "version-changed") state.Rows[id] = state.Rows[id] with { UpdatedAt = Initial.AddTicks(10) };
        state.ThrowOnRead = cause == "metadata-failure";
        using var server = Server(state); using var client = server.CreateClient();
        using var response = await Send(client, Token(id));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(1, state.Reads); Assert.Equal(0, state.ProtectedCalls); Assert.Equal(0, state.Writes);
        Assert.DoesNotContain("SYNTHETIC_PRIVATE_DIAGNOSTIC", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("oversized")]
    [InlineData("malformed")]
    [InlineData("unknown-role")]
    public async Task InvalidSessionClaims_DeniedBeforeMetadata(string shape)
    {
        var state = new Sessions(); using var server = Server(state); using var client = server.CreateClient();
        var token = Token(Guid.NewGuid(), shape == "unknown-role" ? "Owner" : "Candidate",
            shape == "oversized" ? new string('9', 100) : shape == "malformed" ? "not-a-version" : null, shape == "missing", shape == "duplicate");
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, token)).StatusCode);
        Assert.Equal(0, state.Reads); Assert.Equal(0, state.ProtectedCalls);
    }

    [Fact]
    public async Task AnonymousCannotRevokeAnySessions()
    {
        var state = new Sessions(); using var server = Server(state); using var client = server.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, null, true)).StatusCode);
        Assert.Equal(0, state.Reads); Assert.Equal(0, state.Writes);
    }

    [Fact]
    public void SessionVersion_NormalizesSubMicrosecondTimestampPrecision()
    {
        Assert.Equal(AccountSessionVersion.From(Initial), AccountSessionVersion.From(Initial.AddTicks(9)));
        Assert.NotEqual(AccountSessionVersion.From(Initial), AccountSessionVersion.From(Initial.AddTicks(10)));
    }
}

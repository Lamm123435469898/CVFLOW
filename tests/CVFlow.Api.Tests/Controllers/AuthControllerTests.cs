using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.IO;
using System.Linq;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using CVFlow.Api.Controllers;
using CVFlow.Api.Models.Auth;
using CVFlow.Api.Tests.Helpers;
using CVFlow.Application.Auth;
using CVFlow.Application.Jobs;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Controllers;

/// <summary>
/// Tests for AuthController HTTP contract.
/// Category B tests — use mocked IAuthService, not real JWT pipeline.
/// Tests 1–10 from the AUTH-B3 requirement.
/// </summary>
public class AuthControllerTests : IClassFixture<SafeWebApplicationFactory>
{
    private readonly SafeWebApplicationFactory _factory;

    public AuthControllerTests(SafeWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClientWithMockedAuth(Mock<IAuthService> authServiceMock)
    {
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=localhost;Database=dummy");
            builder.UseSetting("JwtSettings:Secret", JwtTestHelper.TestSecret);
            builder.UseSetting("JwtSettings:Issuer", JwtTestHelper.TestIssuer);
            builder.UseSetting("JwtSettings:Audience", JwtTestHelper.TestAudience);
            builder.UseSetting("JwtSettings:ExpirationMinutes", "60");

            builder.ConfigureServices(services =>
            {
                services.AddScoped<IJobRepository>(_ => new FakeJobRepository());
                services.AddScoped<CVFlow.Application.Interfaces.IAIProcessingJobRepository>(_ => new FakeAIProcessingJobRepository());
                services.AddScoped(_ => authServiceMock.Object);
            });
        }).CreateClient();
    }

    // ─── Test 1: Valid login returns 200 ──────────────────────────────────────
    [Fact]
    public async Task Login_ValidCredentials_Returns200Ok()
    {
        var userId = Guid.NewGuid();
        var user = new User { Id = userId, Email = "recruiter@example.com", PasswordHash = "hash", Role = UserRole.Recruiter, IsActive = true };
        var expiresAt = DateTime.UtcNow.AddMinutes(60);

        var authMock = new Mock<IAuthService>();
        authMock.Setup(s => s.LoginAsync("recruiter@example.com", "correctpassword", It.IsAny<CancellationToken>()))
            .ReturnsAsync(LoginResult.SuccessResult("jwt.token.here", expiresAt, user));

        var client = CreateClientWithMockedAuth(authMock);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { Email = "recruiter@example.com", Password = "correctpassword" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ─── Test 2: Wrong password → 401 ─────────────────────────────────────────
    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        var authMock = new Mock<IAuthService>();
        authMock.Setup(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LoginResult.Failure("Invalid email or password."));

        var client = CreateClientWithMockedAuth(authMock);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { Email = "a@b.com", Password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ─── Test 3: Unknown email → same 401 ─────────────────────────────────────
    [Fact]
    public async Task Login_UnknownEmail_Returns401SameAsBadPassword()
    {
        var authMock = new Mock<IAuthService>();
        authMock.Setup(s => s.LoginAsync("unknown@example.com", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LoginResult.Failure("Invalid email or password."));

        var client = CreateClientWithMockedAuth(authMock);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { Email = "unknown@example.com", Password = "any" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Invalid email or password", body);
        Assert.DoesNotContain("email not found", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("user does not exist", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_OversizedRequest_IsRejectedBeforeAuthentication()
    {
        var authMock = new Mock<IAuthService>();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Services.AddControllers().AddApplicationPart(typeof(AuthController).Assembly);
        builder.Services.AddSingleton(authMock.Object);
        await using var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features
            .Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        var body = "{\"email\":\"a@b.com\",\"password\":\"" + new string('x', 20 * 1024) + "\"}";

        using var response = await client.PostAsync("/api/auth/login", new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        using var chunked = new UnknownLengthJsonContent(body);
        using var chunkedResponse = await client.PostAsync("/api/auth/login", chunked);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, chunkedResponse.StatusCode);
        authMock.Verify(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        await app.StopAsync();
    }

    [Fact]
    public async Task Login_IsRateLimitedAfterFiveAttemptsBeforeCallingAuthenticationServiceAgain()
    {
        var authMock = new Mock<IAuthService>();
        authMock.Setup(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LoginResult.Failure("Invalid email or password."));
        using var client = CreateClientWithMockedAuth(authMock);
        var body = new { Email = "synthetic@example.invalid", Password = "synthetic-only-password" };

        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var response = await client.PostAsJsonAsync("/api/auth/login", body);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        using var limited = await client.PostAsJsonAsync("/api/auth/login", body);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.CacheControl?.NoStore);
        Assert.NotNull(limited.Headers.RetryAfter?.Delta);
        authMock.Verify(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(5));
    }

    [Fact]
    public async Task Login_ChangingValidBearerIdentitiesCannotResetObservedIpQuota()
    {
        var authMock = new Mock<IAuthService>();
        authMock.Setup(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LoginResult.Failure("Invalid email or password."));
        using var client = CreateClientWithMockedAuth(authMock);
        for (var attempt = 0; attempt < 6; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new { Email = "synthetic@example.invalid", Password = "synthetic-only-password" })
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", JwtTestHelper.GenerateToken(Guid.NewGuid()));
            using var response = await client.SendAsync(request);
            Assert.Equal(attempt < 5 ? HttpStatusCode.Unauthorized : HttpStatusCode.TooManyRequests, response.StatusCode);
        }
        authMock.Verify(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(5));
    }

    private sealed class UnknownLengthJsonContent : HttpContent
    {
        private readonly string value;

        public UnknownLengthJsonContent(string value)
        {
            this.value = value;
            Headers.ContentType = new MediaTypeHeaderValue("application/json");
        }

        protected override async Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) =>
            await stream.WriteAsync(Encoding.UTF8.GetBytes(value).AsMemory());

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    // ─── Test 4: Inactive user → same 401 ──────────────────────────────────────
    [Fact]
    public async Task Login_InactiveUser_Returns401SameAsOtherFailures()
    {
        var authMock = new Mock<IAuthService>();
        authMock.Setup(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LoginResult.Failure("Invalid email or password."));

        var client = CreateClientWithMockedAuth(authMock);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { Email = "inactive@example.com", Password = "pass" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ─── Test 5: Response contains token ───────────────────────────────────────
    [Fact]
    public async Task Login_Success_ResponseContainsToken()
    {
        var userId = Guid.NewGuid();
        var user = new User { Id = userId, Email = "a@b.com", PasswordHash = "h", Role = UserRole.Recruiter, IsActive = true };
        var expiresAt = DateTime.UtcNow.AddMinutes(60);

        var authMock = new Mock<IAuthService>();
        authMock.Setup(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LoginResult.SuccessResult("the.jwt.token", expiresAt, user));

        var client = CreateClientWithMockedAuth(authMock);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { Email = "a@b.com", Password = "p" });
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();

        Assert.NotNull(body);
        Assert.NotEmpty(body.AccessToken);
        Assert.Equal("the.jwt.token", body.AccessToken);
    }

    // ─── Test 6: Response contains expiry ──────────────────────────────────────
    [Fact]
    public async Task Login_Success_ResponseContainsExpiresAt()
    {
        var userId = Guid.NewGuid();
        var user = new User { Id = userId, Email = "a@b.com", PasswordHash = "h", Role = UserRole.Admin, IsActive = true };
        var expiresAt = DateTime.UtcNow.AddMinutes(60);

        var authMock = new Mock<IAuthService>();
        authMock.Setup(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LoginResult.SuccessResult("token", expiresAt, user));

        var client = CreateClientWithMockedAuth(authMock);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { Email = "a@b.com", Password = "p" });
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();

        Assert.NotNull(body);
        Assert.True(body.ExpiresAt > DateTime.UtcNow);
    }

    // ─── Test 7: Response contains UserId ──────────────────────────────────────
    [Fact]
    public async Task Login_Success_ResponseContainsUserId()
    {
        var userId = Guid.NewGuid();
        var user = new User { Id = userId, Email = "a@b.com", PasswordHash = "h", Role = UserRole.Recruiter, IsActive = true };

        var authMock = new Mock<IAuthService>();
        authMock.Setup(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LoginResult.SuccessResult("token", DateTime.UtcNow.AddMinutes(60), user));

        var client = CreateClientWithMockedAuth(authMock);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { Email = "a@b.com", Password = "p" });
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();

        Assert.NotNull(body);
        Assert.Equal(userId, body.UserId);
    }

    // ─── Test 8: Response contains role ────────────────────────────────────────
    [Fact]
    public async Task Login_Success_ResponseContainsRole()
    {
        var userId = Guid.NewGuid();
        var user = new User { Id = userId, Email = "a@b.com", PasswordHash = "h", Role = UserRole.Admin, IsActive = true };

        var authMock = new Mock<IAuthService>();
        authMock.Setup(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LoginResult.SuccessResult("token", DateTime.UtcNow.AddMinutes(60), user));

        var client = CreateClientWithMockedAuth(authMock);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { Email = "a@b.com", Password = "p" });
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();

        Assert.NotNull(body);
        Assert.Equal("Admin", body.Role);
    }

    // ─── Test 9: Response excludes PasswordHash ────────────────────────────────
    [Fact]
    public async Task Login_Success_ResponseExcludesPasswordHash()
    {
        var userId = Guid.NewGuid();
        var user = new User { Id = userId, Email = "a@b.com", PasswordHash = "SHOULD_NOT_APPEAR", Role = UserRole.Recruiter, IsActive = true };

        var authMock = new Mock<IAuthService>();
        authMock.Setup(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LoginResult.SuccessResult("token", DateTime.UtcNow.AddMinutes(60), user));

        var client = CreateClientWithMockedAuth(authMock);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { Email = "a@b.com", Password = "p" });
        var body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("SHOULD_NOT_APPEAR", body);
        Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
    }

    // ─── Test 10: Response excludes signing secret ─────────────────────────────
    [Fact]
    public async Task Login_Success_ResponseExcludesSigningSecret()
    {
        var userId = Guid.NewGuid();
        var user = new User { Id = userId, Email = "a@b.com", PasswordHash = "h", Role = UserRole.Recruiter, IsActive = true };

        var authMock = new Mock<IAuthService>();
        authMock.Setup(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LoginResult.SuccessResult("token", DateTime.UtcNow.AddMinutes(60), user));

        var client = CreateClientWithMockedAuth(authMock);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { Email = "a@b.com", Password = "p" });
        var body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain(JwtTestHelper.TestSecret, body);
        Assert.DoesNotContain("signingKey", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret", body, StringComparison.OrdinalIgnoreCase);
    }
}

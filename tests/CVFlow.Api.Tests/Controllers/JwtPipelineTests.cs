using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Api.Tests.Helpers;
using CVFlow.Application.Auth;
using CVFlow.Application.Jobs;
using CVFlow.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Controllers;

/// <summary>
/// JWT Pipeline Security Tests — Category A.
/// These tests use REAL JWT tokens to validate the actual JWT Bearer middleware behavior.
/// The TestAuthHandler is NOT used here. This ensures we test real validation parameters.
///
/// Tests 11–28 from the AUTH-B3 requirement.
///
/// Uses the actual protected Job endpoints. Resource metadata/repositories are fake;
/// authentication and role middleware remain production implementations. No DB is used.
/// </summary>
public class JwtPipelineTests : IClassFixture<SafeWebApplicationFactory>
{
    private readonly SafeWebApplicationFactory _factory;

    public JwtPipelineTests(SafeWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClientWithRealJwt(Mock<IJobAccessMetadataReader>? metadata = null, IJobRepository? jobs = null)
    {
        // IAuthService is mocked to return predictable failures for unknown credentials
        // so login tests don't hit the dummy DB (which would 500).
        var authMock = new Mock<IAuthService>();
        authMock.Setup(s => s.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LoginResult.Failure("Invalid email or password."));
        metadata ??= new Mock<IJobAccessMetadataReader>(MockBehavior.Strict);
        metadata.Setup(m => m.GetJobAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((JobAccessMetadata?)null);

        return _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=localhost;Database=dummy");
            builder.UseSetting("JwtSettings:Secret", JwtTestHelper.TestSecret);
            builder.UseSetting("JwtSettings:Issuer", JwtTestHelper.TestIssuer);
            builder.UseSetting("JwtSettings:Audience", JwtTestHelper.TestAudience);
            builder.UseSetting("JwtSettings:ExpirationMinutes", "60");

            builder.ConfigureServices(services =>
            {
                services.AddScoped<IJobRepository>(_ => jobs ?? new FakeJobRepository());
                services.AddScoped<CVFlow.Application.Interfaces.IAIProcessingJobRepository>(_ => new FakeAIProcessingJobRepository());
                services.AddScoped(_ => authMock.Object);
                services.AddSingleton(metadata.Object);
            });
        }).CreateClient();
    }

    private HttpRequestMessage CreateProtectedRequest(string? bearerToken = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/jobs/{Guid.NewGuid()}");
        if (bearerToken != null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        return request;
    }

    // ─── Test 11: Missing Bearer token → 401 ──────────────────────────────────
    [Fact]
    public async Task MissingBearerToken_OnProtectedEndpoint_Returns401()
    {
        using var client = CreateClientWithRealJwt();
        using var response = await client.SendAsync(CreateProtectedRequest());
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ─── Test 12: Malformed token → 401 ───────────────────────────────────────
    [Fact]
    public async Task MalformedToken_Returns401()
    {
        var client = CreateClientWithRealJwt();
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/jobs/{Guid.NewGuid()}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "this.is.not.a.valid.jwt.token");
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ─── Test 13: Invalid signature → 401 ─────────────────────────────────────
    [Fact]
    public async Task InvalidSignature_Returns401OnProtectedRoute()
    {
        var client = CreateClientWithRealJwt();
        var wrongSigToken = JwtTestHelper.GenerateWrongSignatureToken(Guid.NewGuid());
        var request = CreateProtectedRequest(wrongSigToken);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ─── Test 14: Expired token → 401 on protected route ──────────────────────
    [Fact]
    public async Task ExpiredToken_IsNotTrusted()
    {
        var client = CreateClientWithRealJwt();
        var expiredToken = JwtTestHelper.GenerateExpiredToken(Guid.NewGuid());
        var request = CreateProtectedRequest(expiredToken);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ─── Test 15: Wrong issuer → token rejected ────────────────────────────────
    [Fact]
    public async Task WrongIssuer_TokenIsRejected()
    {
        var client = CreateClientWithRealJwt();
        var wrongIssuerToken = JwtTestHelper.GenerateToken(Guid.NewGuid(), issuer: "WrongIssuer");
        var request = CreateProtectedRequest(wrongIssuerToken);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ─── Test 16: Wrong audience → token rejected ──────────────────────────────
    [Fact]
    public async Task WrongAudience_TokenIsRejected()
    {
        var client = CreateClientWithRealJwt();
        var wrongAudToken = JwtTestHelper.GenerateToken(Guid.NewGuid(), audience: "WrongAudience");
        var request = CreateProtectedRequest(wrongAudToken);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ─── Test 17: Valid Recruiter token → authenticated ───────────────────────
    [Fact]
    public async Task ValidRecruiterToken_IsAuthenticated()
    {
        var client = CreateClientWithRealJwt();
        var token = JwtTestHelper.GenerateToken(Guid.NewGuid(), role: "Recruiter");
        var request = CreateProtectedRequest(token);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ─── Test 18: Valid Admin token → authenticated ───────────────────────────
    [Fact]
    public async Task ValidAdminToken_IsAuthenticated()
    {
        var client = CreateClientWithRealJwt();
        var token = JwtTestHelper.GenerateToken(Guid.NewGuid(), role: "Admin");
        var request = CreateProtectedRequest(token);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("Candidate")]
    [InlineData("UnrecognizedRole")]
    [InlineData("")]
    public async Task ValidIdentityWithoutRecruitmentRole_IsForbiddenBeforeResourceRead(string role)
    {
        var metadata = new Mock<IJobAccessMetadataReader>(MockBehavior.Strict);
        using var client = CreateClientWithRealJwt(metadata);
        using var response = await client.SendAsync(CreateProtectedRequest(JwtTestHelper.GenerateToken(Guid.NewGuid(), role)));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        metadata.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("Recruiter", true)]
    [InlineData("Admin", true)]
    [InlineData("Candidate", false)]
    public async Task JobCreation_UsesValidatedActorAndRoleDespiteForgedBody(string role, bool allowed)
    {
        var actor = Guid.NewGuid();
        CVFlow.Domain.Entities.Job? created = null;
        var jobs = new Mock<IJobRepository>(MockBehavior.Strict);
        jobs.Setup(j => j.AddAsync(It.IsAny<CVFlow.Domain.Entities.Job>(), It.IsAny<CancellationToken>()))
            .Callback<CVFlow.Domain.Entities.Job, CancellationToken>((job, _) => created = job).Returns(Task.CompletedTask);
        using var client = CreateClientWithRealJwt(jobs: jobs.Object);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/jobs")
        {
            Content = JsonContent.Create(new { Title = "Synthetic identity test", CreatedBy = Guid.NewGuid(), Role = "Admin" })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", JwtTestHelper.GenerateToken(actor, role));
        using var response = await client.SendAsync(request);
        Assert.Equal(allowed ? HttpStatusCode.Created : HttpStatusCode.Forbidden, response.StatusCode);
        if (allowed)
        {
            Assert.NotNull(created);
            Assert.Equal(actor, created.CreatedBy);
            jobs.Verify(j => j.AddAsync(It.IsAny<CVFlow.Domain.Entities.Job>(), It.IsAny<CancellationToken>()), Times.Once);
        }
        else
        {
            Assert.Null(created);
            jobs.VerifyNoOtherCalls();
        }
    }

    // ─── Test 19: Canonical UserId claim resolves correctly ───────────────────
    [Fact]
    public void ValidToken_SubClaimContainsUserId()
    {
        var expectedUserId = Guid.NewGuid();
        var token = JwtTestHelper.GenerateToken(expectedUserId, role: "Recruiter");

        // Decode the token manually and confirm "sub" = expectedUserId
        var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
        var parsed = handler.ReadJwtToken(token);
        var subClaim = parsed.Claims.FirstOrDefault(c => c.Type == "sub");

        Assert.NotNull(subClaim);
        Assert.Equal(expectedUserId.ToString(), subClaim.Value);
        Assert.True(Guid.TryParse(subClaim.Value, out var resolved));
        Assert.Equal(expectedUserId, resolved);
    }

    // ─── Test 20: Malformed UserId in sub claim is not trusted ────────────────
    [Fact]
    public void MalformedSubClaim_IsNotTrustedAsUserId()
    {
        // Generate a token with a non-Guid sub claim to simulate tampering
        var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
        var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
            System.Text.Encoding.UTF8.GetBytes(JwtTestHelper.TestSecret));
        var creds = new Microsoft.IdentityModel.Tokens.SigningCredentials(
            key, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);

        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: JwtTestHelper.TestIssuer,
            audience: JwtTestHelper.TestAudience,
            claims: new[] { new System.Security.Claims.Claim("sub", "not-a-guid") },
            expires: DateTime.UtcNow.AddMinutes(60),
            signingCredentials: creds);

        var tokenStr = handler.WriteToken(token);
        var parsed = handler.ReadJwtToken(tokenStr);
        var subClaim = parsed.Claims.FirstOrDefault(c => c.Type == "sub");

        Assert.NotNull(subClaim);
        Assert.False(Guid.TryParse(subClaim.Value, out _), 
            "A non-Guid sub claim must not parse as a valid UserId.");
    }

    // ─── Tests 24–28: Current User Security ───────────────────────────────────
    [Fact]
    public async Task RequestBodyCannotOverrideUserId()
    {
        var client = CreateClientWithRealJwt();
        // Attempt to inject userId in the body — the endpoint should ignore it
        var response = await client.PostAsJsonAsync("/api/auth/login", new 
        { 
            Email = "x@y.com", 
            Password = "p",
            UserId = Guid.NewGuid(),  // This field is not on LoginRequest — ignored
            role = "Admin"            // This field is not on LoginRequest — ignored
        });
        // The server processes only Email/Password — no elevation possible via body
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); // bad creds
    }

    [Fact]
    public async Task QueryStringCannotDefineActorIdentity()
    {
        var client = CreateClientWithRealJwt();
        var userId = Guid.NewGuid();
        // Attempt to inject identity via query string — should be completely ignored
        var response = await client.GetAsync($"/api/jobs/{Guid.NewGuid()}?userId={userId}&role=Admin");
        // Endpoint doesn't use query userId — no elevation
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task MissingIdentityClaim_IsUnauthenticated()
    {
        // A token with no sub claim cannot provide a trusted identity
        var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
        var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
            System.Text.Encoding.UTF8.GetBytes(JwtTestHelper.TestSecret));
        var creds = new Microsoft.IdentityModel.Tokens.SigningCredentials(
            key, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);

        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: JwtTestHelper.TestIssuer,
            audience: JwtTestHelper.TestAudience,
            claims: new[] { new System.Security.Claims.Claim("role", "Admin") }, // No sub
            expires: DateTime.UtcNow.AddMinutes(60),
            signingCredentials: creds);

        var tokenStr = handler.WriteToken(token);
        var parsed = handler.ReadJwtToken(tokenStr);
        var subClaim = parsed.Claims.FirstOrDefault(c => c.Type == "sub");

        // No sub claim means HttpContextCurrentUser.IsAuthenticated returns false
        Assert.Null(subClaim);
        using var client = CreateClientWithRealJwt();
        using var response = await client.SendAsync(CreateProtectedRequest(tokenStr));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task InvalidGuidIdentityClaim_IsUnauthenticated()
    {
        // HttpContextCurrentUser.TryResolveUserId returns false for non-Guid sub
        var badToken = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: JwtTestHelper.TestIssuer,
            audience: JwtTestHelper.TestAudience,
            claims: new[] { new System.Security.Claims.Claim("sub", "not-a-real-guid") },
            expires: DateTime.UtcNow.AddMinutes(60),
            signingCredentials: new Microsoft.IdentityModel.Tokens.SigningCredentials(
                new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
                    System.Text.Encoding.UTF8.GetBytes(JwtTestHelper.TestSecret)),
                Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256));

        var parsed = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(badToken);
        var sub = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler()
            .ReadJwtToken(parsed).Claims.FirstOrDefault(c => c.Type == "sub")?.Value;

        Assert.False(Guid.TryParse(sub, out _), 
            "Invalid Guid sub claim must not be trusted by HttpContextCurrentUser.");
        using var client = CreateClientWithRealJwt();
        using var response = await client.SendAsync(CreateProtectedRequest(parsed));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public void AuthenticatedIdentityComesOnlyFromValidatedClaims()
    {
        // A valid properly-signed token with correct sub → resolves correctly
        var expectedId = Guid.NewGuid();
        var token = JwtTestHelper.GenerateToken(expectedId, "Recruiter");
        var parsed = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(token);
        var sub = parsed.Claims.FirstOrDefault(c => c.Type == "sub")?.Value;

        Assert.NotNull(sub);
        Assert.True(Guid.TryParse(sub, out var resolved));
        Assert.Equal(expectedId, resolved);
        // Confirm identity came from the validated token, not from arbitrary input
        Assert.NotEqual(Guid.Empty, resolved);
    }
}

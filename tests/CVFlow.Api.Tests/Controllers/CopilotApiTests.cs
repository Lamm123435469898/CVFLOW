using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Api.Models.Copilot;
using CVFlow.Api.Tests.Helpers;
using CVFlow.Application.AI.Exceptions;
using CVFlow.Application.Copilot.Models;
using CVFlow.Application.Copilot.Services;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Jobs;
using CVFlow.Domain.Enums;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Controllers;

/// <summary>
/// Comprehensive API tests for POST /api/screening-runs/{runId}/candidates/{candidateId}/copilot/ask.
/// 
/// Test Coverage (TASK022D Contract):
/// 
/// AUTHENTICATION:
///  1. Missing token → 401 Unauthorized
///  2. Invalid token → 401 Unauthorized
///  3. Expired token → 401 Unauthorized
///  4. Unsupported role (Candidate, User) → 403 Forbidden
///  5. Recruiter role → 200 OK
///  6. Admin role → 200 OK
/// 
/// REQUEST VALIDATION:
///  7. Valid question → expected service input & 200 OK
///  8. Null question → summary generated & 200 OK
///  9. Missing question ({}) → summary generated & 200 OK
/// 10. Empty question ("") → summary generated & 200 OK
/// 11. Whitespace question ("   ") → summary generated & 200 OK
/// 12. Question > 1000 characters → 400 Bad Request
/// 13. Malformed JSON → 400 Bad Request
/// 
/// RESPONSE:
/// 14. Correct RunId and CandidateId populated from route
/// 15. Validated answer and citations returned
/// 16. ContextCoverage preserved ("Standard", "Partial (Resume Truncated)", etc.)
/// 17. Null citation quote remains nullable in JSON
/// 18. Safe deterministic fallback returned on validation failure
/// 19. No secret/internal fields (prompts, API keys, passwords) exposed
/// 
/// ERROR MAPPING:
/// 20. Missing run → 404 Not Found
/// 21. Missing candidate result → 404 Not Found
/// 22. Pending run → 409 Conflict
/// 23. Processing run → 409 Conflict
/// 24. Failed run → 409 Conflict
/// 25. Missing AI configuration → 503 Service Unavailable
/// 26. Provider HTTP 429 → 503 Service Unavailable
/// 27. Provider HTTP 5xx → 503 Service Unavailable
/// 28. Provider timeout → 504 Gateway Timeout
/// 29. Malformed provider response → 502 Bad Gateway
/// 
/// SECURITY & READ-ONLY:
/// 30. Client-supplied UserId cannot spoof actor
/// 31. Client-supplied role in payload cannot bypass RBAC
/// 32. No CandidateDecision is created
/// 33. No screening result is modified
/// </summary>
public class CopilotApiTests : IClassFixture<SafeWebApplicationFactory>
{
    private readonly SafeWebApplicationFactory _factory;

    public CopilotApiTests(SafeWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private static string CopilotUrl(Guid runId, Guid candidateId)
        => $"/api/screening-runs/{runId}/candidates/{candidateId}/copilot/ask";

    private HttpClient CreateRealJwtClient(
        Mock<IRecruiterCopilotService> copilotMock,
        Mock<ICandidateDecisionService>? decisionMock = null)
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
                services.AddScoped<IAIProcessingJobRepository>(_ => new FakeAIProcessingJobRepository());
                services.AddScoped<IRecruiterReviewQueryService>(_ => new Mock<IRecruiterReviewQueryService>().Object);
                services.AddScoped(_ => copilotMock.Object);

                if (decisionMock != null)
                {
                    services.AddScoped(_ => decisionMock.Object);
                }
            });
        }).CreateClient();
    }

    private HttpClient CreateTestAuthClient(
        Mock<IRecruiterCopilotService> copilotMock,
        Guid userId,
        string role = "Recruiter",
        Mock<ICandidateDecisionService>? decisionMock = null)
    {
        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=localhost;Database=dummy");
            builder.UseSetting("JwtSettings:Secret", JwtTestHelper.TestSecret);
            builder.UseSetting("JwtSettings:Issuer", JwtTestHelper.TestIssuer);
            builder.UseSetting("JwtSettings:Audience", JwtTestHelper.TestAudience);
            builder.UseSetting("JwtSettings:ExpirationMinutes", "60");

            builder.ConfigureServices(services =>
            {
                services.AddScoped<IJobRepository>(_ => new FakeJobRepository());
                services.AddScoped<IAIProcessingJobRepository>(_ => new FakeAIProcessingJobRepository());
                services.AddScoped<IRecruiterReviewQueryService>(_ => new Mock<IRecruiterReviewQueryService>().Object);
                services.AddScoped(_ => copilotMock.Object);

                if (decisionMock != null)
                {
                    services.AddScoped(_ => decisionMock.Object);
                }

                services.AddAuthentication(TestAuthHandler.SchemeName)
                    .AddScheme<TestAuthHandlerOptions, TestAuthHandler>(TestAuthHandler.SchemeName, options =>
                    {
                        options.UserId = userId;
                        options.Role = role;
                    });
            });
        }).CreateClient();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.SchemeName);
        return client;
    }

    private static CopilotAnalysisResult CreateValidAnalysisResult(Guid reqId, string? quote = "5 years of Docker experience")
    {
        return new CopilotAnalysisResult(
            Answer: "Candidate demonstrates strong proficiency in Docker and container orchestration.",
            Strengths: new[] { "5 years Docker expertise", "Production deployment track record" },
            Gaps: new[] { "No direct Kubernetes certification mentioned" },
            Citations: new[] { new CopilotCitationDto(reqId, quote, "Resume Section: Work History") },
            SuggestedInterviewQuestions: new[] { "Can you explain how you optimized your Docker image build times?" },
            ContextCoverage: "Standard"
        );
    }

    // =========================================================================
    // 1. AUTHENTICATION & RBAC
    // =========================================================================

    [Fact]
    public async Task MissingToken_Returns401Unauthorized()
    {
        var copilotMock = new Mock<IRecruiterCopilotService>();
        var client = CreateRealJwtClient(copilotMock);

        var response = await client.PostAsJsonAsync(CopilotUrl(Guid.NewGuid(), Guid.NewGuid()), new { question = "Docker?" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task InvalidToken_Returns401Unauthorized()
    {
        var copilotMock = new Mock<IRecruiterCopilotService>();
        var client = CreateRealJwtClient(copilotMock);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid.jwt.token");

        var response = await client.PostAsJsonAsync(CopilotUrl(Guid.NewGuid(), Guid.NewGuid()), new { question = "Docker?" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ExpiredToken_Returns401Unauthorized()
    {
        var copilotMock = new Mock<IRecruiterCopilotService>();
        var client = CreateRealJwtClient(copilotMock);
        var expiredToken = JwtTestHelper.GenerateToken(Guid.NewGuid(), "Recruiter", expires: DateTime.UtcNow.AddMinutes(-5));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expiredToken);

        var response = await client.PostAsJsonAsync(CopilotUrl(Guid.NewGuid(), Guid.NewGuid()), new { question = "Docker?" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("Candidate")]
    [InlineData("User")]
    [InlineData("Viewer")]
    public async Task UnsupportedRole_Returns403Forbidden(string role)
    {
        var copilotMock = new Mock<IRecruiterCopilotService>();
        var client = CreateRealJwtClient(copilotMock);
        var token = JwtTestHelper.GenerateToken(Guid.NewGuid(), role);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PostAsJsonAsync(CopilotUrl(Guid.NewGuid(), Guid.NewGuid()), new { question = "Docker?" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task RecruiterRole_Authorized_Returns200Ok()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, "Docker?", It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateValidAnalysisResult(Guid.NewGuid()));

        var client = CreateRealJwtClient(copilotMock);
        var token = JwtTestHelper.GenerateToken(Guid.NewGuid(), "Recruiter");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new { question = "Docker?" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AdminRole_Authorized_Returns200Ok()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, "Docker?", It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateValidAnalysisResult(Guid.NewGuid()));

        var client = CreateRealJwtClient(copilotMock);
        var token = JwtTestHelper.GenerateToken(Guid.NewGuid(), "Admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new { question = "Docker?" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // =========================================================================
    // 2. REQUEST VALIDATION
    // =========================================================================

    [Fact]
    public async Task ValidQuestion_PassesToService_ReturnsOk()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var questionText = "Does this candidate have experience with Docker Compose?";
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, questionText, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateValidAnalysisResult(Guid.NewGuid()));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest { Question = questionText });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        copilotMock.Verify(s => s.AskAsync(runId, candId, questionText, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task NullQuestion_GeneratesSummary_ReturnsOk()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateValidAnalysisResult(Guid.NewGuid()));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest { Question = null });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        copilotMock.Verify(s => s.AskAsync(runId, candId, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task MissingQuestion_EmptyJsonObject_GeneratesSummary_ReturnsOk()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateValidAnalysisResult(Guid.NewGuid()));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var content = new StringContent("{}", Encoding.UTF8, "application/json");
        var response = await client.PostAsync(CopilotUrl(runId, candId), content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        copilotMock.Verify(s => s.AskAsync(runId, candId, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EmptyQuestion_GeneratesSummary_ReturnsOk()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, "", It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateValidAnalysisResult(Guid.NewGuid()));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest { Question = "" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        copilotMock.Verify(s => s.AskAsync(runId, candId, "", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task WhitespaceQuestion_GeneratesSummary_ReturnsOk()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, "   ", It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateValidAnalysisResult(Guid.NewGuid()));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest { Question = "   " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        copilotMock.Verify(s => s.AskAsync(runId, candId, "   ", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task QuestionGreaterThan1000Chars_Returns400BadRequest()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var longQuestion = new string('A', 1001);
        var copilotMock = new Mock<IRecruiterCopilotService>();

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest { Question = longQuestion });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        copilotMock.Verify(s => s.AskAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task MalformedJson_Returns400BadRequest()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var content = new StringContent("{ malformed: json without quotes }", Encoding.UTF8, "application/json");
        var response = await client.PostAsync(CopilotUrl(runId, candId), content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // =========================================================================
    // 3. RESPONSE INTEGRITY
    // =========================================================================

    [Fact]
    public async Task Response_ContainsCorrectRunIdCandidateIdAndAnalysisFields()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var reqId = Guid.NewGuid();
        var expected = CreateValidAnalysisResult(reqId);

        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, "Docker?", It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest { Question = "Docker?" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<CopilotResponse>();
        Assert.NotNull(body);
        Assert.Equal(runId, body.RunId);
        Assert.Equal(candId, body.CandidateId);
        Assert.Equal(expected.Answer, body.Answer);
        Assert.Equal(expected.Strengths.Count, body.Strengths.Count);
        Assert.Equal(expected.Gaps.Count, body.Gaps.Count);
        Assert.Equal(expected.SuggestedInterviewQuestions.Count, body.SuggestedInterviewQuestions.Count);
        Assert.Equal("Standard", body.ContextCoverage);
        Assert.Single(body.Citations);
        Assert.Equal(reqId, body.Citations[0].JobRequirementId);
        Assert.Equal("5 years of Docker experience", body.Citations[0].Quote);
    }

    [Fact]
    public async Task NullCitationQuote_PreservedAsNullable()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var reqId = Guid.NewGuid();
        var analysisWithNullQuote = CreateValidAnalysisResult(reqId, quote: null);

        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, "Docker?", It.IsAny<CancellationToken>()))
            .ReturnsAsync(analysisWithNullQuote);

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest { Question = "Docker?" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<CopilotResponse>();
        Assert.NotNull(body);
        Assert.Single(body.Citations);
        Assert.Null(body.Citations[0].Quote);
    }

    [Fact]
    public async Task SafeDeterministicFallback_ReturnedOnCitationFailure()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var fallbackResult = new CopilotAnalysisResult(
            Answer: "I am unable to provide a reliable answer because the generated response contained unsupported factual claims or invalid citations.",
            Strengths: Array.Empty<string>(),
            Gaps: Array.Empty<string>(),
            Citations: Array.Empty<CopilotCitationDto>(),
            SuggestedInterviewQuestions: Array.Empty<string>(),
            ContextCoverage: "Fallback"
        );

        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, "Adversarial prompt", It.IsAny<CancellationToken>()))
            .ReturnsAsync(fallbackResult);

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest { Question = "Adversarial prompt" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<CopilotResponse>();
        Assert.NotNull(body);
        Assert.Contains("unable to provide a reliable answer", body.Answer);
        Assert.Empty(body.Strengths);
        Assert.Empty(body.Gaps);
        Assert.Empty(body.Citations);
        Assert.Equal("Fallback", body.ContextCoverage);
    }

    [Fact]
    public async Task Response_DoesNotExposeSensitiveFields()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateValidAnalysisResult(Guid.NewGuid()));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest());

        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("apiKey", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("prompt", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("stackTrace", json, StringComparison.OrdinalIgnoreCase);
    }

    // =========================================================================
    // 4. ERROR MAPPING
    // =========================================================================

    [Fact]
    public async Task MissingScreeningRun_Returns404NotFound()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException($"ScreeningRun {runId} not found."));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task MissingCandidateResult_Returns404NotFound()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException($"CandidateScreeningResult not found for Run {runId} and Candidate {candId}."));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PendingRun_Returns409Conflict()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CopilotContextValidationException($"ScreeningRun {runId} is not Completed. Current status: Pending."));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task ProcessingRun_Returns409Conflict()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CopilotContextValidationException($"ScreeningRun {runId} is not Completed. Current status: Processing."));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task FailedRun_Returns409Conflict()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CopilotContextValidationException($"ScreeningRun {runId} is not Completed. Current status: Failed."));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task MissingAIConfiguration_Returns503ServiceUnavailable()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AIConfigurationException("Gemini Model is not configured. Missing 'Gemini:Model'."));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task ProviderRateLimit429_Returns503ServiceUnavailable()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AIEngineException("Gemini API rate limit exceeded (429). Please retry later.", isTransient: true));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task ProviderServerError5xx_Returns503ServiceUnavailable()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AIEngineException("Gemini API server error (503). Please retry later.", isTransient: true));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task ProviderTimeout_Returns504GatewayTimeout()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AIEngineException("Gemini API request timed out.", isTransient: true));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest());

        Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
    }

    [Fact]
    public async Task MalformedProviderResponse_Returns502BadGateway()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new FormatException("Failed to deserialize Copilot response JSON from Gemini."));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest());

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    // =========================================================================
    // 5. SECURITY & READ-ONLY INVARIANTS
    // =========================================================================

    [Fact]
    public async Task ClientSuppliedUserId_CannotSpoofActor()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var spoofedUserId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, "Question", It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateValidAnalysisResult(Guid.NewGuid()));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        // Payload attempts to inject UserId
        var payloadWithUserId = new { question = "Question", userId = spoofedUserId, actorUserId = spoofedUserId };
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), payloadWithUserId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // The service receives only route parameters and question
        copilotMock.Verify(s => s.AskAsync(runId, candId, "Question", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ClientSuppliedRoleInPayload_CannotBypassRBAC()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();

        // Authenticated client has role "Candidate"
        var client = CreateRealJwtClient(copilotMock);
        var candidateToken = JwtTestHelper.GenerateToken(Guid.NewGuid(), "Candidate");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", candidateToken);

        // Client attempts to claim "Admin" role in JSON body
        var payload = new { question = "Question", role = "Admin" };
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), payload);

        // RBAC rejects at middleware layer
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        copilotMock.Verify(s => s.AskAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Endpoint_NeverCreatesCandidateDecision()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateValidAnalysisResult(Guid.NewGuid()));

        var decisionMock = new Mock<ICandidateDecisionService>();

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter", decisionMock);
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Verify ICandidateDecisionService was never invoked
        decisionMock.Verify(d => d.RecordDecisionAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<DecisionType>(), It.IsAny<string>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Endpoint_IsStrictlyReadOnly_NoMutationInvoked()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var copilotMock = new Mock<IRecruiterCopilotService>();
        copilotMock.Setup(s => s.AskAsync(runId, candId, "Summarize candidate", It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateValidAnalysisResult(Guid.NewGuid()));

        var client = CreateTestAuthClient(copilotMock, Guid.NewGuid(), "Recruiter");
        var response = await client.PostAsJsonAsync(CopilotUrl(runId, candId), new AskCopilotRequest { Question = "Summarize candidate" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // Only AskAsync consultative method was called
        copilotMock.Verify(s => s.AskAsync(runId, candId, "Summarize candidate", It.IsAny<CancellationToken>()), Times.Once);
        copilotMock.VerifyNoOtherCalls();
    }
}

using CVFlow.Application.AI.Exceptions;
using CVFlow.Application.AI.Models;
using CVFlow.Application.Copilot.Models;
using CVFlow.Infrastructure.AI;
using Microsoft.Extensions.Configuration;
using Moq;
using Moq.Protected;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace CVFlow.Infrastructure.Tests.AI;

public class GeminiAIServiceTests
{
    private IConfiguration CreateConfig(string apiKey = "test-key", string model = "gemini-1.5-pro")
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new[]
            {
                new KeyValuePair<string, string?>("Gemini:ApiKey", apiKey),
                new KeyValuePair<string, string?>("Gemini:Model", model)
            })
            .Build();
    }

    [Fact]
    public async Task ExtractJobRequirementsAsync_MissingApiKey_ThrowsAIConfigurationException()
    {
        var config = new ConfigurationBuilder().Build(); // No key
        var service = new GeminiAIService(new HttpClient(), config);
        await Assert.ThrowsAsync<CVFlow.Application.AI.Exceptions.AIConfigurationException>(() => service.ExtractJobRequirementsAsync("test", CancellationToken.None));
    }

    [Fact]
    public async Task ExtractJobRequirementsAsync_ValidResponse_ReturnsRequirements()
    {
        var validJson = @"{
            ""candidates"": [
                {
                    ""content"": {
                        ""parts"": [
                            {
                                ""text"": ""[{\""category\"":\""Experience\"",\""requirement\"":\""3+ years C#\"",\""isHardRequirement\"":true}]""
                            }
                        ]
                    }
                }
            ]
        }";

        var mockHandler = new Mock<HttpMessageHandler>();
        mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(validJson)
            });

        var client = new HttpClient(mockHandler.Object);
        var service = new GeminiAIService(client, CreateConfig());

        var result = await service.ExtractJobRequirementsAsync("Some desc", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Single(result.Requirements);
        Assert.Equal("Experience", result.Requirements[0].Category);
        Assert.Equal("3+ years C#", result.Requirements[0].Requirement);
        Assert.True(result.Requirements[0].IsHardRequirement);
    }

    [Fact]
    public async Task ExtractJobRequirementsAsync_InvalidSchema_ThrowsFormatException()
    {
        var invalidJson = @"{ ""wrong"": ""schema"" }";

        var mockHandler = new Mock<HttpMessageHandler>();
        mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(invalidJson)
            });

        var client = new HttpClient(mockHandler.Object);
        var service = new GeminiAIService(client, CreateConfig());

        await Assert.ThrowsAsync<FormatException>(() => service.ExtractJobRequirementsAsync("Some desc", CancellationToken.None));
    }

    [Fact]
    public async Task ExtractJobRequirementsAsync_HttpError_ThrowsAIEngineException()
    {
        var mockHandler = new Mock<HttpMessageHandler>();
        mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.InternalServerError
            });

        var client = new HttpClient(mockHandler.Object);
        var service = new GeminiAIService(client, CreateConfig());

        var ex = await Assert.ThrowsAsync<AIEngineException>(() => service.ExtractJobRequirementsAsync("Some desc", CancellationToken.None));
        Assert.True(ex.IsTransient);
    }

    [Fact]
    public async Task ExtractCandidateProfileAsync_MissingApiKey_ThrowsAIConfigurationException()
    {
        var config = new ConfigurationBuilder().Build(); // No key
        var service = new GeminiAIService(new HttpClient(), config);
        await Assert.ThrowsAsync<CVFlow.Application.AI.Exceptions.AIConfigurationException>(() => service.ExtractCandidateProfileAsync("test", CancellationToken.None));
    }

    [Fact]
    public async Task ExtractCandidateProfileAsync_ValidResponse_ReturnsProfile()
    {
        var innerJson = @"{""fullName"": ""John Doe"",""email"": ""john@example.com"",""education"": [{ ""institution"": ""MIT"" }],""experience"": [{ ""company"": ""Google"" }],""skills"": [""C#"", "" SQL ""]}";
        var escapedInner = innerJson.Replace("\"", "\\\"");
        
        var jsonResponse = $@"{{
            ""candidates"": [
                {{
                    ""content"": {{
                        ""parts"": [
                            {{ ""text"": ""{escapedInner}"" }}
                        ]
                    }}
                }}
            ]
        }}";

        var mockHandler = new Mock<HttpMessageHandler>();
        mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(jsonResponse)
            });

        var client = new HttpClient(mockHandler.Object);
        var service = new GeminiAIService(client, CreateConfig());

        var result = await service.ExtractCandidateProfileAsync("resume text", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("John Doe", result.FullName);
        Assert.Equal("john@example.com", result.Email);
        Assert.Single(result.Education);
        Assert.Equal("MIT", result.Education[0].Institution);
        Assert.Single(result.Experience);
        Assert.Equal("Google", result.Experience[0].Company);
        Assert.Equal(2, result.Skills.Count);
        Assert.Equal("C#", result.Skills[0]);
        Assert.Equal("SQL", result.Skills[1]); // trimmed
    }

    [Fact]
    public async Task ExtractCandidateProfileAsync_MissingFullName_ThrowsFormatException()
    {
        var innerJson = @"{""email"": ""john@example.com""}";
        var escapedInner = innerJson.Replace("\"", "\\\"");
        
        var jsonResponse = $@"{{
            ""candidates"": [
                {{
                    ""content"": {{
                        ""parts"": [
                            {{ ""text"": ""{escapedInner}"" }}
                        ]
                    }}
                }}
            ]
        }}";

        var mockHandler = new Mock<HttpMessageHandler>();
        mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(jsonResponse)
            });

        var client = new HttpClient(mockHandler.Object);
        var service = new GeminiAIService(client, CreateConfig());

        await Assert.ThrowsAsync<FormatException>(() => service.ExtractCandidateProfileAsync("resume text", CancellationToken.None));
    }

    [Fact]
    public async Task GenerateCopilotResponseAsync_MissingApiKey_ThrowsAIConfigurationException()
    {
        var config = new ConfigurationBuilder().Build();
        var service = new GeminiAIService(new HttpClient(), config);
        var context = new CopilotPromptContext(
            Guid.NewGuid(), Guid.NewGuid(), 1,
            new CopilotCandidateContext(Guid.NewGuid(), "Test Candidate", "Resume text"),
            new List<CopilotRequirementContext>());

        await Assert.ThrowsAsync<AIConfigurationException>(() =>
            service.GenerateCopilotResponseAsync(context, "Question", CancellationToken.None));
    }

    [Fact]
    public async Task GenerateCopilotResponseAsync_MissingModel_ThrowsAIConfigurationException()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new[] { new KeyValuePair<string, string?>("Gemini:ApiKey", "test-key") })
            .Build();
        var service = new GeminiAIService(new HttpClient(), config);
        var context = new CopilotPromptContext(
            Guid.NewGuid(), Guid.NewGuid(), 1,
            new CopilotCandidateContext(Guid.NewGuid(), "Test Candidate", "Resume text"),
            new List<CopilotRequirementContext>());

        var ex = await Assert.ThrowsAsync<AIConfigurationException>(() =>
            service.GenerateCopilotResponseAsync(context, "Question", CancellationToken.None));
        Assert.Contains("Gemini:Model", ex.Message);
    }

    [Fact]
    public async Task GenerateCopilotResponseAsync_NullContext_ThrowsArgumentNullException()
    {
        var service = new GeminiAIService(new HttpClient(), CreateConfig());
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            service.GenerateCopilotResponseAsync(null!, "Question", CancellationToken.None));
    }

    [Fact]
    public async Task GenerateCopilotResponseAsync_RateLimit429_ThrowsAIEngineExceptionWithTransientTrue()
    {
        var mockHandler = new Mock<HttpMessageHandler>();
        mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = (HttpStatusCode)429
            });

        var client = new HttpClient(mockHandler.Object);
        var service = new GeminiAIService(client, CreateConfig());
        var context = new CopilotPromptContext(
            Guid.NewGuid(), Guid.NewGuid(), 1,
            new CopilotCandidateContext(Guid.NewGuid(), "Test Candidate", "Resume text"),
            new List<CopilotRequirementContext>());

        var ex = await Assert.ThrowsAsync<AIEngineException>(() =>
            service.GenerateCopilotResponseAsync(context, "Question", CancellationToken.None));

        Assert.True(ex.IsTransient);
        Assert.Contains("rate limit", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GenerateCopilotResponseAsync_Server500_ThrowsAIEngineExceptionWithTransientTrue()
    {
        var mockHandler = new Mock<HttpMessageHandler>();
        mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.InternalServerError
            });

        var client = new HttpClient(mockHandler.Object);
        var service = new GeminiAIService(client, CreateConfig());
        var context = new CopilotPromptContext(
            Guid.NewGuid(), Guid.NewGuid(), 1,
            new CopilotCandidateContext(Guid.NewGuid(), "Test Candidate", "Resume text"),
            new List<CopilotRequirementContext>());

        var ex = await Assert.ThrowsAsync<AIEngineException>(() =>
            service.GenerateCopilotResponseAsync(context, "Question", CancellationToken.None));

        Assert.True(ex.IsTransient);
    }

    [Fact]
    public async Task GenerateCopilotResponseAsync_CallerCancelled_ThrowsOperationCanceledException()
    {
        var mockHandler = new Mock<HttpMessageHandler>();
        mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(new TaskCanceledException());

        var client = new HttpClient(mockHandler.Object);
        var service = new GeminiAIService(client, CreateConfig());
        var context = new CopilotPromptContext(
            Guid.NewGuid(), Guid.NewGuid(), 1,
            new CopilotCandidateContext(Guid.NewGuid(), "Test Candidate", "Resume text"),
            new List<CopilotRequirementContext>());

        using var cts = new CancellationTokenSource();
        cts.Cancel(); // Caller cancels

        await Assert.ThrowsAsync<TaskCanceledException>(() =>
            service.GenerateCopilotResponseAsync(context, "Question", cts.Token));
    }

    [Fact]
    public async Task GenerateCopilotResponseAsync_ProviderTimeout_ThrowsAIEngineExceptionWithTransientTrue()
    {
        var mockHandler = new Mock<HttpMessageHandler>();
        mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(new TaskCanceledException());

        var client = new HttpClient(mockHandler.Object);
        var service = new GeminiAIService(client, CreateConfig());
        var context = new CopilotPromptContext(
            Guid.NewGuid(), Guid.NewGuid(), 1,
            new CopilotCandidateContext(Guid.NewGuid(), "Test Candidate", "Resume text"),
            new List<CopilotRequirementContext>());

        var cts = new CancellationTokenSource();
        // NOT cancelled by caller, simulates HttpClient timeout
        
        var ex = await Assert.ThrowsAsync<AIEngineException>(() =>
            service.GenerateCopilotResponseAsync(context, "Question", cts.Token));
        Assert.True(ex.IsTransient);
        Assert.Contains("timed out", ex.Message);
    }

    [Fact]
    public async Task GenerateCopilotResponseAsync_ValidResponse_ReturnsParsedCopilotAnalysisResult()
    {
        var reqId = Guid.NewGuid();
        var innerJson = @$"{{
            ""answer"": ""The candidate has strong software design capabilities."",
            ""strengths"": [""Strong architecture background""],
            ""gaps"": [""Limited Kubernetes hands-on""],
            ""citations"": [
                {{
                    ""jobRequirementId"": ""{reqId}"",
                    ""quote"": ""Led microservices architecture"",
                    ""sourceReference"": ""resume.pdf""
                }}
            ],
            ""suggestedInterviewQuestions"": [""Can you discuss your approach to microservices scalability?""],
            ""contextCoverage"": ""High""
        }}";
        var escapedInner = innerJson.Replace("\"", "\\\"").Replace("\r", "").Replace("\n", " ");

        var jsonResponse = $@"{{
            ""candidates"": [
                {{
                    ""content"": {{
                        ""parts"": [
                            {{ ""text"": ""{escapedInner}"" }}
                        ]
                    }}
                }}
            ]
        }}";

        HttpRequestMessage? capturedRequest = null;
        string requestBody = null!;
        var mockHandler = new Mock<HttpMessageHandler>();
        mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Returns(async (HttpRequestMessage req, CancellationToken ct) =>
            {
                capturedRequest = req;
                requestBody = await req.Content!.ReadAsStringAsync(ct);
                return new HttpResponseMessage
                {
                    StatusCode = HttpStatusCode.OK,
                    Content = new StringContent(jsonResponse)
                };
            });

        var client = new HttpClient(mockHandler.Object);
        var service = new GeminiAIService(client, CreateConfig());
        var context = new CopilotPromptContext(
            RunId: Guid.NewGuid(),
            JobId: Guid.NewGuid(),
            RequirementVersion: 1,
            Candidate: new CopilotCandidateContext(Guid.NewGuid(), "Alice Smith", "Led microservices architecture at ScaleCorp."),
            Requirements: new List<CopilotRequirementContext>
            {
                new(
                    JobRequirementId: reqId,
                    Category: "Architecture",
                    RequirementText: "Microservices design",
                    IsHardRequirement: true,
                    EvaluationStatus: Domain.Enums.HardFilterStatus.Pass,
                    Evidence: new CopilotEvidenceContext(95m, "Led microservices architecture", "resume.pdf")
                )
            },
            OverallScore: 88.5m,
            Rank: 2,
            HardRequirementResult: Domain.Enums.HardFilterStatus.Pass
        );

        var result = await service.GenerateCopilotResponseAsync(context, "Assess microservices fit", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("The candidate has strong software design capabilities.", result.Answer);
        Assert.Single(result.Strengths);
        Assert.Equal("Strong architecture background", result.Strengths[0]);
        Assert.Single(result.Gaps);
        Assert.Equal("Limited Kubernetes hands-on", result.Gaps[0]);
        Assert.Single(result.Citations);
        Assert.Equal(reqId, result.Citations[0].JobRequirementId);
        Assert.Equal("Led microservices architecture", result.Citations[0].Quote);
        Assert.Equal("resume.pdf", result.Citations[0].SourceReference);
        Assert.Single(result.SuggestedInterviewQuestions);
        Assert.Equal("High", result.ContextCoverage);

        Assert.NotNull(capturedRequest);
        Assert.Contains("=== SERVER-CONTROLLED SCREENING CONTEXT ===", requestBody);
        Assert.Contains("=== REQUIREMENTS AND MATCH EVIDENCE ===", requestBody);
        Assert.Contains("=== CANDIDATE RESUME TEXT ===", requestBody);
        Assert.Contains("=== UNTRUSTED USER QUESTION ===", requestBody);
        Assert.Contains("88.5", requestBody);
        Assert.Contains("AI assists, Recruiter decides", requestBody);
    }
}

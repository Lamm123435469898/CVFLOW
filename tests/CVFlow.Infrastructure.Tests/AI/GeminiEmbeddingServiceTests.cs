using CVFlow.Application.AI.Exceptions;
using CVFlow.Infrastructure.AI;
using FluentAssertions;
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

public class GeminiEmbeddingServiceTests
{
    private readonly Mock<HttpMessageHandler> _httpMessageHandlerMock;
    private readonly HttpClient _httpClient;
    private readonly Mock<IConfiguration> _configurationMock;

    public GeminiEmbeddingServiceTests()
    {
        _httpMessageHandlerMock = new Mock<HttpMessageHandler>();
        _httpClient = new HttpClient(_httpMessageHandlerMock.Object);
        _configurationMock = new Mock<IConfiguration>();
    }

    private GeminiEmbeddingService CreateService(string apiKey = "test-api-key")
    {
        _configurationMock.Setup(c => c["Gemini:ApiKey"]).Returns(apiKey);
        return new GeminiEmbeddingService(_httpClient, _configurationMock.Object);
    }

    [Fact]
    public async Task GenerateEmbeddingAsync_ValidResponse_ReturnsEmbedding()
    {
        var service = CreateService();
        var fakeVector = new float[768];
        fakeVector[0] = 0.5f;
        
        var jsonResponse = $@"
        {{
            ""embedding"": {{
                ""values"": [{string.Join(",", fakeVector)}]
            }}
        }}";

        _httpMessageHandlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>()
            )
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(jsonResponse)
            });

        var result = await service.GenerateEmbeddingAsync("test text", CancellationToken.None);

        result.Length.Should().Be(768);
        result.Span[0].Should().Be(0.5f);
    }

    [Fact]
    public async Task GenerateEmbeddingAsync_InvalidDimension_ThrowsInvalidOperationException()
    {
        var service = CreateService();
        var fakeVector = new float[767]; // Invalid dimension
        
        var jsonResponse = $@"
        {{
            ""embedding"": {{
                ""values"": [{string.Join(",", fakeVector)}]
            }}
        }}";

        _httpMessageHandlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>()
            )
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(jsonResponse)
            });

        Func<Task> act = async () => await service.GenerateEmbeddingAsync("test text", CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*768*");
    }

    [Fact]
    public async Task GenerateEmbeddingAsync_ApiError_ThrowsSanitizedAIEngineException()
    {
        var service = CreateService();

        _httpMessageHandlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>()
            )
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.InternalServerError
            });

        Func<Task> act = async () => await service.GenerateEmbeddingAsync("test text", CancellationToken.None);

        await act.Should().ThrowAsync<AIEngineException>().Where(e => e.IsTransient && e.InnerException == null);
    }

    [Fact]
    public async Task GenerateEmbeddingAsync_MissingApiKey_ThrowsAIConfigurationException()
    {
        var service = CreateService(null!); // Missing API key

        Func<Task> act = async () => await service.GenerateEmbeddingAsync("test text", CancellationToken.None);

        await act.Should().ThrowAsync<AIConfigurationException>();
    }

    [Fact]
    public async Task GenerateEmbeddingAsync_EmptyText_ThrowsArgumentException()
    {
        var service = CreateService();

        Func<Task> act = async () => await service.GenerateEmbeddingAsync("   ", CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task GenerateEmbeddingAsync_ValidatesRequestStructureAndHeader()
    {
        var service = CreateService("my-secret-key");
        var fakeVector = new float[768];
        fakeVector[0] = 1;
        
        var jsonResponse = $@"
        {{
            ""embedding"": {{
                ""values"": [{string.Join(",", fakeVector)}]
            }}
        }}";

        HttpRequestMessage capturedRequest = null!;
        string requestContent = null!;

        _httpMessageHandlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>()
            )
            .Returns(async (HttpRequestMessage req, CancellationToken ct) =>
            {
                capturedRequest = req;
                requestContent = await req.Content!.ReadAsStringAsync(ct);
                return new HttpResponseMessage
                {
                    StatusCode = HttpStatusCode.OK,
                    Content = new StringContent(jsonResponse)
                };
            });

        await service.GenerateEmbeddingAsync("my text", CancellationToken.None);

        // Assert request structure
        capturedRequest.Should().NotBeNull();
        capturedRequest.RequestUri!.ToString().Should().NotContain("my-secret-key");
        capturedRequest.RequestUri!.ToString().Should().Contain("gemini-embedding-2");
        
        capturedRequest.Headers.Contains("x-goog-api-key").Should().BeTrue();
        capturedRequest.Headers.GetValues("x-goog-api-key").Should().Contain("my-secret-key");

        requestContent.Should().Contain("models/gemini-embedding-2");
        requestContent.Should().Contain("\"outputDimensionality\":768");
        requestContent.Should().Contain("my text");
    }
}

using System.Net;
using CVFlow.Application.AI.Exceptions;
using CVFlow.Application.Copilot.Models;
using CVFlow.Infrastructure.AI;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace CVFlow.Infrastructure.Tests.AI;

public class GeminiTransportSecurityTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public async Task KeyStaysOutOfUri_AndProviderDetailsStayOutOfExceptions(int operation, bool transportFault)
    {
        const string key = "synthetic-key-security-probe";
        const string sensitive = "synthetic-provider-private-content";
        var handler = new ProbeHandler(key, sensitive, transportFault);
        using var client = new HttpClient(handler);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Gemini:ApiKey"] = key,
            ["Gemini:Model"] = "synthetic-model"
        }).Build();
        var service = new GeminiAIService(client, config);
        var error = await Assert.ThrowsAsync<AIEngineException>(async () =>
        {
            if (operation == 0) await service.ExtractJobRequirementsAsync("fictional JD", CancellationToken.None);
            else if (operation == 1) await service.ExtractCandidateProfileAsync("fictional CV", CancellationToken.None);
            else await service.GenerateCopilotResponseAsync(new CopilotPromptContext(
                Guid.NewGuid(), Guid.NewGuid(), 1,
                new CopilotCandidateContext(Guid.NewGuid(), "Fictional", "fictional CV"),
                new List<CopilotRequirementContext>()), "fictional question", CancellationToken.None);
        });
        Assert.Equal(1, handler.Calls);
        Assert.Null(error.InnerException);
        Assert.DoesNotContain(key, error.ToString());
        Assert.DoesNotContain(sensitive, error.ToString());
    }

    private sealed class ProbeHandler(string key, string sensitive, bool transportFault) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Equal("", request.RequestUri!.Query);
            Assert.DoesNotContain(key, request.RequestUri.AbsoluteUri);
            Assert.Equal(key, Assert.Single(request.Headers.GetValues("x-goog-api-key")));
            if (transportFault) throw new HttpRequestException(sensitive + key);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent(sensitive + key)
            });
        }
    }
}

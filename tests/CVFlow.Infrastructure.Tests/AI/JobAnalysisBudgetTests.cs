using System.Net;
using System.Text.Json;
using CVFlow.Application.Exceptions;
using CVFlow.Infrastructure.AI;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace CVFlow.Infrastructure.Tests.AI;

public sealed class JobAnalysisBudgetTests
{
    private sealed class Handler : HttpMessageHandler
    {
        public int Sends;
        public object?[] Rows = new object?[] { new { category = "Skills", requirement = "C#", isHardRequirement = false } };
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Sends++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(new
            { candidates = new[] { new { content = new { parts = new[] { new { text = JsonSerializer.Serialize(Rows) } } } } } })) });
        }
    }
    private static GeminiAIService Service(Handler handler) => new(new HttpClient(handler), new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Gemini:ApiKey"] = "synthetic-not-a-real-key", ["Gemini:Model"] = "synthetic" }).Build());

    [Fact]
    public async Task OversizedJd_DeniedBeforeHttp()
    {
        var h = new Handler();
        await Assert.ThrowsAsync<RecruitmentInputException>(() => Service(h).ExtractJobRequirementsAsync(new string('x', 20001), default));
        Assert.Equal(0, h.Sends);
    }

    [Theory]
    [InlineData("count")]
    [InlineData("text")]
    [InlineData("category")]
    [InlineData("aggregate")]
    [InlineData("null")]
    public async Task InvalidProviderShape_IsRejected_WithoutTruncationOrRetry(string shape)
    {
        var h = new Handler();
        h.Rows = shape == "null" ? new object?[] { null } : Enumerable.Range(0, shape == "count" ? 21 : shape == "aggregate" ? 11 : 1)
            .Select(_ => (object?)new { category = new string('c', shape == "category" ? 101 : 1),
                requirement = new string('x', shape == "text" ? 2001 : shape == "aggregate" ? 2000 : 2), isHardRequirement = false }).ToArray();
        await Assert.ThrowsAsync<FormatException>(() => Service(h).ExtractJobRequirementsAsync("SYNTHETIC JD", default));
        Assert.Equal(1, h.Sends);
    }

    [Fact]
    public async Task BoundaryJdAndTwentyCriteria_AreAcceptedIntact()
    {
        var h = new Handler { Rows = Enumerable.Range(0, 20).Select(i => (object?)new
        { category = "Skills", requirement = "Synthetic criterion " + i, isHardRequirement = false }).ToArray() };
        var result = await Service(h).ExtractJobRequirementsAsync(new string('x', 20000), default);
        Assert.Equal(20, result.Requirements.Count); Assert.Equal("Synthetic criterion 19", result.Requirements[19].Requirement);
        Assert.Equal(1, h.Sends);
    }
}

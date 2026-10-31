using System.Net;
using System.Net.Http.Headers;
using CVFlow.Api.Tests.Helpers;
using CVFlow.Application.AI.Exceptions;
using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Marketplace;
using CVFlow.Application.Resumes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Marketplace;

public sealed class ProviderBudgetHttpTests : IClassFixture<SafeWebApplicationFactory>
{
    private readonly SafeWebApplicationFactory factory;
    public ProviderBudgetHttpTests(SafeWebApplicationFactory factory) => this.factory = factory;
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BudgetDenial_Returns503WithoutPersistingCvOrSubstitutingAScore(bool unconfirmed)
    {
        var job = Guid.NewGuid();
        var store = new Mock<IMarketplaceStore>(MockBehavior.Strict);
        store.Setup(s => s.PublicJobAsync(job, It.IsAny<CancellationToken>())).ReturnsAsync(
            new PublicJob(job, "Synthetic", null, "Synthetic C#", 1, 1, DateTimeOffset.UtcNow, Array.Empty<PublicRequirement>()));
        var parser = new Mock<IResumeTextExtractor>(); parser.Setup(p => p.Supports(".pdf")).Returns(true);
        parser.Setup(p => p.ExtractTextAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())).ReturnsAsync("SYNTHETIC CV ONLY");
        var evaluator = new Mock<IPrivateCvEvaluator>();
        evaluator.Setup(e => e.EvaluateAsync(It.IsAny<string>(), It.IsAny<PublicJob>(), It.IsAny<CancellationToken>())).ThrowsAsync(new AIRequestBudgetException(unconfirmed));
        var files = new Mock<IFileStorage>(MockBehavior.Strict);
        using var app = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=dummy");
            b.UseSetting("JwtSettings:Secret", JwtTestHelper.TestSecret); b.UseSetting("JwtSettings:Issuer", JwtTestHelper.TestIssuer);
            b.UseSetting("JwtSettings:Audience", JwtTestHelper.TestAudience);
            b.ConfigureServices(s =>
            {
                s.AddSingleton(new MarketplaceOptions { Enabled = true, EnableSelfChecks = true });
                s.AddSingleton(store.Object); s.AddSingleton(evaluator.Object); s.AddSingleton(files.Object);
                foreach (var d in s.Where(d => d.ServiceType == typeof(IResumeTextExtractor)).ToArray()) s.Remove(d);
                s.AddSingleton(parser.Object);
            });
        });
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", JwtTestHelper.GenerateToken(Guid.NewGuid(), "Candidate"));
        using var body = new MultipartFormDataContent(); body.Add(new StringContent(job.ToString()), "jobId");
        body.Add(new StringContent("true"), "providerConsent"); body.Add(new ByteArrayContent("%PDF-1.4 SYNTHETIC ONLY"u8.ToArray()), "file", "synthetic.pdf");
        using var response = await client.PostAsync("/api/candidate/checks", body);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore);
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(!json.Contains("overallScore") && !json.Contains("SYNTHETIC CV"), "Budget error leaked content or fabricated a score");
        files.VerifyNoOtherCalls(); store.Verify(s => s.SaveCheckAsync(It.IsAny<CVFlow.Domain.Entities.PrivateCvCheck>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}

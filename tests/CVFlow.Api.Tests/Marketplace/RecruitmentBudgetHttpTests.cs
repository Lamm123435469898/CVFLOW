using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CVFlow.Api.Tests.Helpers;
using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Jobs;
using CVFlow.Application.Jobs.Requirements;
using CVFlow.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Marketplace;

public sealed class RecruitmentBudgetHttpTests : IClassFixture<SafeWebApplicationFactory>
{
    private readonly SafeWebApplicationFactory factory;
    public RecruitmentBudgetHttpTests(SafeWebApplicationFactory factory) => this.factory = factory;
    private HttpClient Client(Mock<IJobRepository> jobs, Mock<IAIProcessingJobRepository>? queue = null,
        Mock<IJobRequirementService>? requirements = null)
    {
        var access = new Mock<IJobAccessAuthorizer>(); access.Setup(a => a.RequireRecruitmentActor()).Returns(Guid.NewGuid());
        // Resource authorization is isolated here; real creator isolation has separate coverage.
        var client = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=dummy");
            b.UseSetting("JwtSettings:Secret", JwtTestHelper.TestSecret);
            b.UseSetting("JwtSettings:Issuer", JwtTestHelper.TestIssuer);
            b.UseSetting("JwtSettings:Audience", JwtTestHelper.TestAudience);
            b.ConfigureServices(s =>
            {
                s.AddSingleton(jobs.Object); s.AddSingleton(access.Object);
                s.AddSingleton((queue ?? new Mock<IAIProcessingJobRepository>(MockBehavior.Strict)).Object);
                if (requirements != null) s.AddSingleton(requirements.Object);
            });
        }).CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", JwtTestHelper.GenerateToken(Guid.NewGuid()));
        return client;
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    public async Task OversizedJd_400_BeforeRepositoryAccess(string method)
    {
        var jobs = new Mock<IJobRepository>(MockBehavior.Strict); using var client = Client(jobs);
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/jobs" + (method == "PUT" ? "/" + Guid.NewGuid() : ""))
        { Content = JsonContent.Create(new { title = "Synthetic", description = new string('x', 20001) }) };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(request)).StatusCode);
        jobs.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExactJdBudget_PersistsCompleteText()
    {
        var jobs = new Mock<IJobRepository>(MockBehavior.Strict); var text = new string('x', 20000);
        jobs.Setup(j => j.AddAsync(It.Is<Job>(v => v.Description == text), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        using var client = Client(jobs);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/jobs", new { title = "Synthetic", description = text })).StatusCode);
        jobs.Verify(j => j.AddAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("too-many")]
    [InlineData("too-long")]
    [InlineData("null-element")]
    public async Task InvalidRequirementBody_CannotReachRequirementService(string shape)
    {
        var jobs = new Mock<IJobRepository>(MockBehavior.Strict);
        var requirements = new Mock<IJobRequirementService>(MockBehavior.Strict); using var client = Client(jobs, requirements: requirements);
        object?[] rows = shape == "null-element" ? new object?[] { null } : Enumerable.Range(0, shape == "too-many" ? 21 : 1)
            .Select(_ => (object?)new { category = "Skills", requirement = new string('x', shape == "too-long" ? 2001 : 2) }).ToArray();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/jobs/{Guid.NewGuid()}/requirements", new { baseVersion = 1, requirements = rows })).StatusCode);
        requirements.VerifyNoOtherCalls(); jobs.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SharedActorQuota_StopsQueueAndOtherAiRoutes_ButNotAnotherActor()
    {
        var jobs = new Mock<IJobRepository>(MockBehavior.Strict);
        jobs.Setup(j => j.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => new Job(id, "Synthetic") { Description = "Synthetic JD" });
        var queue = new Mock<IAIProcessingJobRepository>(MockBehavior.Strict);
        queue.Setup(q => q.EnqueueJobAnalysisAsync(It.IsAny<AIProcessingJob>(), "Synthetic JD", It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIProcessingJob j, string _, CancellationToken _) => j.Id);
        using var client = Client(jobs, queue);
        for (var i = 0; i < 5; i++)
        {
            using var accepted = await client.PostAsync($"/api/jobs/{Guid.NewGuid()}/analyze", null);
            Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
            using var receipt = System.Text.Json.JsonDocument.Parse(await accepted.Content.ReadAsStringAsync());
            Assert.Equal("Accepted", receipt.RootElement.GetProperty("status").GetString());
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsync($"/api/jobs/{Guid.NewGuid()}/analyze", null)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync($"/api/jobs/{Guid.NewGuid()}/screening-runs", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync($"/api/screening-runs/{Guid.NewGuid()}/candidates/{Guid.NewGuid()}/copilot/ask", new { question = "Synthetic?" })).StatusCode);
        queue.Verify(q => q.EnqueueJobAnalysisAsync(It.IsAny<AIProcessingJob>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(5));
        jobs.Verify(j => j.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Exactly(5));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", JwtTestHelper.GenerateToken(Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsync($"/api/jobs/{Guid.NewGuid()}/analyze", null)).StatusCode);
        queue.Verify(q => q.EnqueueJobAnalysisAsync(It.IsAny<AIProcessingJob>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(6));
    }
}

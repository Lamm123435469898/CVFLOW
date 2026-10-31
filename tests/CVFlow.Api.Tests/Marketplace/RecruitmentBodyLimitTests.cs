using System.Net;
using System.Net.Http.Headers;
using System.Text;
using CVFlow.Api.Controllers;
using CVFlow.Api.Marketplace;
using CVFlow.Api.Tests.Helpers;
using CVFlow.Application.Auth;
using CVFlow.Application.Jobs;
using CVFlow.Domain.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Marketplace;

// Real ephemeral loopback Kestrel size enforcement, synthetic auth; no database/provider.
public sealed class RecruitmentBodyLimitTests
{
    private sealed class ChunkedJson(string json) : HttpContent
    {
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            stream.WriteAsync(Encoding.UTF8.GetBytes(json)).AsTask();
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OversizedJson_DeniedBeforeJobWrite_WithValidRequestControl(bool chunked)
    {
        var actor = new Mock<IJobAccessAuthorizer>(MockBehavior.Strict);
        actor.Setup(a => a.RequireRecruitmentActor()).Returns(Guid.NewGuid());
        var jobs = new Mock<IJobRepository>(MockBehavior.Strict);
        jobs.Setup(j => j.AddAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        builder.Services.AddControllers().AddApplicationPart(typeof(JobsController).Assembly);
        builder.Services.AddSingleton(new JobService(jobs.Object, actor.Object));
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<TestAuthHandlerOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
        builder.Services.AddAuthorization(); builder.Services.AddRateLimiter(MarketplaceRateLimiting.Configure);
        await using var app = builder.Build();
        app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter(); app.MapControllers(); await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()) };
        var body = "{\"title\":\"Synthetic\",\"description\":\"Synthetic JD\",\"padding\":\"" + new string('x', RecruitmentInputLimits.MaxJsonBodyBytes) + "\"}";
        using HttpContent content = chunked ? new ChunkedJson(body) : new StringContent(body, Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        using var denied = await client.PostAsync("/api/jobs", content);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, denied.StatusCode);
        jobs.VerifyNoOtherCalls(); actor.VerifyNoOtherCalls();
        using var accepted = await client.PostAsync("/api/jobs", new StringContent("{\"title\":\"Synthetic\",\"description\":\"Synthetic JD\"}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        jobs.Verify(j => j.AddAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>()), Times.Once);
        actor.Verify(a => a.RequireRecruitmentActor(), Times.Once);
        await app.StopAsync();
    }
}

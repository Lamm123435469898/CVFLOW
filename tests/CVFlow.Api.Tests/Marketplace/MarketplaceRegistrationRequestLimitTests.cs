using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using CVFlow.Api.Controllers;
using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Marketplace;
using CVFlow.Application.Resumes;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Marketplace;

public sealed class MarketplaceRegistrationRequestLimitTests
{
    [Fact]
    public async Task CandidateRegistration_OversizedRequestIsRejectedBeforeRegistrationService()
    {
        var store = new Mock<IMarketplaceStore>(MockBehavior.Strict);
        var hasher = new Mock<IPasswordHasher>(MockBehavior.Strict);
        const string password = "synthetic-only-password-2026";
        hasher.Setup(h => h.HashPassword(password)).Returns("synthetic-only-unused-hash");
        store.Setup(s => s.RegisterCandidateAsync(It.Is<User>(u => u.Email == "candidate@example.invalid" && u.Role == UserRole.Candidate), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Services.AddControllers().AddApplicationPart(typeof(MarketplaceController).Assembly);
        builder.Services.AddSingleton<MarketplaceErrorFilter>();
        builder.Services.AddSingleton(new MarketplaceService(store.Object, Mock.Of<ICurrentUser>(), Mock.Of<IJobAccessAuthorizer>(), Mock.Of<IFileStorage>(),
            Array.Empty<IResumeTextExtractor>(), Mock.Of<IPrivateCvEvaluator>(), new MarketplaceOptions { Enabled = true }));
        builder.Services.AddSingleton(hasher.Object);

        await using var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features
            .Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        var body = "{\"email\":\"candidate@example.invalid\",\"password\":\"synthetic-only-password-2026\",\"padding\":\""
            + new string('x', 20 * 1024) + "\"}";

        using var response = await client.PostAsync("/api/auth/register-candidate",
            new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        store.VerifyNoOtherCalls(); hasher.VerifyNoOtherCalls();
        using var accepted = await client.PostAsync("/api/auth/register-candidate",
            new StringContent("{\"email\":\"candidate@example.invalid\",\"password\":\"" + password + "\"}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        hasher.Verify(h => h.HashPassword(password), Times.Once);
        store.Verify(s => s.RegisterCandidateAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Once);
        await app.StopAsync();
    }
}

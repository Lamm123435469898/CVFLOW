using CVFlow.Api.Tests.Helpers;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Api.Models.Interviews;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Controllers;

public class PublicInterviewsControllerTests : IClassFixture<SafeWebApplicationFactory>
{
    private readonly SafeWebApplicationFactory _factory;

    public PublicInterviewsControllerTests(SafeWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClient(Mock<IInterviewApplicationService> serviceMock)
    {
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=localhost;Database=dummy");
            builder.UseSetting("JwtSettings:Secret", "this-is-a-super-secret-key-that-is-at-least-32-chars");
            builder.UseSetting("JwtSettings:Issuer", "TestIssuer");
            builder.UseSetting("JwtSettings:Audience", "TestAudience");
            builder.UseSetting("JwtSettings:ExpirationMinutes", "60");

            builder.ConfigureServices(services =>
            {
                services.AddScoped(_ => serviceMock.Object);
            });
        }).CreateClient();
    }

    [Fact]
    public async Task GetAvailableSlots_MissingToken_ReturnsUnauthorized()
    {
        var mock = new Mock<IInterviewApplicationService>();
        var client = CreateClient(mock);
        
        var response = await client.GetAsync("/api/interviews/public/slots");
        
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task GetAvailableSlots_InvalidToken_ReturnsUnauthorized()
    {
        var mock = new Mock<IInterviewApplicationService>();
        var client = CreateClient(mock);

        mock.Setup(x => x.GetAvailableSlotsAsync("invalid", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ArgumentException("Invalid, tampered, or expired invitation token."));

        var response = await client.GetAsync("/api/interviews/public/slots?token=invalid");
        
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetAvailableSlots_WrongCandidate_ReturnsUnauthorized()
    {
        var mock = new Mock<IInterviewApplicationService>();
        var client = CreateClient(mock);

        mock.Setup(x => x.GetAvailableSlotsAsync("valid_token", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new UnauthorizedAccessException("Token does not match candidate."));

        var response = await client.GetAsync("/api/interviews/public/slots?token=valid_token");
        
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetAvailableSlots_ValidToken_ReturnsSlots()
    {
        var mock = new Mock<IInterviewApplicationService>();
        var client = CreateClient(mock);

        var slots = new List<InterviewSlot>
        {
            new InterviewSlot(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1))
        };

        mock.Setup(x => x.GetAvailableSlotsAsync("valid_token", It.IsAny<CancellationToken>()))
            .ReturnsAsync(slots);

        var response = await client.GetAsync("/api/interviews/public/slots?token=valid_token");
        
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var content = await response.Content.ReadFromJsonAsync<List<SlotDto>>();
        Assert.NotNull(content);
        Assert.Single(content);
        Assert.Equal(slots[0].Id, content[0].Id);
    }

    [Fact]
    public async Task PostAvailableSlots_ReadsBearerTokenFromBody()
    {
        var mock = new Mock<IInterviewApplicationService>();
        var client = CreateClient(mock);
        mock.Setup(x => x.GetAvailableSlotsAsync("valid_token", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<InterviewSlot>());

        var response = await client.PostAsJsonAsync("/api/interviews/public/slots", new InterviewSlotsRequest { Token = "valid_token" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        mock.Verify(x => x.GetAvailableSlotsAsync("valid_token", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SelectSlot_ValidTokenAndSlot_ReturnsOk()
    {
        var mock = new Mock<IInterviewApplicationService>();
        var client = CreateClient(mock);

        var request = new SelectSlotRequest
        {
            Token = "valid_token",
            SlotId = Guid.NewGuid(),
            ExpectedVersion = 1
        };

        mock.Setup(x => x.SelectSlotAtomicAsync(request.Token, request.SlotId, request.ExpectedVersion, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var response = await client.PostAsJsonAsync("/api/interviews/public/select-slot", request);
        
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task SelectSlot_ConcurrencyConflict_ReturnsConflict()
    {
        var mock = new Mock<IInterviewApplicationService>();
        var client = CreateClient(mock);

        var request = new SelectSlotRequest
        {
            Token = "valid_token",
            SlotId = Guid.NewGuid(),
            ExpectedVersion = 1
        };

        mock.Setup(x => x.SelectSlotAtomicAsync(request.Token, request.SlotId, request.ExpectedVersion, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ConcurrencyConflictException("The slot is no longer available."));

        var response = await client.PostAsJsonAsync("/api/interviews/public/select-slot", request);
        
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}

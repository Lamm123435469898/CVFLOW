using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Api.Models.Interviews;
using CVFlow.Api.Tests.Helpers;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Controllers;

public class InterviewsControllerTests : IClassFixture<SafeWebApplicationFactory>
{
    private readonly SafeWebApplicationFactory _factory;

    public InterviewsControllerTests(SafeWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClientWithTestAuth(
        Mock<IInterviewApplicationService> serviceMock,
        Guid userId,
        string role = "Recruiter")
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
                services.AddScoped(_ => serviceMock.Object);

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

    private HttpClient CreateUnauthenticatedClient()
    {
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=localhost;Database=dummy");
            builder.UseSetting("JwtSettings:Secret", JwtTestHelper.TestSecret);
            builder.UseSetting("JwtSettings:Issuer", JwtTestHelper.TestIssuer);
            builder.UseSetting("JwtSettings:Audience", JwtTestHelper.TestAudience);
            builder.UseSetting("JwtSettings:ExpirationMinutes", "60");
        }).CreateClient();
    }

    [Fact]
    public async Task CreateInterview_Anonymous_ReturnsUnauthorized()
    {
        var client = CreateUnauthenticatedClient();
        var response = await client.PostAsJsonAsync("/api/interviews", new CreateInterviewRequest());
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateInterview_CandidateRole_ReturnsForbidden()
    {
        var mock = new Mock<IInterviewApplicationService>();
        var client = CreateClientWithTestAuth(mock, Guid.NewGuid(), "Candidate");
        var response = await client.PostAsJsonAsync("/api/interviews", new CreateInterviewRequest());
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateInterview_ValidRequest_ReturnsCreated()
    {
        var mock = new Mock<IInterviewApplicationService>();
        var actorId = Guid.NewGuid();
        var client = CreateClientWithTestAuth(mock, actorId);

        var request = new CreateInterviewRequest
        {
            CandidateId = Guid.NewGuid(),
            JobId = Guid.NewGuid(),
            ProposedSlots = new List<ProposedSlotDto>
            {
                new() { StartTime = DateTimeOffset.UtcNow, EndTime = DateTimeOffset.UtcNow.AddHours(1) }
            }
        };

        var interviewId = Guid.NewGuid();
        var interview = new Interview(interviewId, request.CandidateId, request.JobId, actorId);
        var slots = new List<InterviewSlot> { new InterviewSlot(Guid.NewGuid(), interviewId, request.ProposedSlots[0].StartTime, request.ProposedSlots[0].EndTime) };

        mock.Setup(x => x.CreateInterviewAsync(request.JobId, request.CandidateId, It.IsAny<List<ProposedSlotDto>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((interview, slots));

        var response = await client.PostAsJsonAsync("/api/interviews", request);
        
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var content = await response.Content.ReadFromJsonAsync<CreateInterviewResponse>();
        Assert.NotNull(content);
        Assert.Equal(interviewId, content.InterviewId);
        Assert.Single(content.ProposedSlots);
        
        // The service contract has no caller-supplied actor parameter; attribution is resolved there.
        mock.Verify(x => x.CreateInterviewAsync(request.JobId, request.CandidateId, It.IsAny<List<ProposedSlotDto>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateInterview_NotShortlisted_ReturnsUnprocessableEntity()
    {
        var mock = new Mock<IInterviewApplicationService>();
        var client = CreateClientWithTestAuth(mock, Guid.NewGuid());

        var request = new CreateInterviewRequest
        {
            CandidateId = Guid.NewGuid(),
            JobId = Guid.NewGuid(),
            ProposedSlots = new List<ProposedSlotDto> { new() }
        };

        mock.Setup(x => x.CreateInterviewAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<List<ProposedSlotDto>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Candidate must be Shortlisted to schedule an interview."));

        var response = await client.PostAsJsonAsync("/api/interviews", request);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task ApproveInterview_ValidRequest_ReturnsOk()
    {
        var mock = new Mock<IInterviewApplicationService>();
        var client = CreateClientWithTestAuth(mock, Guid.NewGuid());
        var interviewId = Guid.NewGuid();

        mock.Setup(x => x.ApproveInterviewAsync(interviewId, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var response = await client.PostAsync($"/api/interviews/{interviewId}/approve", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        
        mock.Verify(x => x.ApproveInterviewAsync(interviewId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ApproveInterview_NotFound_ReturnsNotFound()
    {
        var mock = new Mock<IInterviewApplicationService>();
        var client = CreateClientWithTestAuth(mock, Guid.NewGuid());
        var interviewId = Guid.NewGuid();

        mock.Setup(x => x.ApproveInterviewAsync(interviewId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException($"Interview {interviewId} not found."));

        var response = await client.PostAsync($"/api/interviews/{interviewId}/approve", null);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Api.Controllers;
using CVFlow.Api.Models.Screening;
using CVFlow.Application.Screening;
using CVFlow.Application.Screening.Models;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Controllers;

public class JobsControllerScreeningTests
{
    private readonly Mock<IStartScreeningService> _mockScreeningService;
    private readonly JobsController _controller;

    public JobsControllerScreeningTests()
    {
        _mockScreeningService = new Mock<IStartScreeningService>();
        _controller = new JobsController(null!);
    }

    [Fact]
    public async Task StartScreeningRun_ValidRequest_Returns202Accepted()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var request = new StartScreeningRequest { CandidateIds = new List<Guid> { Guid.NewGuid() } };
        var screeningRunId = Guid.NewGuid();

        _mockScreeningService
            .Setup(s => s.StartScreeningAsync(jobId, request.CandidateIds, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StartScreeningResult { ScreeningRunId = screeningRunId, Status = "Pending" });

        // Act
        var result = await _controller.StartScreeningRun(jobId, request, _mockScreeningService.Object, CancellationToken.None);

        // Assert
        var objectResult = Assert.IsType<AcceptedResult>(result.Result);
        var response = Assert.IsType<StartScreeningResponse>(objectResult.Value);
        Assert.Equal(screeningRunId, response.ScreeningRunId);
        Assert.Equal("Pending", response.Status);
    }

    [Fact]
    public async Task StartScreeningRun_NullCandidateIds_PassesNullToService()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var request = new StartScreeningRequest { CandidateIds = null };
        var screeningRunId = Guid.NewGuid();

        _mockScreeningService
            .Setup(s => s.StartScreeningAsync(jobId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StartScreeningResult { ScreeningRunId = screeningRunId, Status = "Pending" });

        // Act
        var result = await _controller.StartScreeningRun(jobId, request, _mockScreeningService.Object, CancellationToken.None);

        // Assert
        var objectResult = Assert.IsType<AcceptedResult>(result.Result);
        var response = Assert.IsType<StartScreeningResponse>(objectResult.Value);
        Assert.Equal(screeningRunId, response.ScreeningRunId);
    }

    [Fact]
    public async Task StartScreeningRun_JobNotFound_Returns404()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var request = new StartScreeningRequest { CandidateIds = new List<Guid> { Guid.NewGuid() } };

        _mockScreeningService
            .Setup(s => s.StartScreeningAsync(jobId, request.CandidateIds, It.IsAny<CancellationToken>()))
            .ReturnsAsync((StartScreeningResult?)null);

        // Act
        var result = await _controller.StartScreeningRun(jobId, request, _mockScreeningService.Object, CancellationToken.None);

        // Assert
        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task StartScreeningRun_InvalidRequest_Returns400()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var request = new StartScreeningRequest { CandidateIds = new List<Guid>() }; // Empty list

        _mockScreeningService
            .Setup(s => s.StartScreeningAsync(jobId, request.CandidateIds, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ArgumentException("CandidateIds array cannot be empty."));

        // Act
        var result = await _controller.StartScreeningRun(jobId, request, _mockScreeningService.Object, CancellationToken.None);

        // Assert
        var objectResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Contains("CandidateIds array cannot be empty.", objectResult.Value?.ToString() ?? "");
    }
    
    [Fact]
    public async Task StartScreeningRun_InvalidState_Returns400()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var request = new StartScreeningRequest { CandidateIds = null };

        _mockScreeningService
            .Setup(s => s.StartScreeningAsync(jobId, request.CandidateIds, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("The latest requirement version is not confirmed."));

        // Act
        var result = await _controller.StartScreeningRun(jobId, request, _mockScreeningService.Object, CancellationToken.None);

        // Assert
        var objectResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Contains("The latest requirement version is not confirmed.", objectResult.Value?.ToString() ?? "");
    }
}

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Api.Controllers;
using CVFlow.Api.Models.Requirements;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Jobs;
using CVFlow.Application.Jobs.Requirements;
using CVFlow.Application.Jobs.Requirements.Models;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Controllers;

public class JobsControllerRequirementTests
{
    private readonly Mock<IJobRepository> _mockJobRepo;
    private readonly Mock<IJobRequirementService> _mockReqService;
    private readonly JobsController _controller;

    public JobsControllerRequirementTests()
    {
        _mockJobRepo = new Mock<IJobRepository>();
        var jobService = new JobService(_mockJobRepo.Object, Mock.Of<CVFlow.Application.Auth.IJobAccessAuthorizer>());
        _mockReqService = new Mock<IJobRequirementService>();
        _controller = new JobsController(jobService);
    }

    [Fact]
    public async Task GetRequirements_ReturnsNotFound_WhenServiceReturnsNull()
    {
        var jobId = Guid.NewGuid();
        _mockReqService.Setup(s => s.GetLatestRequirementsAsync(jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((JobRequirementSetDto?)null);

        var result = await _controller.GetRequirements(jobId, _mockReqService.Object, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task EditRequirements_ReturnsConflict_OnConcurrencyException()
    {
        var jobId = Guid.NewGuid();
        var request = new EditJobRequirementsRequest
        {
            BaseVersion = 1,
            Requirements = new List<EditJobRequirementItem>()
        };

        _mockReqService.Setup(s => s.SaveEditedVersionAsync(jobId, 1, It.IsAny<IReadOnlyList<EditJobRequirementInput>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ConcurrencyConflictException("Conflict"));

        var result = await _controller.EditRequirements(jobId, request, _mockReqService.Object, CancellationToken.None);

        var conflictResult = Assert.IsType<ConflictObjectResult>(result.Result);
        Assert.NotNull(conflictResult.Value);
    }
}

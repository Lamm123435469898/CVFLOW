using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Api.Controllers;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Screening.Models;
using CVFlow.Domain.Enums;
using CVFlow.Api.Models.Copilot;
using CVFlow.Application.AI.Exceptions;
using CVFlow.Application.Copilot.Models;
using CVFlow.Application.Copilot.Services;
using CVFlow.Application.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Controllers;

public class ScreeningRunsControllerTests
{
    private readonly Mock<IRecruiterReviewQueryService> _mockQueryService;
    private readonly ScreeningRunsController _controller;

    public ScreeningRunsControllerTests()
    {
        _mockQueryService = new Mock<IRecruiterReviewQueryService>();
        _controller = new ScreeningRunsController(_mockQueryService.Object);
    }

    [Fact]
    public async Task GetResults_RunExists_ReturnsOkWithList()
    {
        var runId = Guid.NewGuid();
        var list = new List<ScreeningResultListItemDto>
        {
            new ScreeningResultListItemDto(runId, Guid.NewGuid(), 1, Guid.NewGuid(), Guid.NewGuid(), "Cand 1", "e@e.com", HardFilterStatus.Pass, 90, 1)
        };

        _mockQueryService.Setup(s => s.GetScreeningResultsAsync(runId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(list);

        var response = await _controller.GetResults(runId, CancellationToken.None);
        var okResult = Assert.IsType<OkObjectResult>(response.Result);
        var returnValue = Assert.IsAssignableFrom<IReadOnlyList<ScreeningResultListItemDto>>(okResult.Value);
        Assert.Single(returnValue);
    }

    [Fact]
    public async Task GetResults_RunNotFound_ReturnsNotFound()
    {
        var runId = Guid.NewGuid();

        _mockQueryService.Setup(s => s.GetScreeningResultsAsync(runId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<ScreeningResultListItemDto>?)null);

        var response = await _controller.GetResults(runId, CancellationToken.None);
        Assert.IsType<NotFoundResult>(response.Result);
    }

    [Fact]
    public async Task GetResultDetail_ResultExists_ReturnsOk()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();

        var detail = new ScreeningResultDetailDto(
            runId, Guid.NewGuid(), 1, candId, Guid.NewGuid(), "Cand 1", "e@e.com", HardFilterStatus.Pass, 90, 1, new List<RequirementReviewDto>()
        );

        _mockQueryService.Setup(s => s.GetScreeningResultDetailAsync(runId, candId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(detail);

        var response = await _controller.GetResultDetail(runId, candId, CancellationToken.None);
        var okResult = Assert.IsType<OkObjectResult>(response.Result);
        var returnValue = Assert.IsAssignableFrom<ScreeningResultDetailDto>(okResult.Value);
        Assert.Equal(candId, returnValue.CandidateId);
    }

    [Fact]
    public async Task GetResultDetail_ResultNotFound_ReturnsNotFound()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();

        _mockQueryService.Setup(s => s.GetScreeningResultDetailAsync(runId, candId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScreeningResultDetailDto?)null);

        var response = await _controller.GetResultDetail(runId, candId, CancellationToken.None);
        Assert.IsType<NotFoundResult>(response.Result);
    }

    [Fact]
    public async Task AskCopilot_EmptyRunId_ReturnsBadRequest()
    {
        var mockCopilot = new Mock<IRecruiterCopilotService>();
        var controller = new ScreeningRunsController(_mockQueryService.Object, mockCopilot.Object);

        var response = await controller.AskCopilot(Guid.Empty, Guid.NewGuid(), new AskCopilotRequest(), CancellationToken.None);
        var badRequest = Assert.IsType<BadRequestObjectResult>(response.Result);
        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task AskCopilot_EmptyCandidateId_ReturnsBadRequest()
    {
        var mockCopilot = new Mock<IRecruiterCopilotService>();
        var controller = new ScreeningRunsController(_mockQueryService.Object, mockCopilot.Object);

        var response = await controller.AskCopilot(Guid.NewGuid(), Guid.Empty, new AskCopilotRequest(), CancellationToken.None);
        var badRequest = Assert.IsType<BadRequestObjectResult>(response.Result);
        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task AskCopilot_QuestionOver1000Chars_ReturnsBadRequest()
    {
        var mockCopilot = new Mock<IRecruiterCopilotService>();
        var controller = new ScreeningRunsController(_mockQueryService.Object, mockCopilot.Object);

        var request = new AskCopilotRequest { Question = new string('x', 1001) };
        var response = await controller.AskCopilot(Guid.NewGuid(), Guid.NewGuid(), request, CancellationToken.None);
        var badRequest = Assert.IsType<BadRequestObjectResult>(response.Result);
        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task AskCopilot_ValidRequest_ReturnsOkWithCopilotResponse()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var mockCopilot = new Mock<IRecruiterCopilotService>();
        var expectedResult = new CopilotAnalysisResult(
            "Answer text",
            new[] { "Strength 1" },
            new[] { "Gap 1" },
            new[] { new CopilotCitationDto(Guid.NewGuid(), "Quote", "Source") },
            new[] { "Question 1" },
            "Standard"
        );

        mockCopilot.Setup(s => s.AskAsync(runId, candId, "Test question", It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResult);

        var controller = new ScreeningRunsController(_mockQueryService.Object, mockCopilot.Object);
        var response = await controller.AskCopilot(runId, candId, new AskCopilotRequest { Question = "Test question" }, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(response.Result);
        var value = Assert.IsType<CopilotResponse>(okResult.Value);
        Assert.Equal(runId, value.RunId);
        Assert.Equal(candId, value.CandidateId);
        Assert.Equal("Answer text", value.Answer);
        Assert.Equal("Standard", value.ContextCoverage);
        Assert.Single(value.Strengths);
        Assert.Single(value.Gaps);
        Assert.Single(value.Citations);
        Assert.Single(value.SuggestedInterviewQuestions);
    }

    [Fact]
    public async Task AskCopilot_KeyNotFoundException_ReturnsNotFound()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var mockCopilot = new Mock<IRecruiterCopilotService>();
        mockCopilot.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException("Run not found"));

        var controller = new ScreeningRunsController(_mockQueryService.Object, mockCopilot.Object);
        var response = await controller.AskCopilot(runId, candId, new AskCopilotRequest(), CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(response.Result);
    }

    [Fact]
    public async Task AskCopilot_CopilotContextValidationException_ReturnsConflict()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var mockCopilot = new Mock<IRecruiterCopilotService>();
        mockCopilot.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CopilotContextValidationException("Run is not Completed"));

        var controller = new ScreeningRunsController(_mockQueryService.Object, mockCopilot.Object);
        var response = await controller.AskCopilot(runId, candId, new AskCopilotRequest(), CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(response.Result);
    }

    [Fact]
    public async Task AskCopilot_AIConfigurationException_Returns503()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var mockCopilot = new Mock<IRecruiterCopilotService>();
        mockCopilot.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AIConfigurationException("Missing model"));

        var controller = new ScreeningRunsController(_mockQueryService.Object, mockCopilot.Object);
        var response = await controller.AskCopilot(runId, candId, new AskCopilotRequest(), CancellationToken.None);

        var statusResult = Assert.IsType<ObjectResult>(response.Result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, statusResult.StatusCode);
    }

    [Fact]
    public async Task AskCopilot_AIEngineTimeout_Returns504()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var mockCopilot = new Mock<IRecruiterCopilotService>();
        mockCopilot.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AIEngineException("Request timed out.", isTransient: true));

        var controller = new ScreeningRunsController(_mockQueryService.Object, mockCopilot.Object);
        var response = await controller.AskCopilot(runId, candId, new AskCopilotRequest(), CancellationToken.None);

        var statusResult = Assert.IsType<ObjectResult>(response.Result);
        Assert.Equal(StatusCodes.Status504GatewayTimeout, statusResult.StatusCode);
    }

    [Fact]
    public async Task AskCopilot_AIEngineRateLimit_Returns503()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var mockCopilot = new Mock<IRecruiterCopilotService>();
        mockCopilot.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AIEngineException("Gemini API rate limit exceeded (429).", isTransient: true));

        var controller = new ScreeningRunsController(_mockQueryService.Object, mockCopilot.Object);
        var response = await controller.AskCopilot(runId, candId, new AskCopilotRequest(), CancellationToken.None);

        var statusResult = Assert.IsType<ObjectResult>(response.Result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, statusResult.StatusCode);
    }

    [Fact]
    public async Task AskCopilot_FormatException_Returns502()
    {
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var mockCopilot = new Mock<IRecruiterCopilotService>();
        mockCopilot.Setup(s => s.AskAsync(runId, candId, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new FormatException("Unparseable JSON"));

        var controller = new ScreeningRunsController(_mockQueryService.Object, mockCopilot.Object);
        var response = await controller.AskCopilot(runId, candId, new AskCopilotRequest(), CancellationToken.None);

        var statusResult = Assert.IsType<ObjectResult>(response.Result);
        Assert.Equal(StatusCodes.Status502BadGateway, statusResult.StatusCode);
    }
}

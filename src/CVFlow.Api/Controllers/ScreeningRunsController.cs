using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using CVFlow.Api.Models.Copilot;
using CVFlow.Application.AI.Exceptions;
using CVFlow.Application.Copilot.Services;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Screening.Models;

namespace CVFlow.Api.Controllers;

[ApiController]
[Route("api/screening-runs")]
[Authorize(Roles = "Recruiter,Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ScreeningRunsController : ControllerBase
{
    private readonly IRecruiterReviewQueryService _queryService;
    private readonly IRecruiterCopilotService? _copilotService;
    private readonly ILogger<ScreeningRunsController>? _logger;

    [ActivatorUtilitiesConstructor]
    public ScreeningRunsController(
        IRecruiterReviewQueryService queryService,
        IRecruiterCopilotService copilotService,
        ILogger<ScreeningRunsController>? logger = null)
    {
        _queryService = queryService ?? throw new ArgumentNullException(nameof(queryService));
        _copilotService = copilotService ?? throw new ArgumentNullException(nameof(copilotService));
        _logger = logger;
    }

    public ScreeningRunsController(IRecruiterReviewQueryService queryService)
    {
        _queryService = queryService ?? throw new ArgumentNullException(nameof(queryService));
        _copilotService = null;
        _logger = null;
    }

    [HttpGet("{runId:guid}/results")]
    public async Task<ActionResult<IReadOnlyList<ScreeningResultListItemDto>>> GetResults(
        Guid runId,
        CancellationToken cancellationToken)
    {
        var results = await _queryService.GetScreeningResultsAsync(runId, cancellationToken);
        
        if (results == null)
        {
            return NotFound();
        }

        return Ok(results);
    }

    [HttpGet("{runId:guid}/results/{candidateId:guid}")]
    public async Task<ActionResult<ScreeningResultDetailDto>> GetResultDetail(
        Guid runId,
        Guid candidateId,
        CancellationToken cancellationToken)
    {
        var result = await _queryService.GetScreeningResultDetailAsync(runId, candidateId, cancellationToken);
        
        if (result == null)
        {
            return NotFound();
        }

        return Ok(result);
    }

    /// <summary>
    /// Evaluates a question regarding a screened candidate using Recruiter Copilot.
    /// Strictly consultative: read-only, fail-closed citation verification, role-authorized.
    /// </summary>
    [HttpPost("{runId:guid}/candidates/{candidateId:guid}/copilot/ask")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("recruiter-ai")]
    [RequestSizeLimit(16 * 1024)]
    [ProducesResponseType(typeof(CopilotResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType(StatusCodes.Status504GatewayTimeout)]
    public async Task<ActionResult<CopilotResponse>> AskCopilot(
        Guid runId,
        Guid candidateId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] AskCopilotRequest? request,
        CancellationToken cancellationToken)
    {
        if (runId == Guid.Empty || candidateId == Guid.Empty)
        {
            return BadRequest(new { error = "RunId and CandidateId must be valid non-empty GUIDs." });
        }

        if (request?.Question != null && request.Question.Length > 1000)
        {
            return BadRequest(new { error = "Question exceeds maximum length of 1000 characters." });
        }

        if (_copilotService == null)
        {
            _logger?.LogError("IRecruiterCopilotService is not configured.");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "An internal server error occurred." });
        }

        try
        {
            var result = await _copilotService.AskAsync(
                runId,
                candidateId,
                request?.Question,
                cancellationToken);

            var response = new CopilotResponse
            {
                RunId = runId,
                CandidateId = candidateId,
                Answer = result.Answer,
                Strengths = result.Strengths,
                Gaps = result.Gaps,
                Citations = result.Citations,
                SuggestedInterviewQuestions = result.SuggestedInterviewQuestions,
                ContextCoverage = result.ContextCoverage
            };

            return Ok(response);
        }
        catch (ArgumentException)
        {
            _logger?.LogWarning("Invalid request for copilot ask.");
            return BadRequest(new { error = "Invalid Copilot request." });
        }
        catch (KeyNotFoundException)
        {
            _logger?.LogInformation("ScreeningRun {RunId} or Candidate {CandidateId} not found.", runId, candidateId);
            return NotFound(new { error = "Requested Copilot context was not found." });
        }
        catch (CopilotContextValidationException)
        {
            _logger?.LogWarning("Copilot context validation failed for Run {RunId}, Candidate {CandidateId}.", runId, candidateId);
            return Conflict(new { error = "Copilot context is not ready for this request." });
        }
        catch (AIConfigurationException)
        {
            _logger?.LogError("AI service configuration missing or invalid.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "AI service configuration is missing or invalid." });
        }
        catch (AIRequestBudgetException)
        {
            _logger?.LogWarning("Copilot provider budget denied or unconfirmed; no automatic retry.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Further AI calls were blocked by the request budget; processing is incomplete. Do not retry automatically." });
        }
        catch (AIEngineException ex)
        {
            _logger?.LogError("AI engine error during copilot generation.");

            if (ex.Message.Contains("timed out", StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status504GatewayTimeout, new { error = "AI provider request timed out." });
            }

            if (ex.Message.Contains("429", StringComparison.OrdinalIgnoreCase) ||
                ex.Message.Contains("rate limit", StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "AI provider rate limit exceeded. Please retry later." });
            }

            if (ex.Message.Contains("server error", StringComparison.OrdinalIgnoreCase) ||
                ex.Message.Contains("Failed to communicate", StringComparison.OrdinalIgnoreCase) ||
                ex.IsTransient)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "AI provider is currently unavailable. Please retry later." });
            }

            return StatusCode(StatusCodes.Status502BadGateway, new { error = "AI provider returned an invalid response." });
        }
        catch (FormatException)
        {
            _logger?.LogError("Invalid response schema received from AI provider.");
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "AI provider returned an unparseable response." });
        }
    }
}

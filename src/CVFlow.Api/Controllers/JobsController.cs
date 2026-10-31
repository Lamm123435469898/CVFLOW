using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CVFlow.Api.Models;
using CVFlow.Application.Jobs;
using CVFlow.Application.Jobs.Models;
using CVFlow.Domain.Enums;

using CVFlow.Application.Jobs.Requirements;
using CVFlow.Api.Models.Requirements;
using CVFlow.Application.Jobs.Requirements.Models;
using CVFlow.Application.Exceptions;
using CVFlow.Api.Models.Screening;
using Microsoft.AspNetCore.RateLimiting;

namespace CVFlow.Api.Controllers;

[ApiController]
[Route("api/jobs")]
[Authorize(Roles = "Recruiter,Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(RecruitmentInputLimits.MaxJsonBodyBytes)]
public class JobsController : ControllerBase
{
    private readonly JobService _jobService;

    public JobsController(JobService jobService)
    {
        _jobService = jobService;
    }

    [HttpPost]
    public async Task<ActionResult<JobResponse>> Create(
        [FromBody] CreateJobRequest request, 
        CancellationToken cancellationToken)
    {
        var input = new CreateJobInput(request.Title, request.Department, request.Description);
        var result = await _jobService.CreateJobAsync(input, cancellationToken);
        var response = MapToResponse(result);

        return CreatedAtAction(nameof(Get), new { id = result.Id }, response);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<JobResponse>> Get(
        Guid id, 
        CancellationToken cancellationToken)
    {
        var result = await _jobService.GetJobAsync(id, cancellationToken);
        if (result == null) return NotFound();

        return Ok(MapToResponse(result));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<JobResponse>> Update(
        Guid id, 
        [FromBody] UpdateJobRequest request, 
        CancellationToken cancellationToken)
    {
        var input = new UpdateJobInput(request.Title, request.Department, request.Description);
        var result = await _jobService.UpdateJobAsync(id, input, cancellationToken);
        
        if (result == null) return NotFound();

        return Ok(MapToResponse(result));
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<JobResponse>> ChangeStatus(
        Guid id, 
        [FromBody] ChangeJobStatusRequest request, 
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Status))
        {
            return BadRequest(new { Error = "Invalid JobStatus." });
        }

        if (int.TryParse(request.Status, out _))
        {
            return BadRequest(new { Error = "Numeric status values are not allowed." });
        }

        if (!Enum.TryParse<JobStatus>(request.Status, ignoreCase: true, out var parsedStatus) ||
            !Enum.IsDefined(typeof(JobStatus), parsedStatus))
        {
            return BadRequest(new { Error = "Invalid JobStatus." });
        }

        var result = await _jobService.ChangeJobStatusAsync(id, parsedStatus, cancellationToken);
        
        if (result == null) return NotFound();

        return Ok(MapToResponse(result));
    }

    [HttpPost("{id:guid}/analyze")]
    [EnableRateLimiting("recruiter-ai")]
    public async Task<ActionResult> Analyze(
        Guid id,
        [FromServices] CVFlow.Application.Jobs.Analysis.AnalyzeJobDescriptionService analyzeService,
        CancellationToken cancellationToken)
    {
        try
        {
            var processingJobId = await analyzeService.AnalyzeJobDescriptionAsync(id, cancellationToken);
            if (processingJobId == null) return NotFound();

            // A reused receipt may already be Processing. This is an acknowledgement,
            // not a fabricated observation of the worker's current state.
            return Accepted(new { processingJobId = processingJobId, status = "Accepted" });
        }
        catch (ConcurrencyConflictException ex)
        {
            return Conflict(new { Error = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("{id:guid}/requirements")]
    public async Task<ActionResult<JobRequirementSetDto>> GetRequirements(
        Guid id,
        [FromServices] IJobRequirementService requirementService,
        CancellationToken cancellationToken)
    {
        var result = await requirementService.GetLatestRequirementsAsync(id, cancellationToken);
        if (result == null) return NotFound();

        return Ok(result);
    }

    [HttpPut("{id:guid}/requirements")]
    public async Task<ActionResult<JobRequirementSetDto>> EditRequirements(
        Guid id,
        [FromBody] EditJobRequirementsRequest request,
        [FromServices] IJobRequirementService requirementService,
        CancellationToken cancellationToken)
    {
        try
        {
            if (request.Requirements?.Any(r => r == null) == true)
                throw new RecruitmentInputException("Tiêu chí không được để trống.");
            var inputs = request.Requirements?.Select(r => new EditJobRequirementInput
            {
                Category = r.Category,
                Requirement = r.Requirement,
                IsHardRequirement = r.IsHardRequirement,
                EvaluationRule = r.EvaluationRule
            }).ToList() ?? new List<EditJobRequirementInput>();

            var result = await requirementService.SaveEditedVersionAsync(id, request.BaseVersion, inputs, cancellationToken);
            if (result == null) return NotFound();

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
        catch (ConcurrencyConflictException ex)
        {
            return Conflict(new { Error = ex.Message });
        }
    }

    [HttpPost("{id:guid}/requirements/confirm")]
    public async Task<ActionResult<JobRequirementSetDto>> ConfirmRequirements(
        Guid id,
        [FromBody] ConfirmJobRequirementsRequest request,
        [FromServices] IJobRequirementService requirementService,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await requirementService.ConfirmVersionAsync(id, request.BaseVersion, cancellationToken);
            if (result == null) return NotFound();

            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
        catch (ConcurrencyConflictException ex)
        {
            return Conflict(new { Error = ex.Message });
        }
    }


    [HttpPost("{id:guid}/screening-runs")]
    [EnableRateLimiting("recruiter-ai")]
    public async Task<ActionResult<StartScreeningResponse>> StartScreeningRun(
        Guid id,
        [FromBody] StartScreeningRequest request,
        [FromServices] CVFlow.Application.Screening.IStartScreeningService screeningService,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await screeningService.StartScreeningAsync(id, request.CandidateIds, cancellationToken);
            if (result == null) return NotFound();
            
            return Accepted(new StartScreeningResponse
            {
                ScreeningRunId = result.ScreeningRunId,
                Status = result.Status
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    private static JobResponse MapToResponse(JobResult result)
    {
        return new JobResponse
        {
            Id = result.Id,
            Title = result.Title,
            Department = result.Department,
            Description = result.Description,
            Status = result.Status.ToString()
        };
    }
}

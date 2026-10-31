using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Api.Models.Interviews;
using CVFlow.Application.Auth;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace CVFlow.Api.Controllers;

[ApiController]
[Route("api/interviews")]
[Authorize(Roles = "Recruiter,Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class InterviewsController : ControllerBase
{
    private readonly IInterviewApplicationService _interviewService;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<InterviewsController> _logger;

    public InterviewsController(
        IInterviewApplicationService interviewService,
        ICurrentUser currentUser,
        ILogger<InterviewsController> logger)
    {
        _interviewService = interviewService;
        _currentUser = currentUser;
        _logger = logger;
    }

    [HttpPost]
    public async Task<ActionResult<CreateInterviewResponse>> CreateInterview(
        [FromBody] CreateInterviewRequest request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId == Guid.Empty)
        {
            return Unauthorized();
        }

        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var (interview, slots) = await _interviewService.CreateInterviewAsync(
                request.JobId,
                request.CandidateId,
                request.ProposedSlots,
                cancellationToken);

            var response = new CreateInterviewResponse
            {
                InterviewId = interview.Id,
                CandidateId = interview.CandidateId,
                JobId = interview.JobId,
                Status = interview.Status.ToString(),
                ApprovalStatus = interview.ApprovalStatus.ToString(),
                ProposedSlots = slots.Select(s => new SlotDto
                {
                    Id = s.Id,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    Status = s.Status.ToString(),
                    Version = s.Version
                }).ToList()
            };

            return Created($"/api/interviews/{interview.Id}", response);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            if (ex.Message.Contains("Shortlisted"))
            {
                return UnprocessableEntity(new { error = ex.Message });
            }
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPost("{interviewId:guid}/approve")]
    public async Task<IActionResult> ApproveInterview(
        Guid interviewId,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId == Guid.Empty)
        {
            return Unauthorized();
        }

        try
        {
            await _interviewService.ApproveInterviewAsync(interviewId, cancellationToken);
            return Ok(new { message = "Interview approved and queued for automation." });
        }
        catch (InvalidOperationException ex)
        {
            if (ex.Message.Contains("not found"))
            {
                return NotFound(new { error = ex.Message });
            }
            return Conflict(new { error = ex.Message });
        }
    }
}

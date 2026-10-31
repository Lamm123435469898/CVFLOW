using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Api.Models.Interviews;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CVFlow.Api.Controllers;

[ApiController]
[Route("api/interviews/public")]
[Authorize]
[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PublicInterviewsController : ControllerBase
{
    private readonly IInterviewApplicationService _interviewService;

    public PublicInterviewsController(IInterviewApplicationService interviewService)
    {
        _interviewService = interviewService;
    }

    [HttpGet("slots")]
    public async Task<ActionResult<List<SlotDto>>> GetAvailableSlots(
        [FromQuery] string? token,
        CancellationToken cancellationToken)
        => await GetAvailableSlotsCore(token, cancellationToken);

    // Invitation tokens are bearer credentials. This body-based read avoids placing them in URL/query logs.
    [HttpPost("slots")]
    public async Task<ActionResult<List<SlotDto>>> GetAvailableSlotsFromBody(
        [FromBody] InterviewSlotsRequest request,
        CancellationToken cancellationToken)
        => await GetAvailableSlotsCore(request?.Token, cancellationToken);

    private async Task<ActionResult<List<SlotDto>>> GetAvailableSlotsCore(
        string? token,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return Unauthorized(new { error = "Token is missing." });
        }

        try
        {
            var slots = await _interviewService.GetAvailableSlotsAsync(token, cancellationToken);
            
            var response = slots.Select(s => new SlotDto
            {
                Id = s.Id,
                StartTime = s.StartTime,
                EndTime = s.EndTime,
                Status = s.Status.ToString(),
                Version = s.Version
            }).ToList();

            return Ok(response);
        }
        catch (ArgumentException ex) // Invalid token
        {
            return Unauthorized(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex) // Token mismatch
        {
            return Unauthorized(new { error = ex.Message });
        }
        catch (InvalidOperationException ex) // Business rule validation (Draft, Cancelled, etc.)
        {
            if (ex.Message.Contains("not found"))
            {
                return NotFound(new { error = ex.Message });
            }
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPost("select-slot")]
    public async Task<ActionResult<SelectSlotResponse>> SelectSlot(
        [FromBody] SelectSlotRequest request,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            await _interviewService.SelectSlotAtomicAsync(
                request.Token,
                request.SlotId,
                request.ExpectedVersion,
                cancellationToken);

            return Ok(new SelectSlotResponse
            {
                SelectedSlotId = request.SlotId,
                Message = "Slot selected and confirmed."
            });
        }
        catch (ArgumentException ex)
        {
            return Unauthorized(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            if (ex.Message.Contains("not found"))
            {
                return NotFound(new { error = ex.Message });
            }
            return Conflict(new { error = ex.Message });
        }
        catch (ConcurrencyConflictException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }
}

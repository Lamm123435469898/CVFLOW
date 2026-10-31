using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Api.Models.Decisions;
using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace CVFlow.Api.Controllers;

/// <summary>
/// Handles recruiter Candidate Decision mutations (UC-DEC-01, UC-DEC-02, UC-DEC-03).
/// 
/// Security invariants:
/// - Actor UserId comes exclusively from ICurrentUser (JWT sub claim). Never from request body/query/header.
/// - [Authorize(Roles = "Recruiter,Admin")] enforced at class level.
/// - Endpoint never exposes PasswordHash, User entities, or JWT tokens.
/// - AI must NEVER call this endpoint automatically.
/// </summary>
[ApiController]
[Route("api/jobs/{jobId:guid}/candidates/{candidateId:guid}")]
[Authorize(Roles = "Recruiter,Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CandidatesController : ControllerBase
{
    private readonly ICandidateDecisionService _decisionService;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<CandidatesController> _logger;

    public CandidatesController(
        ICandidateDecisionService decisionService,
        ICurrentUser currentUser,
        ILogger<CandidatesController> logger)
    {
        _decisionService = decisionService;
        _currentUser = currentUser;
        _logger = logger;
    }

    /// <summary>
    /// Records a recruiter decision (Shortlist / OnHold / Reject) for a candidate on a specific job.
    /// 
    /// UC-DEC-01: Shortlist Candidate
    /// UC-DEC-02: Put Candidate On Hold
    /// UC-DEC-03: Reject Candidate
    ///
    /// Preconditions:
    /// - Candidate must have a CandidateScreeningResult for a Completed ScreeningRun for this Job.
    /// - Actor must be an authenticated Recruiter or Admin.
    ///
    /// Idempotency:
    /// - Consecutive identical decision → successful NO-OP, returns existing decision.
    /// - Different decision → appended to history.
    ///
    /// This endpoint must NEVER be called automatically by AI.
    /// </summary>
    /// <param name="jobId">The Job to record the decision for.</param>
    /// <param name="candidateId">The Candidate to record the decision for.</param>
    /// <param name="request">Decision body (decision string + optional notes). No UserId field.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpPost("decision")]
    public async Task<ActionResult<RecordDecisionResponse>> RecordDecision(
        Guid jobId,
        Guid candidateId,
        [FromBody] RecordDecisionRequest request,
        CancellationToken cancellationToken)
    {
        // Fail-secure: [Authorize] should prevent this, but guard defensively.
        if (!_currentUser.IsAuthenticated || _currentUser.UserId == Guid.Empty)
        {
            _logger.LogWarning("RecordDecision reached without a valid authenticated actor.");
            return Unauthorized();
        }

        // Map decision string → DecisionType enum. Reject unknown values with 400.
        if (!TryParseDecision(request.Decision, out var decisionType))
        {
            return BadRequest(new { error = $"Invalid decision value '{request.Decision}'. Allowed values: Shortlist, OnHold, Reject." });
        }

        Guid decisionId;
        try
        {
            // EvidenceSnapshot: schema is undefined for Task021B. Pass server-controlled empty value.
            // The persistence layer records whatever is supplied; the snapshot content will be
            // defined in a future task. Do NOT accept snapshot from the request body.
            const string serverControlledSnapshot = "{}";

            decisionId = await _decisionService.RecordDecisionAsync(
                jobId,
                candidateId,
                decisionType,
                serverControlledSnapshot,
                request.Notes,
                cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            // Service throws InvalidOperationException for business rule violations:
            // - Candidate not screened for this Job
            // - Candidate not found
            _logger.LogWarning(ex, "Business rule violation recording decision for candidate {CandidateId} on job {JobId}.", candidateId, jobId);
            return Conflict(new { error = ex.Message });
        }

        // Build response from recorded decision ID plus route/request context.
        // We do not re-query the entity to avoid leaking navigation properties.
        var response = new RecordDecisionResponse
        {
            DecisionId = decisionId,
            JobId = jobId,
            CandidateId = candidateId,
            Decision = decisionType.ToString(),
            Notes = request.Notes,
            ActorUserId = _currentUser.UserId
        };

        return Ok(response);
    }

    // ─── Private helpers ──────────────────────────────────────────────────────

    private static bool TryParseDecision(string input, out DecisionType result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(input)) return false;

        return Enum.TryParse<DecisionType>(input, ignoreCase: false, out result)
               && Enum.IsDefined(typeof(DecisionType), result);
    }
}

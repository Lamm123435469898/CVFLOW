using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Auth;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;

namespace CVFlow.Application.Interviews;

public class InterviewApplicationService : IInterviewApplicationService
{
    private readonly IInterviewPersistence _interviewPersistence;
    private readonly ICandidateDecisionPersistence _decisionPersistence;
    private readonly IInterviewTokenService _tokenService;
    private readonly IJobAccessAuthorizer _authorizer;

    public InterviewApplicationService(
        IInterviewPersistence interviewPersistence,
        ICandidateDecisionPersistence decisionPersistence,
        IInterviewTokenService tokenService,
        IJobAccessAuthorizer authorizer)
    {
        _interviewPersistence = interviewPersistence;
        _decisionPersistence = decisionPersistence;
        _tokenService = tokenService;
        _authorizer = authorizer;
    }

    public async Task<(Interview Interview, List<InterviewSlot> Slots)> CreateInterviewAsync(Guid jobId, Guid candidateId, List<ProposedSlotDto> proposedSlots, CancellationToken cancellationToken)
    {
        if (proposedSlots == null || !proposedSlots.Any())
            throw new ArgumentException("At least one proposed slot is required.", nameof(proposedSlots));

        // Derive audit identity from the authenticated server principal; callers cannot choose it.
        var actorId = _authorizer.RequireRecruitmentActor();

        // Authorize the caller on the target Job before reading decisions or creating any records.
        await _authorizer.RequireJobAccessAsync(jobId, cancellationToken);

        // 1. Load the latest CandidateDecision
        var latestDecision = await _decisionPersistence.GetLatestDecisionAsync(jobId, candidateId, cancellationToken);
        
        // 2. Reject unless Shortlist
        if (latestDecision == null || latestDecision.DecisionType != DecisionType.Shortlist)
        {
            throw new InvalidOperationException($"Candidate must be Shortlisted to schedule an interview. Current decision: {latestDecision?.DecisionType.ToString() ?? "None"}");
        }

        // 3. Create Interview
        var interview = new Interview(Guid.NewGuid(), candidateId, jobId, actorId);

        // 4. Create Slots
        var slots = new List<InterviewSlot>();
        foreach (var p in proposedSlots)
        {
            slots.Add(new InterviewSlot(Guid.NewGuid(), interview.Id, p.StartTime, p.EndTime));
        }

        // 5. Persist Atomically
        await _interviewPersistence.CreateInterviewAsync(interview, slots, cancellationToken);
        return (interview, slots);
    }

    public async Task ApproveInterviewAsync(Guid interviewId, CancellationToken cancellationToken)
    {
        // Authorize the caller on the interview's owning Job before any lookup, approval, or outbox write.
        // This also precedes the already-approved idempotent no-op success path.
        var authorizedJobId = await _authorizer.RequireInterviewAccessAsync(interviewId, cancellationToken);

        var interview = await _interviewPersistence.GetInterviewAsync(interviewId, cancellationToken);
        if (interview == null || interview.JobId != authorizedJobId)
            throw new RecruitmentAccessException(RecruitmentAccessFailure.ResourceNotFound);

        if (interview.ApprovalStatus == InterviewApprovalStatus.Approved)
        {
            // Already approved. Follow idempotency requirement: do not throw, just return.
            return;
        }
        
        if (interview.Status != InterviewStatus.Scheduled)
            throw new InvalidOperationException($"Cannot approve interview in {interview.Status} state.");

        // Idempotency Key: "interview_approval_{InterviewId}"
        var idempotencyKey = $"interview_approval_{interviewId:N}";
        var payload = JsonSerializer.Serialize(new { InterviewId = interviewId, Action = "Approve" });

        var outboxEvent = new InterviewOutbox(
            Guid.NewGuid(),
            interviewId,
            "InterviewApproved",
            idempotencyKey,
            payload);

        await _interviewPersistence.ApproveInterviewAsync(interviewId, outboxEvent, cancellationToken);
    }

    public async Task<List<InterviewSlot>> GetAvailableSlotsAsync(string token, CancellationToken cancellationToken)
    {
        if (!_tokenService.ValidateInvitationToken(token, out var interviewId, out var candidateId))
            throw new ArgumentException("Invalid, tampered, or expired invitation token.");

        var interview = await _interviewPersistence.GetInterviewAsync(interviewId, cancellationToken);
        if (interview == null)
            throw new InvalidOperationException("Interview not found.");

        if (interview.CandidateId != candidateId)
            throw new UnauthorizedAccessException("Token does not match candidate.");

        if (interview.Status != InterviewStatus.Scheduled)
            throw new InvalidOperationException($"Interview is currently {interview.Status}.");

        if (interview.ApprovalStatus != InterviewApprovalStatus.Approved)
            throw new InvalidOperationException("Interview is not yet approved.");

        var slots = await _interviewPersistence.GetAvailableSlotsAsync(interviewId, cancellationToken);
        return slots;
    }

    public async Task<bool> SelectSlotAtomicAsync(string token, Guid slotId, int expectedVersion, CancellationToken cancellationToken)
    {
        if (!_tokenService.ValidateInvitationToken(token, out var interviewId, out var candidateId))
            throw new ArgumentException("Invalid, tampered, or expired invitation token.");

        var interview = await _interviewPersistence.GetInterviewAsync(interviewId, cancellationToken);
        if (interview == null)
            throw new InvalidOperationException("Interview not found.");

        if (interview.CandidateId != candidateId)
            throw new UnauthorizedAccessException("Token does not match candidate.");

        if (interview.Status != InterviewStatus.Scheduled)
            throw new InvalidOperationException($"Interview is currently {interview.Status}.");

        if (interview.ApprovalStatus != InterviewApprovalStatus.Approved)
            throw new InvalidOperationException("Interview is not approved.");

        var idempotencyKey = $"interview_confirmed_{interviewId:N}_{slotId:N}";
        var payload = JsonSerializer.Serialize(new { InterviewId = interviewId, SlotId = slotId, Action = "Confirm" });
        
        var outboxEvent = new InterviewOutbox(
            Guid.NewGuid(),
            interviewId,
            "InterviewConfirmed",
            idempotencyKey,
            payload);

        var result = await _interviewPersistence.SelectSlotAtomicAsync(interviewId, slotId, expectedVersion, outboxEvent, cancellationToken);
        
        if (!result)
        {
            throw new ConcurrencyConflictException("The slot is no longer available or was modified concurrently.");
        }

        return true;
    }
}

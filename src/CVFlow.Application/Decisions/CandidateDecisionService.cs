using System;
using System.Threading;
using System.Threading.Tasks;

using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Enums;

namespace CVFlow.Application.Decisions;

public class CandidateDecisionService : ICandidateDecisionService
{
    private readonly ICandidateDecisionPersistence _persistence;
    private readonly IJobAccessAuthorizer _authorizer;

    public CandidateDecisionService(ICandidateDecisionPersistence persistence, IJobAccessAuthorizer authorizer)
    {
        _persistence = persistence;
        _authorizer = authorizer;
    }

    public async Task<Guid> RecordDecisionAsync(
        Guid jobId, 
        Guid candidateId, 
        DecisionType decisionType, 
        string evidenceSnapshot, 
        string? notes = null, 
        CancellationToken cancellationToken = default)
    {
        // Derive audit identity from the authenticated server principal; callers cannot choose it.
        var actorUserId = _authorizer.RequireRecruitmentActor();

        // Authorize the caller on the target Job before any eligibility read or decision write.
        await _authorizer.RequireJobAccessAsync(jobId, cancellationToken);

        bool isScreened = await _persistence.HasCandidateBeenScreenedForJobAsync(jobId, candidateId, cancellationToken);
        if (!isScreened)
        {
            throw new InvalidOperationException("Candidate has not been screened for this Job.");
        }

        var decision = await _persistence.RecordDecisionAsync(
            jobId, 
            candidateId, 
            actorUserId, 
            decisionType, 
            notes, 
            evidenceSnapshot, 
            cancellationToken);

        return decision.Id;
    }
}

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Jobs;
using CVFlow.Application.Jobs.Requirements;
using CVFlow.Application.Screening.Models;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Domain.Constants;

namespace CVFlow.Application.Screening;

public class StartScreeningService : IStartScreeningService
{
    private readonly IJobRepository _jobRepository;
    private readonly IJobRequirementService _requirementService;
    private readonly ICandidateEligibilityService _eligibilityService;
    private readonly IScreeningRunPersistence _persistence;
    private readonly IJobAccessAuthorizer _authorizer;

    public StartScreeningService(
        IJobRepository jobRepository,
        IJobRequirementService requirementService,
        ICandidateEligibilityService eligibilityService,
        IScreeningRunPersistence persistence,
        IJobAccessAuthorizer authorizer)
    {
        _jobRepository = jobRepository;
        _requirementService = requirementService;
        _eligibilityService = eligibilityService;
        _persistence = persistence;
        _authorizer = authorizer;
    }

    public async Task<StartScreeningResult?> StartScreeningAsync(Guid jobId, List<Guid>? explicitCandidateIds, CancellationToken cancellationToken = default)
    {
        // Authorize the caller on the target Job before loading requirements/eligibility or creating any records.
        await _authorizer.RequireJobAccessAsync(jobId, cancellationToken);

        if (explicitCandidateIds?.Count > RecruitmentInputLimits.MaxScreeningCandidates)
            throw new CVFlow.Application.Exceptions.RecruitmentInputException("Mỗi đợt screening tối đa 100 ứng viên.");

        // 1. Verify Job exists and is not Closed
        var job = await _jobRepository.GetByIdAsync(jobId, cancellationToken);
        if (job == null)
        {
            return null;
        }
        
        if (job.Status == JobStatus.Closed)
        {
            throw new ArgumentException($"Cannot start screening for closed Job {jobId}.");
        }

        // 2. Resolve current/latest requirements
        var requirements = await _requirementService.GetLatestRequirementsAsync(jobId, cancellationToken);
        if (requirements == null || requirements.Requirements.Count == 0)
        {
            throw new InvalidOperationException($"Job {jobId} has no requirements.");
        }

        // Require latest version to be Confirmed
        if (!requirements.IsConfirmed)
        {
            throw new InvalidOperationException($"The latest requirement version for Job {jobId} is not confirmed.");
        }
        
        var requirementVersion = requirements.Version;
        RecruitmentInputLimits.Requirements(requirements.Requirements.Select(r =>
            ((string?)r.Category, (string?)r.Requirement, r.EvaluationRule?.Value)));

        // 3. Resolve and validate candidates
        List<Guid> eligibleIds;
        
        if (explicitCandidateIds != null)
        {
            if (explicitCandidateIds.Count == 0)
            {
                throw new ArgumentException("CandidateIds array cannot be empty.");
            }
            
            eligibleIds = await _eligibilityService.ValidateAndGetEligibleCandidateIdsAsync(jobId, explicitCandidateIds, cancellationToken);
        }
        else
        {
            eligibleIds = await _eligibilityService.GetEligibleCandidateIdsAsync(jobId, cancellationToken);
        }

        if (eligibleIds.Count == 0)
        {
            throw new ArgumentException($"No eligible candidates found for Job {jobId}.");
        }

        if (eligibleIds.Count > RecruitmentInputLimits.MaxScreeningCandidates)
            throw new CVFlow.Application.Exceptions.RecruitmentInputException("Mỗi đợt screening tối đa 100 ứng viên; hãy chọn một nhóm nhỏ hơn.");

        // 4. Create ScreeningRun
        var screeningRunId = Guid.NewGuid();
        var screeningRun = new ScreeningRun(screeningRunId, jobId, requirementVersion);

        // 5. Create AIProcessingJob
        var payloadObj = new { candidateIds = eligibleIds };
        var payloadJson = JsonSerializer.Serialize(payloadObj);
        
        var processingJobId = Guid.NewGuid();
        var aiProcessingJob = new AIProcessingJob(
            processingJobId,
            AIProcessingEntityType.ScreeningRun,
            screeningRunId,
            AIJobTypes.ProcessScreeningRun,
            payloadJson
        );

        // 6. Atomically persist both
        await _persistence.SaveScreeningRunAndJobAsync(screeningRun, aiProcessingJob, cancellationToken);

        return new StartScreeningResult
        {
            ScreeningRunId = screeningRunId,
            Status = screeningRun.Status.ToString()
        };
    }
}

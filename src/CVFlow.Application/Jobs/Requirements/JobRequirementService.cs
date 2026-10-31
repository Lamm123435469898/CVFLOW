using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Jobs.Requirements.Models;
using CVFlow.Domain.Entities;

namespace CVFlow.Application.Jobs.Requirements;

public class JobRequirementService : IJobRequirementService
{
    private readonly IJobRequirementPersistence _persistence;
    private readonly IJobRepository _jobRepository;
    private readonly IJobAccessAuthorizer _authorizer;

    public JobRequirementService(IJobRequirementPersistence persistence, IJobRepository jobRepository, IJobAccessAuthorizer authorizer)
    {
        _persistence = persistence;
        _jobRepository = jobRepository;
        _authorizer = authorizer;
    }

    public async Task<JobRequirementSetDto?> GetLatestRequirementsAsync(Guid jobId, CancellationToken cancellationToken)
    {
        await _authorizer.RequireJobAccessAsync(jobId, cancellationToken);
        return await GetLatestRequirementsCoreAsync(jobId, cancellationToken);
    }

    private async Task<JobRequirementSetDto?> GetLatestRequirementsCoreAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var job = await _jobRepository.GetByIdAsync(jobId, cancellationToken);
        if (job == null)
        {
            return null; // Job not found
        }

        var requirements = await _persistence.GetLatestRequirementsAsync(jobId, cancellationToken);
        if (requirements == null || !requirements.Any())
        {
            return new JobRequirementSetDto
            {
                Version = 0,
                IsConfirmed = false,
                Requirements = Array.Empty<JobRequirementDto>()
            };
        }

        var version = requirements.First().Version;
        var isConfirmed = requirements.All(r => r.IsConfirmed);

        return new JobRequirementSetDto
        {
            Version = version,
            IsConfirmed = isConfirmed,
            Requirements = requirements.Select(r => new JobRequirementDto
            {
                Id = r.Id,
                Category = r.Category,
                Requirement = r.Requirement,
                IsHardRequirement = r.IsHardRequirement,
                EvaluationRule = r.EvaluationRule != null ? new EvaluationRuleDto 
                { 
                    Type = r.EvaluationRule.Type, 
                    Operator = r.EvaluationRule.Operator, 
                    Value = r.EvaluationRule.Value 
                } : null,
                IsConfirmed = r.IsConfirmed
            }).ToList()
        };
    }

    public async Task<JobRequirementSetDto?> SaveEditedVersionAsync(Guid jobId, int baseVersion, IReadOnlyList<EditJobRequirementInput> newRequirements, CancellationToken cancellationToken)
    {
        await _authorizer.RequireJobAccessAsync(jobId, cancellationToken);

        var job = await _jobRepository.GetByIdAsync(jobId, cancellationToken);
        if (job == null)
        {
            return null;
        }

        if (newRequirements == null || !newRequirements.Any())
        {
            throw new ArgumentException("Requirements cannot be empty.", nameof(newRequirements));
        }

        RecruitmentInputLimits.Requirements(newRequirements.Select(r => (r?.Category, r?.Requirement, r?.EvaluationRule?.Value)));

        var newEntities = newRequirements.Select(r => {
            var newReq = new JobRequirement(
                Guid.NewGuid(),
                jobId,
                r.Category ?? string.Empty,
                r.Requirement ?? string.Empty,
                baseVersion + 1
            );
            
            CVFlow.Domain.ValueObjects.EvaluationRule? evalRule = null;
            if (r.EvaluationRule != null)
            {
                evalRule = new CVFlow.Domain.ValueObjects.EvaluationRule(
                    r.EvaluationRule.Type,
                    r.EvaluationRule.Operator,
                    r.EvaluationRule.Value
                );
            }
            
            newReq.SetConfiguration(r.IsHardRequirement, evalRule);
            newReq.IsConfirmed = false;
            return newReq;
        }).ToList();

        await _persistence.SaveEditedVersionAsync(jobId, baseVersion, newEntities, cancellationToken);

        return await GetLatestRequirementsCoreAsync(jobId, cancellationToken);
    }

    public async Task<JobRequirementSetDto?> ConfirmVersionAsync(Guid jobId, int baseVersion, CancellationToken cancellationToken)
    {
        await _authorizer.RequireJobAccessAsync(jobId, cancellationToken);

        var job = await _jobRepository.GetByIdAsync(jobId, cancellationToken);
        if (job == null)
        {
            return null;
        }

        await _persistence.ConfirmVersionAsync(jobId, baseVersion, cancellationToken);

        return await GetLatestRequirementsCoreAsync(jobId, cancellationToken);
    }
    
    public async Task<IEnumerable<JobRequirement>> GetRequirementsByVersionAsync(Guid jobId, int version, CancellationToken cancellationToken = default)
    {
        await _authorizer.RequireJobAccessAsync(jobId, cancellationToken);

        return await _persistence.GetRequirementsByVersionAsync(jobId, version, cancellationToken);
    }
}

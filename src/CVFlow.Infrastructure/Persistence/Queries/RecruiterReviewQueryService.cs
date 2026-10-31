using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Auth;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Screening.Models;
using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Persistence.Queries;

public class RecruiterReviewQueryService : IRecruiterReviewQueryService
{
    private readonly CVFlowDbContext _dbContext;
    private readonly IJobAccessAuthorizer _authorizer;

    public RecruiterReviewQueryService(CVFlowDbContext dbContext, IJobAccessAuthorizer authorizer)
    {
        _dbContext = dbContext;
        _authorizer = authorizer;
    }

    public async Task<IReadOnlyList<ScreeningResultListItemDto>?> GetScreeningResultsAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        // Resolve the run to its owning Job and authorize the caller before any protected read.
        var authorizedJobId = await _authorizer.RequireRunAccessAsync(runId, cancellationToken);

        var run = await _dbContext.ScreeningRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == runId, cancellationToken);

        if (run == null || run.JobId != authorizedJobId)
        {
            throw NotFound();
        }

        var results = await _dbContext.CandidateScreeningResults
            .AsNoTracking()
            .Where(r => r.RunId == runId)
            .Join(
                _dbContext.Candidates.AsNoTracking(),
                r => r.CandidateId,
                c => c.Id,
                (r, c) => new { Result = r, Candidate = c }
            )
            .Select(x => new ScreeningResultListItemDto(
                x.Result.RunId,
                run.JobId,
                run.RequirementVersion,
                x.Result.CandidateId,
                // Assuming one active resume per candidate per job for now; 
                // Subquery to get the ResumeId
                _dbContext.Resumes.Where(res => res.CandidateId == x.Candidate.Id && res.JobId == run.JobId).Select(res => res.Id).FirstOrDefault(),
                x.Candidate.FullName,
                x.Candidate.Email,
                x.Result.HardRequirementResult,
                x.Result.OverallScore,
                x.Result.Rank
            ))
            .ToListAsync(cancellationToken);

        return results
            .OrderBy(r => r.Rank.HasValue ? 0 : 1)
            .ThenBy(r => r.Rank)
            .ThenBy(r => r.CandidateId)
            .ToList();
    }

    public async Task<ScreeningResultDetailDto?> GetScreeningResultDetailAsync(Guid runId, Guid candidateId, CancellationToken cancellationToken = default)
    {
        // Resolve the run to its owning Job and authorize the caller before any protected read.
        var authorizedJobId = await _authorizer.RequireRunAccessAsync(runId, cancellationToken);

        var run = await _dbContext.ScreeningRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == runId, cancellationToken);

        if (run == null || run.JobId != authorizedJobId)
        {
            throw NotFound();
        }

        // Verify the requested candidate has a result in this run before loading candidate PII.
        var result = await _dbContext.CandidateScreeningResults
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.RunId == runId && r.CandidateId == candidateId, cancellationToken);

        if (result == null)
        {
            return null;
        }

        var candidate = await _dbContext.Candidates
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == candidateId, cancellationToken);

        if (candidate == null)
        {
            return null;
        }

        var resumeId = await _dbContext.Resumes
            .AsNoTracking()
            .Where(res => res.CandidateId == candidateId && res.JobId == run.JobId)
            .Select(res => res.Id)
            .FirstOrDefaultAsync(cancellationToken);

        // Fetch historical requirements for this job version
        var requirements = await _dbContext.JobRequirements
            .AsNoTracking()
            .Where(req => req.JobId == run.JobId && req.Version == run.RequirementVersion)
            .ToListAsync(cancellationToken);

        // Fetch evaluations for this screening result
        var evaluations = await _dbContext.CandidateRequirementEvaluations
            .AsNoTracking()
            .Where(e => e.CandidateScreeningResultId == result.Id)
            .ToDictionaryAsync(e => e.JobRequirementId, e => e.Status, cancellationToken);

        // Fetch match evidence for this screening result
        var evidence = await _dbContext.MatchEvidence
            .AsNoTracking()
            .Where(e => e.ResultId == result.Id)
            .ToDictionaryAsync(e => e.JobRequirementId, e => e, cancellationToken);

        var requirementDtos = new List<RequirementReviewDto>();

        foreach (var req in requirements)
        {
            evaluations.TryGetValue(req.Id, out var evalStatus); // evalStatus will be 0 if not found, wait, it's an Enum? Need to check if TryGetValue assigns default. Better to use nullable enum.
            
            CVFlow.Domain.Enums.HardFilterStatus? status = evaluations.ContainsKey(req.Id) ? evaluations[req.Id] : null;

            MatchEvidenceDto? evDto = null;
            if (evidence.TryGetValue(req.Id, out var ev))
            {
                evDto = new MatchEvidenceDto(
                    ev.SemanticSimilarity,
                    ev.Score,
                    ev.EvidenceText,
                    ev.SourceReference
                );
            }

            requirementDtos.Add(new RequirementReviewDto(
                req.Id,
                req.Category,
                req.Requirement,
                req.IsHardRequirement,
                status,
                evDto
            ));
        }

        return new ScreeningResultDetailDto(
            result.RunId,
            run.JobId,
            run.RequirementVersion,
            result.CandidateId,
            resumeId,
            candidate.FullName,
            candidate.Email,
            result.HardRequirementResult,
            result.OverallScore,
            result.Rank,
            requirementDtos
        );
    }

    private static RecruitmentAccessException NotFound() =>
        new(CVFlow.Application.Exceptions.RecruitmentAccessFailure.ResourceNotFound);
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Auth;
using CVFlow.Application.Copilot.Models;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Persistence.Queries;

public class CopilotContextQueryService : ICopilotContextQueryService
{
    private readonly CVFlowDbContext _dbContext;
    private readonly IJobAccessAuthorizer _authorizer;

    public CopilotContextQueryService(CVFlowDbContext dbContext, IJobAccessAuthorizer authorizer)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _authorizer = authorizer ?? throw new ArgumentNullException(nameof(authorizer));
    }

    public async Task<CopilotPromptContext> GetContextAsync(
        Guid runId,
        Guid candidateId,
        CancellationToken cancellationToken = default)
    {
        // This query service is independently callable; enforce Job access before touching CV data.
        var authorizedJobId = await _authorizer.RequireRunAccessAsync(runId, cancellationToken);

        var run = await _dbContext.ScreeningRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == runId, cancellationToken);

        if (run == null || run.JobId != authorizedJobId)
        {
            throw NotFound();
        }

        if (run.Status != ScreeningRunStatus.Completed)
        {
            throw new CopilotContextValidationException($"ScreeningRun {runId} is not Completed.");
        }

        // Resolve membership before loading candidate PII or parsed CV content.
        var result = await _dbContext.CandidateScreeningResults
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.RunId == runId && r.CandidateId == candidateId, cancellationToken);

        if (result == null)
        {
            throw NotFound();
        }

        var candidate = await _dbContext.Candidates
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == candidateId, cancellationToken);

        if (candidate == null)
        {
            throw NotFound();
        }

        // Traceability check for Resume
        // Since database does not store ResumeId directly on CandidateScreeningResult or ScreeningRun,
        // we must query the parsed resume. If multiple exist, we fail explicitly to avoid ambiguity.
        var eligibleResumes = await _dbContext.Resumes
            .AsNoTracking()
            .Where(r => r.CandidateId == candidateId && r.JobId == run.JobId && r.ParsingStatus == ResumeParsingStatus.Parsed)
            .ToListAsync(cancellationToken);

        if (eligibleResumes.Count == 0)
        {
            throw new CopilotContextValidationException($"No parsed Resume found for Candidate {candidateId} and Job {run.JobId}.");
        }
        if (eligibleResumes.Count > 1)
        {
            throw new CopilotContextValidationException($"Ambiguous Resume source: multiple parsed Resumes found for Candidate {candidateId} and Job {run.JobId}.");
        }

        var selectedResume = eligibleResumes.Single();
        if (string.IsNullOrWhiteSpace(selectedResume.ParsedText))
        {
            throw new CopilotContextValidationException($"Resume {selectedResume.Id} has no parsed text.");
        }

        // Load historical requirements
        var requirements = await _dbContext.JobRequirements
            .AsNoTracking()
            .Where(req => req.JobId == run.JobId && req.Version == run.RequirementVersion)
            .ToListAsync(cancellationToken);

        if (!requirements.Any())
        {
            throw new CopilotContextValidationException($"No historical JobRequirements found for Job {run.JobId} version {run.RequirementVersion}.");
        }

        // Load Evaluations
        var evaluations = await _dbContext.CandidateRequirementEvaluations
            .AsNoTracking()
            .Where(e => e.CandidateScreeningResultId == result.Id)
            .ToDictionaryAsync(e => e.JobRequirementId, e => e.Status, cancellationToken);

        // Load Match Evidence
        var matchEvidences = await _dbContext.MatchEvidence
            .AsNoTracking()
            .Where(e => e.ResultId == result.Id)
            .ToDictionaryAsync(e => e.JobRequirementId, e => e, cancellationToken);

        var copilotRequirements = new List<CopilotRequirementContext>();

        foreach (var req in requirements)
        {
            HardFilterStatus? evalStatus = evaluations.ContainsKey(req.Id) ? evaluations[req.Id] : null;

            CopilotEvidenceContext? evCtx = null;
            if (matchEvidences.TryGetValue(req.Id, out var ev))
            {
                evCtx = new CopilotEvidenceContext(
                    Score: ev.Score,
                    EvidenceText: ev.EvidenceText,
                    SourceReference: ev.SourceReference
                );
            }

            copilotRequirements.Add(new CopilotRequirementContext(
                JobRequirementId: req.Id,
                Category: req.Category,
                RequirementText: req.Requirement,
                IsHardRequirement: req.IsHardRequirement,
                EvaluationStatus: evalStatus,
                Evidence: evCtx
            ));
        }

        var copilotCandidate = new CopilotCandidateContext(
            CandidateId: candidate.Id,
            FullName: candidate.FullName,
            ResumeText: selectedResume.ParsedText
        );

        return new CopilotPromptContext(
            RunId: run.Id,
            JobId: run.JobId,
            RequirementVersion: run.RequirementVersion,
            Candidate: copilotCandidate,
            Requirements: copilotRequirements,
            OverallScore: result.OverallScore,
            Rank: result.Rank,
            HardRequirementResult: result.HardRequirementResult
        );
    }

    private static CVFlow.Application.Exceptions.RecruitmentAccessException NotFound() =>
        new(CVFlow.Application.Exceptions.RecruitmentAccessFailure.ResourceNotFound);
}

using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using CVFlow.Application.Screening;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Persistence.Repositories;

public class ScreeningRunPersistence : IScreeningRunPersistence
{
    private readonly CVFlowDbContext _context;

    public ScreeningRunPersistence(CVFlowDbContext context)
    {
        _context = context;
    }

    public async Task SaveScreeningRunAndJobAsync(ScreeningRun screeningRun, AIProcessingJob aiProcessingJob, CancellationToken cancellationToken = default)
    {
        using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await _context.ScreeningRuns.AddAsync(screeningRun, cancellationToken);
            await _context.AIProcessingJobs.AddAsync(aiProcessingJob, cancellationToken);
            
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    // AI work is prepared outside this transaction. Lock ownership before any result write.
    public async Task CompleteScreeningBatchAsync(Guid screeningRunId, Guid aiProcessingJobId, string claimToken,
        IReadOnlyList<ScreeningCandidateWrite> candidates, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(claimToken)) throw new ArgumentException("Claim token required.", nameof(claimToken));
        ArgumentNullException.ThrowIfNull(candidates);
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var job = (await _context.AIProcessingJobs
            .FromSqlInterpolated($"SELECT * FROM ai_processing_jobs WHERE id = {aiProcessingJobId} FOR UPDATE")
            .AsNoTracking().ToListAsync(cancellationToken)).SingleOrDefault();
        if (job == null || job.Status != CVFlow.Domain.Enums.AIProcessingJobStatus.Processing
            || job.ClaimToken != claimToken || job.EntityId != screeningRunId
            || job.EntityType != CVFlow.Domain.Enums.AIProcessingEntityType.ScreeningRun
            || job.JobType != CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun)
            throw new InvalidOperationException("Screening claim ownership mismatch.");

        var expected = ScreeningPayloadValidator.ParseAndValidateCandidateIds(job.Payload).ToHashSet();
        if (candidates.Count != expected.Count || !expected.SetEquals(candidates.Select(c => c.Result.CandidateId))
            || candidates.Any(c => c.Result.RunId != screeningRunId
                || c.Evaluations.Any(e => e.CandidateScreeningResultId != c.Result.Id)
                || c.Evidence.Any(e => e.ResultId != c.Result.Id)))
            throw new InvalidOperationException("Screening batch association mismatch.");

        var persistence = new CandidateScreeningResultPersistence(_context);
        foreach (var candidate in candidates)
            await persistence.SaveScreeningResultAsync(candidate.Result, candidate.Evaluations, candidate.Evidence, cancellationToken);
        await CompleteScreeningRunAndJobAsync(screeningRunId, aiProcessingJobId, claimToken, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
    public async Task CompleteScreeningRunAndJobAsync(Guid screeningRunId, Guid aiProcessingJobId, string claimToken, CancellationToken cancellationToken = default)
    {
        using var transaction = _context.Database.CurrentTransaction == null ? await _context.Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
            var screeningRun = await _context.ScreeningRuns.AsNoTracking()
                .FirstOrDefaultAsync(sr => sr.Id == screeningRunId, cancellationToken);
            if (screeningRun == null)
                throw new InvalidOperationException($"ScreeningRun {screeningRunId} not found.");

            var aiJob = await _context.AIProcessingJobs.AsNoTracking()
                .FirstOrDefaultAsync(j => j.Id == aiProcessingJobId, cancellationToken);
            if (aiJob == null)
                throw new InvalidOperationException($"AIProcessingJob {aiProcessingJobId} not found.");

            if (aiJob.EntityType != CVFlow.Domain.Enums.AIProcessingEntityType.ScreeningRun || aiJob.EntityId != screeningRunId)
                throw new InvalidOperationException("Job entity association mismatch.");

            if (aiJob.JobType != CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun)
                throw new InvalidOperationException("Invalid JobType.");

            // Ownership-verified atomic completion (INV-04/INV-05): the conditional
            // UPDATE only matches the row this worker still owns. A stale worker whose
            // claim was recovered updates zero rows and completes nothing, so it can
            // never overwrite a newer worker's result.
            var updatedJobRows = await _context.AIProcessingJobs
                .Where(j => j.Id == aiProcessingJobId
                    && j.ClaimToken == claimToken
                    && j.Status == CVFlow.Domain.Enums.AIProcessingJobStatus.Processing)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(j => j.Status, CVFlow.Domain.Enums.AIProcessingJobStatus.Completed)
                    .SetProperty(j => j.ClaimToken, (string?)null), cancellationToken);

            if (updatedJobRows != 1)
                throw new InvalidOperationException("Claim token mismatch.");

            var updatedRunRows = await _context.ScreeningRuns
                .Where(sr => sr.Id == screeningRunId
                    && sr.Status == CVFlow.Domain.Enums.ScreeningRunStatus.Processing)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(sr => sr.Status, CVFlow.Domain.Enums.ScreeningRunStatus.Completed), cancellationToken);

            if (updatedRunRows != 1)
                throw new InvalidOperationException("ScreeningRun is not in Processing state.");

            if (transaction != null) await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            if (transaction != null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}

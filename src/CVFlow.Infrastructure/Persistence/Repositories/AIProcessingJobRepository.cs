using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Persistence.Repositories;

public class AIProcessingJobRepository : IAIProcessingJobRepository
{
    private readonly CVFlowDbContext _context;
    public AIProcessingJobRepository(CVFlowDbContext context) => _context = context;

    public async Task EnqueueAsync(AIProcessingJob job, CancellationToken cancellationToken)
    {
        await _context.AIProcessingJobs.AddAsync(job, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<Guid> EnqueueJobAnalysisAsync(AIProcessingJob job, string expectedDescription, CancellationToken ct)
    {
        if (job.EntityType != AIProcessingEntityType.Job || job.JobType != CVFlow.Domain.Constants.AIJobTypes.AnalyzeJobDescription)
            throw new ArgumentException("Only JD analysis may use this enqueue route.");
        CVFlow.Application.Jobs.RecruitmentInputLimits.Description(expectedDescription, required: true);
        await using var tx = await _context.Database.BeginTransactionAsync(ct);
        var parent = (await _context.Jobs.FromSqlInterpolated(
            $"SELECT * FROM public.jobs WHERE id = {job.EntityId} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        if (parent == null || !string.Equals(parent.Description, expectedDescription, StringComparison.Ordinal))
            throw new CVFlow.Application.Exceptions.ConcurrencyConflictException("JD đã thay đổi. Tải lại trước khi phân tích.");
        // Serialize supported enqueue calls on the existing parent row, across API instances.
        // Reuse pending/processing work; completed/failed work is not replayed as a success.
        var existing = await _context.AIProcessingJobs.AsNoTracking().Where(j =>
            j.EntityId == job.EntityId && j.EntityType == job.EntityType && j.JobType == job.JobType &&
            (j.Status == AIProcessingJobStatus.Pending || j.Status == AIProcessingJobStatus.Processing))
            .OrderBy(j => j.Id).Select(j => (Guid?)j.Id).FirstOrDefaultAsync(ct);
        if (existing.HasValue) return existing.Value; // No writes; transaction disposal releases the lock.
        await _context.AIProcessingJobs.AddAsync(job, ct);
        await _context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return job.Id;
    }

    public async Task<AIProcessingJob?> ClaimNextJobAsync(string jobType, string entityType, string claimToken, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claimToken);
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var jobs = await _context.AIProcessingJobs.FromSqlInterpolated($@"
            UPDATE ai_processing_jobs
            SET status = 'Processing', claim_token = {claimToken}, claimed_at = NOW(), updated_at = NOW()
            WHERE id = (
                SELECT id FROM ai_processing_jobs
                WHERE status = 'Pending' AND job_type = {jobType} AND entity_type = {entityType}
                ORDER BY created_at ASC, id ASC
                FOR UPDATE SKIP LOCKED LIMIT 1
            ) RETURNING *").AsNoTracking().ToListAsync(cancellationToken);
        var job = jobs.SingleOrDefault();
        if (job != null)
        {
            // This job row stays locked until its dependent state transition commits.
            if (job.EntityType == AIProcessingEntityType.Resume)
                await _context.Resumes.Where(r => r.Id == job.EntityId && r.ParsingStatus == ResumeParsingStatus.Pending)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.ParsingStatus, ResumeParsingStatus.Processing), cancellationToken);
            else if (job.EntityType == AIProcessingEntityType.ScreeningRun)
                await _context.ScreeningRuns.Where(r => r.Id == job.EntityId && r.Status == ScreeningRunStatus.Pending)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ScreeningRunStatus.Processing), cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return job;
    }

    public Task FailJobAsync(Guid processingJobId, string claimToken, string errorMessage, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claimToken);
        return TransitionFailureAsync(processingJobId, claimToken, null, null, errorMessage, cancellationToken);
    }

    public async Task RecoverStaleJobsAsync(CancellationToken cancellationToken)
    {
        var cutoff = DateTimeOffset.UtcNow.AddMinutes(-10);
        // Snapshot the generation, not only its ID. Each mutation rechecks it under a row lock.
        var candidates = await _context.AIProcessingJobs.AsNoTracking()
            .Where(j => j.Status == AIProcessingJobStatus.Processing && j.ClaimedAt != null && j.ClaimedAt < cutoff)
            .Select(j => new { j.Id, j.ClaimToken, j.ClaimedAt }).ToListAsync(cancellationToken);
        foreach (var candidate in candidates)
            await TransitionFailureAsync(candidate.Id, candidate.ClaimToken, candidate.ClaimedAt, cutoff,
                "Stale processing claim expired.", cancellationToken);
    }

    private async Task TransitionFailureAsync(Guid id, string? expectedToken, DateTimeOffset? observedAt,
        DateTimeOffset? cutoff, string error, CancellationToken ct)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(ct);
        var job = (await _context.AIProcessingJobs.FromSqlInterpolated(
            $"SELECT * FROM ai_processing_jobs WHERE id = {id} FOR UPDATE")
            .AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        if (job == null || job.Status != AIProcessingJobStatus.Processing || job.ClaimToken != expectedToken)
            return;
        if (cutoff.HasValue && (job.ClaimedAt != observedAt || !job.ClaimedAt.HasValue || job.ClaimedAt >= cutoff))
            return;
        var status = job.RetryCount + 1 < job.MaxRetries ? AIProcessingJobStatus.Pending : AIProcessingJobStatus.DLQ;
        var changed = await _context.AIProcessingJobs
            .Where(j => j.Id == id && j.Status == AIProcessingJobStatus.Processing && j.ClaimToken == expectedToken)
            .ExecuteUpdateAsync(s => s.SetProperty(j => j.Status, status)
                .SetProperty(j => j.RetryCount, j => j.RetryCount + 1)
                .SetProperty(j => j.ErrorMessage, error)
                .SetProperty(j => j.ClaimToken, (string?)null)
                .SetProperty(j => j.ClaimedAt, (DateTimeOffset?)null), ct);
        if (changed != 1) throw new InvalidOperationException("Claim transition lost ownership.");
        // Atomic with the job transition. A new claimant cannot acquire the row before this commits.
        if (job.EntityType == AIProcessingEntityType.Resume)
        {
            var target = status == AIProcessingJobStatus.DLQ ? ResumeParsingStatus.Failed : ResumeParsingStatus.Pending;
            await _context.Resumes.Where(r => r.Id == job.EntityId &&
                r.ParsingStatus != ResumeParsingStatus.Parsed && r.ParsingStatus != ResumeParsingStatus.Failed)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.ParsingStatus, target), ct);
        }
        else if (job.EntityType == AIProcessingEntityType.ScreeningRun)
        {
            var target = status == AIProcessingJobStatus.DLQ ? ScreeningRunStatus.Failed : ScreeningRunStatus.Pending;
            await _context.ScreeningRuns.Where(r => r.Id == job.EntityId && r.Status != ScreeningRunStatus.Completed)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, target), ct);
        }
        await transaction.CommitAsync(ct);
    }
}

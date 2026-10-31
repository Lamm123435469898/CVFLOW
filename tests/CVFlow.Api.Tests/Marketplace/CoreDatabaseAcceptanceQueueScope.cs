using CVFlow.Application.Interfaces;
using CVFlow.Domain.Constants;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Api.Tests.PostgresAcceptance;

// Test safety adapter, not a replacement for production claiming acceptance.
// A golden path may claim only work descended from the Job created by that path.
internal sealed class OwnedQueueScope
{
    private readonly object gate = new();
    private Guid jobId;
    public Guid JobId { get { lock (gate) return jobId; } set { lock (gate) jobId = value; } }
}

internal sealed class OwnedQueueRepository(CVFlowDbContext db, OwnedQueueScope owned) : IAIProcessingJobRepository
{
    private AIProcessingJobRepository Real => new(db);
    public Task EnqueueAsync(AIProcessingJob job, CancellationToken ct) => Real.EnqueueAsync(job, ct);
    public Task<Guid> EnqueueJobAnalysisAsync(AIProcessingJob job, string expectedDescription, CancellationToken ct) =>
        Real.EnqueueJobAnalysisAsync(job, expectedDescription, ct);

    public async Task<AIProcessingJob?> ClaimNextJobAsync(string type, string entity, string token, CancellationToken ct)
    {
        if (owned.JobId == Guid.Empty || string.IsNullOrWhiteSpace(token) ||
            !((type == AIJobTypes.AnalyzeJobDescription && entity == "Job") ||
              (type == AIJobTypes.ProcessResume && entity == "Resume") ||
              (type == AIJobTypes.ProcessScreeningRun && entity == "ScreeningRun")))
            throw new InvalidOperationException("Only owned golden-path work is permitted");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var claimed = await db.AIProcessingJobs.FromSqlInterpolated($"""
            UPDATE public.ai_processing_jobs SET status='Processing', claim_token={token}, claimed_at=NOW(), updated_at=NOW()
            WHERE id=(SELECT id FROM public.ai_processing_jobs
              WHERE status='Pending' AND job_type={type} AND entity_type={entity}
              AND ((entity_type='Job' AND entity_id={owned.JobId})
                OR (entity_type='Resume' AND entity_id IN (SELECT id FROM public.resumes WHERE job_id={owned.JobId}))
                OR (entity_type='ScreeningRun' AND entity_id IN (SELECT id FROM public.screening_runs WHERE job_id={owned.JobId})))
              ORDER BY created_at,id FOR UPDATE SKIP LOCKED LIMIT 1) RETURNING *
            """).AsNoTracking().ToListAsync(ct);
        var job = claimed.SingleOrDefault();
        if (job?.EntityType == AIProcessingEntityType.Resume)
            await db.Resumes.Where(x => x.Id == job.EntityId && x.ParsingStatus == ResumeParsingStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ParsingStatus, ResumeParsingStatus.Processing), ct);
        if (job?.EntityType == AIProcessingEntityType.ScreeningRun)
            await db.ScreeningRuns.Where(x => x.Id == job.EntityId && x.Status == ScreeningRunStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ScreeningRunStatus.Processing), ct);
        await tx.CommitAsync(ct);
        return job;
    }

    public async Task FailJobAsync(Guid id, string token, string error, CancellationToken ct)
    {
        var row = await db.AIProcessingJobs.AsNoTracking().SingleAsync(x => x.Id == id, ct);
        var allowed = row.EntityType switch
        {
            AIProcessingEntityType.Job => row.EntityId == owned.JobId,
            AIProcessingEntityType.Resume => await db.Resumes.AnyAsync(x => x.Id == row.EntityId && x.JobId == owned.JobId, ct),
            AIProcessingEntityType.ScreeningRun => await db.ScreeningRuns.AnyAsync(x => x.Id == row.EntityId && x.JobId == owned.JobId, ct),
            _ => false
        };
        if (!allowed) throw new InvalidOperationException("Failure transition outside owned Job refused");
        await Real.FailJobAsync(id, token, error, ct);
    }

    public Task RecoverStaleJobsAsync(CancellationToken ct) =>
        throw new InvalidOperationException("Broad stale recovery is forbidden in retained-data acceptance");
}

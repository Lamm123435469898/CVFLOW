using CVFlow.Application.Jobs;
using CVFlow.Domain.Constants;
using CVFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Persistence.Queries;

public sealed class RecruiterWorkspaceStore(CVFlowDbContext db) : IRecruiterWorkspaceStore
{
    public async Task<ManagedJobPage> ListJobsAsync(Guid actorId, bool admin, int page, CancellationToken ct)
    {
        const int size = 20;
        var rows = await db.Jobs.AsNoTracking().Where(j => admin || j.CreatedBy == actorId)
            .OrderBy(j => j.Title).ThenBy(j => j.Id).Skip((page - 1) * size).Take(size + 1)
            .Select(j => new { j.Id, j.Title, j.Department, j.Status }).ToListAsync(ct);
        return new(rows.Take(size).Select(j => new ManagedJob(j.Id, j.Title, j.Department, j.Status.ToString())).ToList(), page, rows.Count > size);
    }

    public async Task<IReadOnlyList<ManagedResume>> ListResumesAsync(Guid jobId, CancellationToken ct)
    {
        var rows = await db.Resumes.AsNoTracking().Where(r => r.JobId == jobId).OrderBy(r => r.Id).Take(200)
            .Select(r => new { r.Id, r.FileName, r.CandidateId, r.ParsingStatus }).ToListAsync(ct);
        return rows.Select(r => new ManagedResume(r.Id, r.FileName, r.CandidateId, r.ParsingStatus.ToString())).ToList();
    }

    public async Task<JobProcessingView> ProcessingAsync(Guid jobId, CancellationToken ct)
    {
        var runs = await db.ScreeningRuns.AsNoTracking().Where(r => r.JobId == jobId)
            .OrderByDescending(r => r.RequirementVersion).ThenBy(r => r.Id).Take(50)
            .Select(r => new { r.Id, r.RequirementVersion, r.Status }).ToListAsync(ct);
        // created_at belongs to canonical DDL but intentionally has no entity property.
        var analysis = await db.AIProcessingJobs.FromSqlInterpolated($@"
            SELECT * FROM ai_processing_jobs WHERE entity_id = {jobId}
            AND entity_type = 'Job' AND job_type = {AIJobTypes.AnalyzeJobDescription}
            ORDER BY created_at DESC, id DESC LIMIT 5").AsNoTracking().ToListAsync(ct);
        return new(runs.Select(r => new ManagedRun(r.Id, r.RequirementVersion, r.Status.ToString())).ToList(),
            analysis.Select(j => new ProcessingSummary(j.JobType, j.Status.ToString())).ToList());
    }

    public async Task<ManagedResumePage> ResumePageAsync(Guid jobId, int page, CancellationToken ct)
    {
        const int size = 20;
        var rows = await db.Database.SqlQuery<ManagedResume>($@"
            SELECT id AS ""Id"", file_name AS ""FileName"", candidate_id AS ""CandidateId"", parsing_status AS ""ParsingStatus""
            FROM public.resumes WHERE job_id = {jobId}
            ORDER BY created_at DESC, id DESC LIMIT {size + 1} OFFSET {(page - 1) * size}")
            .ToListAsync(ct);
        return new(rows.Take(size).ToList(), page, rows.Count > size);
    }

    public async Task<ManagedRunPage> RunPageAsync(Guid jobId, int page, CancellationToken ct)
    {
        const int size = 20;
        // Canonical created_at is not mapped on ScreeningRun. Keep parameters bound and
        // order by creation, not requirement version/random GUID, so newest runs are reachable.
        var rows = await db.Database.SqlQuery<ManagedRun>($@"
            SELECT id AS ""Id"", requirement_version AS ""RequirementVersion"", status AS ""Status""
            FROM public.screening_runs WHERE job_id = {jobId}
            ORDER BY created_at DESC, id DESC LIMIT {size + 1} OFFSET {(page - 1) * size}")
            .ToListAsync(ct);
        return new(rows.Take(size).ToList(), page, rows.Count > size);
    }

    public Task<ResumeFileMetadata?> ResumeAsync(Guid jobId, Guid resumeId, CancellationToken ct) =>
        db.Resumes.AsNoTracking().Where(r => r.JobId == jobId && r.Id == resumeId)
            .Select(r => new ResumeFileMetadata(r.Id, r.FileName, r.StorageKey)).SingleOrDefaultAsync(ct);
}

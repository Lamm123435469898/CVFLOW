using System.Text.Json;
using CVFlow.Application.Marketplace;
using CVFlow.Domain.Constants;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using CVFlow.Application.Auth;

namespace CVFlow.Infrastructure.Marketplace;

public sealed class MarketplaceStore : IMarketplaceStore
{
    private readonly CVFlowDbContext db;
    private readonly AccountActionOptions accountOptions;
    public MarketplaceStore(CVFlowDbContext db, AccountActionOptions? accountOptions = null)
    { this.db = db; this.accountOptions = accountOptions ?? new(); }
    private IQueryable<JobPublication> Visible() =>
        db.JobPublications.AsNoTracking().Where(p => p.IsPublic &&
            db.Jobs.Any(j => j.Id == p.JobId && j.Status == JobStatus.Published));
    private static PublicJob Snapshot(JobPublication p) => JsonSerializer.Deserialize<PublicJob>(p.SnapshotJson)!;
    public async Task<PublicJobPage> ListAsync(string? query, int page, CancellationToken ct)
    {
        var rows = Visible();
        if (!string.IsNullOrWhiteSpace(query)) rows = rows.Where(p => p.SnapshotJson.ToLower().Contains(query.ToLower()));
        var found = await rows.OrderByDescending(p => p.PublishedAt).ThenBy(p => p.JobId)
            .Skip((page - 1) * 20).Take(21).ToListAsync(ct);
        return new(found.Take(20).Select(Snapshot).ToList(), page, found.Count > 20);
    }
    public async Task<PublicJob?> PublicJobAsync(Guid jobId, CancellationToken ct)
    {
        var publication = await Visible().SingleOrDefaultAsync(p => p.JobId == jobId, ct);
        return publication == null ? null : Snapshot(publication);
    }
    private async Task<Job> LockJobAsync(Guid id, CancellationToken ct) =>
        (await db.Jobs.FromSqlInterpolated($"SELECT * FROM public.jobs WHERE id = {id} FOR UPDATE").ToListAsync(ct))
            .SingleOrDefault() ?? throw new MarketplaceException(404, "Không tìm thấy Job.");
    public async Task<PublicJob> PublishAsync(Guid jobId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var job = await LockJobAsync(jobId, ct);
        if (job.Status != JobStatus.Published || string.IsNullOrWhiteSpace(job.Description))
            throw new MarketplaceException(409, "Job phải ở trạng thái Published và có JD.");
        var version = await db.JobRequirements.Where(r => r.JobId == jobId).MaxAsync(r => (int?)r.Version, ct);
        var requirements = await db.JobRequirements.Where(r => r.JobId == jobId && r.Version == version)
            .OrderBy(r => r.Id).ToListAsync(ct);
        if (requirements.Count == 0 || requirements.Any(r => !r.IsConfirmed))
            throw new MarketplaceException(409, "Cần xác nhận phiên bản tiêu chí mới nhất trước khi công khai.");
        try
        {
            CVFlow.Application.Jobs.RecruitmentInputLimits.Description(job.Description, required: true);
            CVFlow.Application.Jobs.RecruitmentInputLimits.Requirements(requirements.Select(r => ((string?)r.Category, (string?)r.Requirement, r.EvaluationRule?.Value)));
        }
        catch (CVFlow.Application.Exceptions.RecruitmentInputException ex)
        { throw new MarketplaceException(409, ex.Message); }
        var row = await db.JobPublications.SingleOrDefaultAsync(p => p.JobId == jobId, ct);
        if (row == null) { row = new() { Id = Guid.NewGuid(), JobId = jobId }; db.JobPublications.Add(row); }
        row.Revision++; row.IsPublic = true; row.PublishedAt = DateTimeOffset.UtcNow;
        var snapshot = new PublicJob(jobId, job.Title, job.Department, job.Description, version!.Value, row.Revision,
            row.PublishedAt, requirements.Select(r => new PublicRequirement(r.Id, r.Category, r.Requirement,
                r.IsHardRequirement, r.EvaluationRule?.Type, r.EvaluationRule?.Operator, r.EvaluationRule?.Value)).ToList());
        row.SnapshotJson = JsonSerializer.Serialize(snapshot);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return snapshot;
    }
    public async Task UnpublishAsync(Guid jobId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockJobAsync(jobId, ct);
        var row = await db.JobPublications.SingleOrDefaultAsync(p => p.JobId == jobId, ct);
        if (row != null) { row.IsPublic = false; await db.SaveChangesAsync(ct); }
        await tx.CommitAsync(ct);
    }
    public async Task<Guid> CloneAsync(Guid jobId, Guid actorId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockJobAsync(jobId, ct);
        var source = await PublicJobAsync(jobId, ct) ?? throw new MarketplaceException(404, "Tin không còn công khai.");
        var clone = new Job(Guid.NewGuid(), source.Title) { CreatedBy = actorId,
            Department = source.Department, Description = source.Description };
        db.Jobs.Add(clone);
        foreach (var r in source.Requirements)
        {
            var copied = new JobRequirement(Guid.NewGuid(), clone.Id, r.Category, r.Requirement);
            copied.SetConfiguration(r.IsHardRequirement, r.RuleType == null ? null :
                new CVFlow.Domain.ValueObjects.EvaluationRule(r.RuleType, r.RuleOperator!, r.RuleValue!));
            db.JobRequirements.Add(copied); // deliberately unconfirmed
        }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return clone.Id;
    }
    public async Task SaveCheckAsync(PrivateCvCheck check, CancellationToken ct)
    {
        db.PrivateCvChecks.Add(check);
        await db.SaveChangesAsync(ct);
    }
    public Task<PrivateCvCheck?> CheckAsync(Guid id, Guid userId, CancellationToken ct) =>
        db.PrivateCvChecks.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct);
    public async Task<IReadOnlyList<PrivateCvCheck>> ChecksAsync(Guid userId, CancellationToken ct) =>
        await db.PrivateCvChecks.AsNoTracking().Where(c => c.UserId == userId)
            .OrderByDescending(c => c.CreatedAt).Take(100).ToListAsync(ct);
    public async Task<PrivateCheckRecordsPage> ChecksPageAsync(Guid userId, int page, CancellationToken ct)
    {
        const int size = 20;
        var rows = await db.PrivateCvChecks.AsNoTracking().Where(c => c.UserId == userId)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Skip((page - 1) * size).Take(size + 1).ToListAsync(ct);
        return new(rows.Take(size).ToList(), page, rows.Count > size);
    }
    public async Task<ApplicationView> ApplyAsync(PrivateCvCheck check, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockJobAsync(check.JobId, ct); // serializes publish/close/application transitions on this Job
        var existing = await db.JobApplications.AsNoTracking()
            .SingleOrDefaultAsync(a => a.UserId == check.UserId && a.JobId == check.JobId, ct);
        if (existing != null) return View(existing);
        var current = await PublicJobAsync(check.JobId, ct);
        ApplicationPolicy.RequireCurrentPublication(check, current);
        var resume = new Resume(Guid.NewGuid(), check.JobId, null, check.FileName, check.StorageKey, check.FileHash);
        var queued = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Resume, resume.Id, AIJobTypes.ProcessResume, "{}");
        // PostgreSQL timestamps retain microseconds, not .NET's 100ns ticks. Normalize before
        // the first receipt so a fresh-context idempotent retry returns the same timestamp.
        var consentedAt = DateTimeOffset.UtcNow;
        consentedAt = consentedAt.AddTicks(-(consentedAt.Ticks % 10));
        var application = new JobApplication { Id = Guid.NewGuid(), JobId = check.JobId, UserId = check.UserId,
            CheckId = check.Id, ResumeId = resume.Id, PublicationRevision = check.PublicationRevision,
            ConsentedAt = consentedAt };
        db.Resumes.Add(resume); db.AIProcessingJobs.Add(queued); db.JobApplications.Add(application);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return View(application);
    }
    public async Task<IReadOnlyList<ApplicationView>> ApplicationsAsync(Guid userId, CancellationToken ct) =>
        (await db.JobApplications.AsNoTracking().Where(a => a.UserId == userId)
            .OrderByDescending(a => a.ConsentedAt).Take(100).ToListAsync(ct)).Select(View).ToList();
    public async Task<ApplicationPage> ApplicationsPageAsync(Guid userId, int page, CancellationToken ct)
    {
        const int size = 20;
        var rows = await db.JobApplications.AsNoTracking().Where(a => a.UserId == userId)
            .OrderByDescending(a => a.ConsentedAt).ThenByDescending(a => a.Id)
            .Skip((page - 1) * size).Take(size + 1).ToListAsync(ct);
        return new(rows.Take(size).Select(View).ToList(), page, rows.Count > size);
    }
    public async Task<IReadOnlyList<RecruiterApplicationView>> RecruiterApplicationsAsync(Guid jobId, CancellationToken ct)
    {
        // Keep ordering/limiting relational; enum formatting belongs after materialization.
        var rows = await db.JobApplications.AsNoTracking().Where(a => a.JobId == jobId)
            .Join(db.Resumes, a => a.ResumeId, r => r.Id, (a, r) => new { a.Id, ResumeId = r.Id, r.ParsingStatus, a.ConsentedAt })
            .OrderByDescending(a => a.ConsentedAt).ThenBy(a => a.Id).Take(100).ToListAsync(ct);
        return rows.Select(a => new RecruiterApplicationView(a.Id, a.ResumeId, a.ParsingStatus.ToString(), a.ConsentedAt)).ToList();
    }
    public async Task<bool> RegisterCandidateAsync(User user, CancellationToken ct)
    {
        // Match normalized login while preserving legacy email spelling without bulk updates.
        if (await db.Users.AnyAsync(u => u.Email.ToLower() == user.Email, ct)) return false;
        db.Users.Add(user);
        await using var tx = accountOptions.Enabled ? await db.Database.BeginTransactionAsync(ct) : null;
        try
        {
            await db.SaveChangesAsync(ct);
            if (accountOptions.Enabled)
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO public.account_verification(user_id,email_snapshot) VALUES ({user.Id},{user.Email})", ct);
                await tx!.CommitAsync(ct);
            }
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        { db.Entry(user).State = EntityState.Detached; return false; }
    }
    private static ApplicationView View(JobApplication a) => new(a.Id, a.JobId, a.ResumeId, a.ConsentedAt);
}

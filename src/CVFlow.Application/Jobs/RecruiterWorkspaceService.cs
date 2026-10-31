using CVFlow.Application.Auth;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Resumes;

namespace CVFlow.Application.Jobs;

public sealed record ManagedJob(Guid Id, string Title, string? Department, string Status);
public sealed record ManagedJobPage(IReadOnlyList<ManagedJob> Items, int Page, bool HasMore);
public sealed record ManagedResume(Guid Id, string FileName, Guid? CandidateId, string ParsingStatus);
public sealed record ManagedResumePage(IReadOnlyList<ManagedResume> Items, int Page, bool HasMore);
public sealed record ManagedRun(Guid Id, int RequirementVersion, string Status);
public sealed record ManagedRunPage(IReadOnlyList<ManagedRun> Items, int Page, bool HasMore);
public sealed record ProcessingSummary(string JobType, string Status);
public sealed record JobProcessingView(IReadOnlyList<ManagedRun> Runs, IReadOnlyList<ProcessingSummary> Analysis);
// StorageKey never leaves Application/Infrastructure; clients supply only Job/Resume IDs.
public sealed record ResumeFileMetadata(Guid Id, string FileName, string StorageKey);
public sealed record ResumeDownload(Stream Content, string FileName, string ContentType);

public interface IRecruiterWorkspaceStore
{
    Task<ManagedJobPage> ListJobsAsync(Guid actorId, bool admin, int page, CancellationToken ct);
    Task<IReadOnlyList<ManagedResume>> ListResumesAsync(Guid jobId, CancellationToken ct);
    Task<ManagedResumePage> ResumePageAsync(Guid jobId, int page, CancellationToken ct);
    Task<ManagedRunPage> RunPageAsync(Guid jobId, int page, CancellationToken ct);
    Task<JobProcessingView> ProcessingAsync(Guid jobId, CancellationToken ct);
    Task<ResumeFileMetadata?> ResumeAsync(Guid jobId, Guid resumeId, CancellationToken ct);
}

public sealed class RecruiterWorkspaceService(IJobAccessAuthorizer access, ICurrentUser user,
    IRecruiterWorkspaceStore store, IFileStorage files)
{
    public Task<ManagedJobPage> ListJobsAsync(int page, CancellationToken ct)
    {
        var actor = access.RequireRecruitmentActor();
        return store.ListJobsAsync(actor, user.IsInRole("Admin"), Math.Clamp(page, 1, 10000), ct);
    }

    public async Task<IReadOnlyList<ManagedResume>> ResumesAsync(Guid jobId, CancellationToken ct)
    {
        await access.RequireJobAccessAsync(jobId, ct);
        return await store.ListResumesAsync(jobId, ct);
    }

    public async Task<JobProcessingView> ProcessingAsync(Guid jobId, CancellationToken ct)
    {
        await access.RequireJobAccessAsync(jobId, ct);
        return await store.ProcessingAsync(jobId, ct);
    }

    public async Task<ManagedResumePage> ResumePageAsync(Guid jobId, int page, CancellationToken ct)
    {
        await access.RequireJobAccessAsync(jobId, ct);
        return await store.ResumePageAsync(jobId, Math.Clamp(page, 1, 10000), ct);
    }

    public async Task<ManagedRunPage> RunPageAsync(Guid jobId, int page, CancellationToken ct)
    {
        await access.RequireJobAccessAsync(jobId, ct);
        return await store.RunPageAsync(jobId, Math.Clamp(page, 1, 10000), ct);
    }

    public async Task<ResumeDownload> DownloadAsync(Guid jobId, Guid resumeId, CancellationToken ct)
    {
        await access.RequireJobAccessAsync(jobId, ct);
        var resume = await store.ResumeAsync(jobId, resumeId, ct);
        if (resume == null || resume.Id != resumeId) throw NotFound();
        var extension = Path.GetExtension(resume.FileName).ToLowerInvariant();
        if (extension is not (".pdf" or ".docx")) throw NotFound();
        Stream content;
        try { content = await files.OpenReadAsync(resume.StorageKey, ct); }
        catch (FileNotFoundException) { throw NotFound(); }
        catch (DirectoryNotFoundException) { throw NotFound(); }
        var name = ResumeFileName.Sanitize(resume.FileName);
        return new(content, name,
            extension == ".pdf" ? "application/pdf" : "application/vnd.openxmlformats-officedocument.wordprocessingml.document");
    }

    private static RecruitmentAccessException NotFound() => new(RecruitmentAccessFailure.ResourceNotFound);
}

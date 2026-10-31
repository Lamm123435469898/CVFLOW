using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Jobs;
using CVFlow.Application.Marketplace;
using CVFlow.Application.Resumes.Models;
using CVFlow.Domain.Constants;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CVFlow.Application.Resumes;

public interface IUploadResumeService
{
    Task<List<UploadResumeResult>?> UploadAsync(Guid jobId, IEnumerable<UploadResumeRequest> requests, CancellationToken cancellationToken);
}

// This rejection is emitted only before persistence has started. Other failures have uncertain outcome.
public sealed class ResumeUploadRejectedException : Exception
{
    public ResumeUploadRejectedException() : base("Job cannot accept new CVs.") { }
}

public class UploadResumeService(IJobRepository jobs, IFileStorage files, IResumePersistence persistence,
    IJobAccessAuthorizer access, ILogger<UploadResumeService> logger) : IUploadResumeService
{
    public const int MaxFiles = 10;
    public async Task<List<UploadResumeResult>?> UploadAsync(Guid jobId, IEnumerable<UploadResumeRequest> requests, CancellationToken ct)
    {
        await access.RequireJobAccessAsync(jobId, ct);
        var job = await jobs.GetByIdAsync(jobId, ct);
        if (job == null) return null;
        var bounded = requests.Take(MaxFiles + 1).ToList();
        if (bounded.Count is < 1 or > MaxFiles) throw new ArgumentException("Upload 1 to 10 CV files per request.");
        if (job.Status == JobStatus.Closed)
            return bounded.Select(r => Rejected(r, "Closed Job cannot accept new CVs.")).ToList();
        var results = new List<UploadResumeResult>();
        foreach (var request in bounded)
        {
            ct.ThrowIfCancellationRequested();
            if (request.Content == null) { results.Add(Rejected(request, "File is missing.")); continue; }
            MemoryStream validated;
            try { validated = await CvUploadGuard.ReadAsync(request.Content, request.OriginalFileName, ct); }
            catch (MarketplaceException ex) { results.Add(Rejected(request, ex.Message)); continue; }
            using (validated)
            {
                StoredFileResult stored;
                try { stored = await files.SaveFileAsync(validated, Path.GetExtension(request.OriginalFileName).ToLowerInvariant(), ct); }
                catch (OperationCanceledException) { throw; }
                catch { logger.LogWarning("CV storage failed before persistence."); results.Add(Rejected(request, "Failed to save file.")); continue; }
                if (ct.IsCancellationRequested)
                {
                    // The storage operation returned its key, but persistence has
                    // never started. Only this acknowledged owned file is safe to clean.
                    await CleanupOwnedFileAsync(stored.StorageKey);
                    ct.ThrowIfCancellationRequested();
                }
                var name = ResumeFileName.Sanitize(request.OriginalFileName);
                var resume = new Resume(Guid.NewGuid(), jobId, null, name, stored.StorageKey, stored.FileHash);
                var queued = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Resume, resume.Id, AIJobTypes.ProcessResume, "{}");
                try
                {
                    await persistence.CreateResumeAndJobAsync(resume, queued, ct);
                    ct.ThrowIfCancellationRequested(); // May have committed; catch below retains the file.
                    results.Add(new() { OriginalFileName = name, Accepted = true, ResumeId = resume.Id,
                        ProcessingJobId = queued.Id, ParsingStatus = resume.ParsingStatus.ToString() });
                }
                catch (ResumeUploadRejectedException)
                {
                    // Known pre-write rejection only. Use a fresh bounded cleanup token, never retry DB here.
                    await CleanupOwnedFileAsync(stored.StorageKey);
                    results.Add(Rejected(request, "Job no longer accepts new CVs."));
                }
                catch (OperationCanceledException) { throw; } // May have committed: preserve the referenced file.
                catch
                {
                    logger.LogWarning("CV persistence outcome uncertain for resume {ResumeId}; file retained for reconciliation.", resume.Id);
                    results.Add(Rejected(request, "Persistence outcome uncertain; refresh the CV list before retrying.", unconfirmed: true));
                }
            }
        }
        return results;
    }
    private static UploadResumeResult Rejected(UploadResumeRequest request, string error, bool unconfirmed = false) =>
        new() { OriginalFileName = ResumeFileName.Sanitize(request.OriginalFileName), Accepted = false, Error = error, OutcomeUnconfirmed = unconfirmed };
    private async Task CleanupOwnedFileAsync(string key)
    {
        using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try { await files.DeleteFileAsync(key, cleanup.Token); }
        catch { logger.LogWarning("Rejected CV needs owned-file reconciliation."); }
    }
}

using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Persistence.Repositories;

public class ResumePersistence : IResumePersistence
{
    private readonly CVFlowDbContext _context;

    public ResumePersistence(CVFlowDbContext context)
    {
        _context = context;
    }

    public async Task CreateResumeAndJobAsync(Resume resume, AIProcessingJob job, CancellationToken cancellationToken)
    {
        // Infrastructure owns the specialized transaction boundary
        var strategy = _context.Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            // Serialize with Job close/update before inserting a Resume or queue item.
            var parent = (await _context.Jobs.FromSqlInterpolated(
                $"SELECT * FROM jobs WHERE id = {resume.JobId} FOR UPDATE")
                .AsNoTracking().ToListAsync(cancellationToken)).SingleOrDefault();
            if (parent == null || parent.Status == CVFlow.Domain.Enums.JobStatus.Closed)
                throw new CVFlow.Application.Resumes.ResumeUploadRejectedException();

            await _context.Resumes.AddAsync(resume, cancellationToken);
            await _context.AIProcessingJobs.AddAsync(job, cancellationToken);
            
            await _context.SaveChangesAsync(cancellationToken);
            
            await transaction.CommitAsync(cancellationToken);
        });
    }

    public async Task CompleteResumeProcessingAsync(System.Guid aiProcessingJobId, string claimToken, Resume updatedResume, Candidate newCandidate, System.Collections.Generic.IReadOnlyList<ResumeEmbedding> embeddings, CancellationToken cancellationToken)
    {
        var strategy = _context.Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            // 1. Verify Job Ownership and Update atomically
            var updatedRows = await _context.AIProcessingJobs
                .Where(j => j.Id == aiProcessingJobId && j.ClaimToken == claimToken && j.Status == CVFlow.Domain.Enums.AIProcessingJobStatus.Processing)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(j => j.Status, CVFlow.Domain.Enums.AIProcessingJobStatus.Completed)
                    .SetProperty(j => j.ClaimToken, (string?)null), 
                    cancellationToken);

            if (updatedRows != 1)
            {
                throw new CVFlow.Application.Exceptions.ConcurrencyConflictException($"Ownership lost or job not found for JobId: {aiProcessingJobId}");
            }

            // 2. Insert Candidate
            await _context.Candidates.AddAsync(newCandidate, cancellationToken);
            
            // 3. Update Resume
            _context.Resumes.Update(updatedResume);

            // 4. Persist Embeddings (Atomic Replacement)
            if (embeddings != null && embeddings.Count > 0)
            {
                await _context.ResumeEmbeddings
                    .Where(e => e.ResumeId == updatedResume.Id)
                    .ExecuteDeleteAsync(cancellationToken);
                
                await _context.ResumeEmbeddings.AddRangeAsync(embeddings, cancellationToken);
            }

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    public async Task<bool> ExistsByFileHashAsync(string fileHash, CancellationToken cancellationToken)
    {
        return await _context.Resumes.AnyAsync(r => r.FileHash == fileHash, cancellationToken);
    }
}

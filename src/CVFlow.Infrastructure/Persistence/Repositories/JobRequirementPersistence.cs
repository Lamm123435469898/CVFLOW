using CVFlow.Application.AI.Models;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CVFlow.Infrastructure.Persistence.Repositories;

public class JobRequirementPersistence : IJobRequirementPersistence
{
    private readonly CVFlowDbContext _context;

    public JobRequirementPersistence(CVFlowDbContext context)
    {
        _context = context;
    }

    public async Task CompleteJobAndSaveRequirementsAsync(
        Guid processingJobId,
        Guid jobId,
        string claimToken,
        string? expectedDescription,
        IReadOnlyList<ExtractedJobRequirementDto> requirements,
        CancellationToken cancellationToken)
    {
        CVFlow.Application.Jobs.RecruitmentInputLimits.Requirements(requirements.Select(r => ((string?)r.Category, (string?)r.Requirement, (string?)null)));
        await using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            // 1. Lock the parent jobs row
            var lockSql = "SELECT * FROM jobs WHERE id = {0} FOR UPDATE";
            var lockedJobs = await _context.Jobs
                .FromSqlRaw(lockSql, jobId)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            if (!lockedJobs.Any())
            {
                // Job was deleted or doesn't exist — rollback and return silently
                return;
            }

            // Worker scope may already track the pre-provider Job. Compare against the
            // freshly locked database row so old JD output cannot become current criteria.
            if (!string.Equals(lockedJobs.Single().Description, expectedDescription, StringComparison.Ordinal))
                throw new CVFlow.Application.Exceptions.ConcurrencyConflictException("Job description changed during analysis. Reanalyze the current JD.");

            // 2. Only AFTER acquiring parent Job lock: read MAX(version)
            var maxVersion = await _context.JobRequirements
                .Where(r => r.JobId == jobId)
                .MaxAsync(r => (int?)r.Version, cancellationToken);

            var newVersion = (maxVersion ?? 0) + 1;

            // 3. Insert ENTIRE requirement set
            var entities = requirements.Select(r => {
                var newReq = new JobRequirement(
                    Guid.NewGuid(),
                    jobId,
                    r.Category,
                    r.Requirement,
                    newVersion
                );
                newReq.SetConfiguration(r.IsHardRequirement, null);
                newReq.IsConfirmed = false; // Must be false per BR-02
                return newReq;
            }).ToList();

            await _context.JobRequirements.AddRangeAsync(entities, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            // 4. Conditionally finalize AIProcessingJob — ownership check via atomic UPDATE
            var finalizeSql = @"
                UPDATE ai_processing_jobs
                SET status = 'Completed', claim_token = NULL, claimed_at = NULL, updated_at = NOW()
                WHERE id = {0}
                  AND entity_id = {1}
                  AND entity_type = 'Job'
                  AND job_type = 'AnalyzeJobDescription'
                  AND status = 'Processing'
                  AND claim_token = {2}";

            var rowsAffected = await _context.Database.ExecuteSqlRawAsync(
                finalizeSql,
                new object[] { processingJobId, jobId, claimToken }, cancellationToken);

            if (rowsAffected == 0)
            {
                // Worker lost ownership — rollback everything committed above
                return;
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            // Exception path owns explicit rollback once. Silent returns rely on disposal.
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyList<JobRequirement>> GetLatestRequirementsAsync(
        Guid jobId,
        CancellationToken cancellationToken)
    {
        // 1. Get max version
        var maxVersion = await _context.JobRequirements
            .Where(r => r.JobId == jobId)
            .MaxAsync(r => (int?)r.Version, cancellationToken);

        if (maxVersion == null)
        {
            return Array.Empty<JobRequirement>();
        }

        // 2. Load requirements for max version
        return await _context.JobRequirements
            .Where(r => r.JobId == jobId && r.Version == maxVersion.Value)
            .OrderBy(r => r.Category).ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task SaveEditedVersionAsync(
        Guid jobId,
        int baseVersion,
        IReadOnlyList<JobRequirement> newRequirements,
        CancellationToken cancellationToken)
    {
        using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            // 1. Lock the parent Job row
            var lockSql = "SELECT * FROM jobs WHERE id = {0} FOR UPDATE";
            var lockedJobs = await _context.Jobs
                .FromSqlRaw(lockSql, jobId)
                .ToListAsync(cancellationToken);

            if (!lockedJobs.Any())
            {
                // Throw — catch block handles the single rollback
                throw new CVFlow.Application.Exceptions.ConcurrencyConflictException($"Job {jobId} not found or deleted.");
            }

            // 2. Validate max version
            var maxVersion = await _context.JobRequirements
                .Where(r => r.JobId == jobId)
                .MaxAsync(r => (int?)r.Version, cancellationToken);

            var currentMaxVersion = maxVersion ?? 0;
            if (currentMaxVersion != baseVersion)
            {
                // Throw — catch block handles the single rollback
                throw new CVFlow.Application.Exceptions.ConcurrencyConflictException($"Stale base version. Expected {currentMaxVersion}, got {baseVersion}.");
            }

            // 3. Insert new version
            var newVersion = currentMaxVersion + 1;

            var entities = newRequirements.Select(r => {
                var newReq = new JobRequirement(
                    Guid.NewGuid(),
                    jobId,
                    r.Category,
                    r.Requirement,
                    newVersion
                );
                newReq.SetConfiguration(r.IsHardRequirement, r.EvaluationRule);
                newReq.IsConfirmed = false; // Must be false per rules for Edit
                return newReq;
            }).ToList();

            await _context.JobRequirements.AddRangeAsync(entities, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            // Single rollback point — handles all exception paths
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task ConfirmVersionAsync(
        Guid jobId,
        int baseVersion,
        CancellationToken cancellationToken)
    {
        using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            // 1. Lock the parent Job row
            var lockSql = "SELECT * FROM jobs WHERE id = {0} FOR UPDATE";
            var lockedJobs = await _context.Jobs
                .FromSqlRaw(lockSql, jobId)
                .ToListAsync(cancellationToken);

            if (!lockedJobs.Any())
            {
                // Throw — catch block handles the single rollback
                throw new CVFlow.Application.Exceptions.ConcurrencyConflictException($"Job {jobId} not found or deleted.");
            }

            // 2. Validate max version
            var maxVersion = await _context.JobRequirements
                .Where(r => r.JobId == jobId)
                .MaxAsync(r => (int?)r.Version, cancellationToken);

            var currentMaxVersion = maxVersion ?? 0;
            if (currentMaxVersion != baseVersion)
            {
                // Throw — catch block handles the single rollback
                throw new CVFlow.Application.Exceptions.ConcurrencyConflictException($"Stale base version. Expected {currentMaxVersion}, got {baseVersion}.");
            }

            if (currentMaxVersion == 0)
            {
                // Throw — catch block handles the single rollback
                throw new InvalidOperationException("Cannot confirm requirements when none exist.");
            }

            // 3. Clone the exact snapshot for the baseVersion
            var baseRequirements = await _context.JobRequirements
                .Where(r => r.JobId == jobId && r.Version == baseVersion)
                .AsNoTracking() // Ensure we don't track the loaded entities to avoid conflicts
                .ToListAsync(cancellationToken);

            // 4. Create new version with IsConfirmed = true
            var newVersion = currentMaxVersion + 1;
            var entities = baseRequirements.Select(r => {
                var newReq = new JobRequirement(
                    Guid.NewGuid(),
                    jobId,
                    r.Category,
                    r.Requirement,
                    newVersion
                );
                newReq.SetConfiguration(r.IsHardRequirement, r.EvaluationRule);
                newReq.IsConfirmed = true;
                return newReq;
            }).ToList();

            await _context.JobRequirements.AddRangeAsync(entities, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            // Single rollback point — handles all exception paths
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
    
    public async Task<IEnumerable<JobRequirement>> GetRequirementsByVersionAsync(
        Guid jobId,
        int version,
        CancellationToken cancellationToken = default)
    {
        return await _context.JobRequirements
            .Where(r => r.JobId == jobId && r.Version == version)
            .OrderBy(r => r.Category).ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
    }
}

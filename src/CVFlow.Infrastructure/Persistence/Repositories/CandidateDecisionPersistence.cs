using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Persistence.Repositories;

public class CandidateDecisionPersistence : ICandidateDecisionPersistence
{
    private readonly CVFlowDbContext _context;

    public CandidateDecisionPersistence(CVFlowDbContext context)
    {
        _context = context;
    }

    public async Task<CandidateDecision?> GetLatestDecisionAsync(Guid jobId, Guid candidateId, CancellationToken cancellationToken)
    {
        return await _context.CandidateDecisions
            .Where(d => d.JobId == jobId && d.CandidateId == candidateId)
            .OrderByDescending(d => EF.Property<DateTime>(d, "CreatedAt"))
            .ThenByDescending(d => d.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<CandidateDecision> RecordDecisionAsync(
        Guid jobId, 
        Guid candidateId, 
        Guid userId, 
        DecisionType decisionType, 
        string? notes, 
        string evidenceSnapshot, 
        CancellationToken cancellationToken)
    {
        using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            // 1. Lock candidate to serialize access for candidate decisions
            var lockSql = "SELECT * FROM candidates WHERE id = {0} FOR UPDATE";
            var locked = await _context.Candidates
                .FromSqlRaw(lockSql, candidateId)
                .ToListAsync(cancellationToken);
                
            if (!locked.Any()) 
            {
                // Silently rollback and throw exception if candidate does not exist
                await transaction.RollbackAsync(cancellationToken);
                throw new InvalidOperationException($"Candidate {candidateId} not found.");
            }

            // 2. Get latest decision
            var latest = await GetLatestDecisionAsync(jobId, candidateId, cancellationToken);

            if (latest != null && latest.DecisionType == decisionType)
            {
                // Consecutive identical decision is a NO-OP success
                await transaction.RollbackAsync(cancellationToken);
                return latest; 
            }

            // 3. Append new decision
            var newDecision = new CandidateDecision(Guid.NewGuid(), candidateId, jobId, userId, decisionType, evidenceSnapshot)
            {
                Notes = notes
            };

            _context.CandidateDecisions.Add(newDecision);
            await _context.SaveChangesAsync(cancellationToken);
            
            await transaction.CommitAsync(cancellationToken);
            return newDecision;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> HasCandidateBeenScreenedForJobAsync(Guid jobId, Guid candidateId, CancellationToken cancellationToken)
    {
        // Must have at least one ScreeningResult for a ScreeningRun of this Job
        return await _context.CandidateScreeningResults
            .Join(_context.ScreeningRuns, 
                  res => res.RunId, 
                  run => run.Id, 
                  (res, run) => new { res, run })
            .AnyAsync(x => x.res.CandidateId == candidateId && x.run.JobId == jobId && x.run.Status == ScreeningRunStatus.Completed, cancellationToken);
    }
}

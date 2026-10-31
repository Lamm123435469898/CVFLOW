using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Persistence.Repositories;

public class CandidateScreeningResultPersistence : ICandidateScreeningResultPersistence
{
    private readonly CVFlowDbContext _context;

    public CandidateScreeningResultPersistence(CVFlowDbContext context)
    {
        _context = context;
    }

    public async Task SaveScreeningResultAsync(
        CandidateScreeningResult result,
        IEnumerable<CandidateRequirementEvaluation> evaluations,
        IEnumerable<MatchEvidence> evidence,
        CancellationToken cancellationToken = default)
    {
        // Enforce per-candidate atomic transactional idempotency
        using var transaction = _context.Database.CurrentTransaction == null ? await _context.Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
            var existingResult = await _context.CandidateScreeningResults
                .FirstOrDefaultAsync(r => r.RunId == result.RunId && r.CandidateId == result.CandidateId, cancellationToken);

            Guid targetResultId;

            if (existingResult != null)
            {
                // Idempotent Update
                existingResult.HardRequirementResult = result.HardRequirementResult;
                existingResult.OverallScore = result.OverallScore;
                existingResult.Rank = result.Rank;
                targetResultId = existingResult.Id;

                // Replace evidence completely to prevent unique constraint violations on (result_id, job_requirement_id)
                var oldEvidence = await _context.MatchEvidence
                    .Where(m => m.ResultId == targetResultId)
                    .ToListAsync(cancellationToken);
                
                if (oldEvidence.Any())
                {
                    _context.MatchEvidence.RemoveRange(oldEvidence);
                }

                // Replace evaluations completely to prevent unique constraint violations
                var oldEvaluations = await _context.CandidateRequirementEvaluations
                    .Where(e => e.CandidateScreeningResultId == targetResultId)
                    .ToListAsync(cancellationToken);

                if (oldEvaluations.Any())
                {
                    _context.CandidateRequirementEvaluations.RemoveRange(oldEvaluations);
                }
            }
            else
            {
                // Insert New
                targetResultId = result.Id;
                _context.CandidateScreeningResults.Add(result);
            }

            foreach (var eval in evaluations)
            {
                var targetEval = eval;
                if (eval.CandidateScreeningResultId != targetResultId)
                {
                    targetEval = new CandidateRequirementEvaluation(
                        eval.Id,
                        targetResultId,
                        eval.JobRequirementId,
                        eval.Status
                    );
                }
                _context.CandidateRequirementEvaluations.Add(targetEval);
            }

            foreach (var item in evidence)
            {
                var targetEvidence = item;
                // Safely correct the foreign key if the caller used a newly generated result ID 
                // but a historical result ID was found.
                if (item.ResultId != targetResultId)
                {
                    targetEvidence = new MatchEvidence(
                        item.Id,
                        targetResultId,
                        item.JobRequirementId,
                        item.SemanticSimilarity,
                        item.EvidenceText,
                        item.SourceReference
                    );
                    targetEvidence.SetScore(item.Score);
                }
                _context.MatchEvidence.Add(targetEvidence);
            }

            await _context.SaveChangesAsync(cancellationToken);
            if (transaction != null) await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            if (transaction != null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task UpdateRanksAsync(
        Guid screeningRunId,
        IReadOnlyDictionary<Guid, int?> ranksByCandidateId,
        CancellationToken cancellationToken = default)
    {
        if (screeningRunId == Guid.Empty) throw new ArgumentException("ScreeningRunId cannot be empty.", nameof(screeningRunId));
        if (ranksByCandidateId == null) throw new ArgumentNullException(nameof(ranksByCandidateId));

        using var transaction = _context.Database.CurrentTransaction == null ? await _context.Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
            var existingResults = await _context.CandidateScreeningResults
                .Where(r => r.RunId == screeningRunId)
                .ToListAsync(cancellationToken);

            foreach (var existing in existingResults)
            {
                if (ranksByCandidateId.TryGetValue(existing.CandidateId, out var rank))
                {
                    existing.Rank = rank;
                }
                else
                {
                    existing.Rank = null;
                }
            }

            await _context.SaveChangesAsync(cancellationToken);
            if (transaction != null) await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            if (transaction != null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}

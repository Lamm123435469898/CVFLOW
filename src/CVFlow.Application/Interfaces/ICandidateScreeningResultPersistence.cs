using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;

namespace CVFlow.Application.Interfaces;

/// <summary>
/// Persistence contract for CandidateScreeningResult and its associated MatchEvidence.
/// </summary>
public interface ICandidateScreeningResultPersistence
{
    /// <summary>
    /// Atomically persists or updates the CandidateScreeningResult and replaces all associated MatchEvidence.
    /// This operation MUST be idempotent per candidate and wrapped in a single database transaction.
    /// </summary>
    Task SaveScreeningResultAsync(
        CandidateScreeningResult result,
        IEnumerable<CandidateRequirementEvaluation> evaluations,
        IEnumerable<MatchEvidence> evidence,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically updates ranks for candidates within the specified ScreeningRun.
    /// Only records belonging to the specified ScreeningRun will be updated.
    /// </summary>
    Task UpdateRanksAsync(
        System.Guid screeningRunId,
        IReadOnlyDictionary<System.Guid, int?> ranksByCandidateId,
        CancellationToken cancellationToken = default);
}

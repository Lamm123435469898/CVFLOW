using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;

namespace CVFlow.Application.Interfaces;

public interface IScreeningRunPersistence
{
    /// <summary>Commit the entire computed batch and final statuses under one verified claim transaction.</summary>
    Task CompleteScreeningBatchAsync(Guid screeningRunId, Guid aiProcessingJobId, string claimToken,
        System.Collections.Generic.IReadOnlyList<ScreeningCandidateWrite> candidates, CancellationToken cancellationToken = default);
    Task SaveScreeningRunAndJobAsync(ScreeningRun screeningRun, AIProcessingJob aiProcessingJob, CancellationToken cancellationToken = default);
    Task CompleteScreeningRunAndJobAsync(Guid screeningRunId, Guid aiProcessingJobId, string claimToken, CancellationToken cancellationToken = default);
}

public sealed record ScreeningCandidateWrite(CandidateScreeningResult Result,
    System.Collections.Generic.IReadOnlyList<CandidateRequirementEvaluation> Evaluations,
    System.Collections.Generic.IReadOnlyList<MatchEvidence> Evidence);

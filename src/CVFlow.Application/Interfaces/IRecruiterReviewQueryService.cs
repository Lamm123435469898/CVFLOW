using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Screening.Models;

namespace CVFlow.Application.Interfaces;

public interface IRecruiterReviewQueryService
{
    Task<IReadOnlyList<ScreeningResultListItemDto>?> GetScreeningResultsAsync(Guid runId, CancellationToken cancellationToken = default);
    Task<ScreeningResultDetailDto?> GetScreeningResultDetailAsync(Guid runId, Guid candidateId, CancellationToken cancellationToken = default);
}

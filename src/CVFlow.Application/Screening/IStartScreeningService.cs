using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Screening.Models;

namespace CVFlow.Application.Screening;

public interface IStartScreeningService
{
    Task<StartScreeningResult?> StartScreeningAsync(Guid jobId, List<Guid>? explicitCandidateIds, CancellationToken cancellationToken = default);
}

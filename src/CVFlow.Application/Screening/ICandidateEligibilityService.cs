using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CVFlow.Application.Screening;

public interface ICandidateEligibilityService
{
    Task<List<Guid>> GetEligibleCandidateIdsAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<List<Guid>> ValidateAndGetEligibleCandidateIdsAsync(Guid jobId, List<Guid> candidateIds, CancellationToken cancellationToken = default);
}

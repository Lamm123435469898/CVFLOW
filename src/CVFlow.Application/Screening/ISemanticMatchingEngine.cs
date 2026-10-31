using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;

namespace CVFlow.Application.Screening;

public interface ISemanticMatchingEngine
{
    Task<List<RequirementSemanticMatch>> PerformSemanticMatchingAsync(
        Guid resumeId,
        IReadOnlyList<JobRequirement> requirements,
        CancellationToken cancellationToken);
}

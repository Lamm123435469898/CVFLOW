using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Jobs.Requirements.Models;
using CVFlow.Domain.Entities;

namespace CVFlow.Application.Jobs.Requirements;

public interface IJobRequirementService
{
    Task<JobRequirementSetDto?> GetLatestRequirementsAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<JobRequirementSetDto?> SaveEditedVersionAsync(Guid jobId, int baseVersion, IReadOnlyList<EditJobRequirementInput> newRequirements, CancellationToken cancellationToken = default);
    Task<JobRequirementSetDto?> ConfirmVersionAsync(Guid jobId, int baseVersion, CancellationToken cancellationToken = default);
    Task<IEnumerable<JobRequirement>> GetRequirementsByVersionAsync(Guid jobId, int version, CancellationToken cancellationToken = default);
}

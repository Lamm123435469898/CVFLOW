using CVFlow.Application.AI.Models;

namespace CVFlow.Application.Interfaces;

public interface IJobRequirementPersistence
{
    Task CompleteJobAndSaveRequirementsAsync(
        Guid processingJobId,
        Guid jobId,
        string claimToken,
        string? expectedDescription,
        IReadOnlyList<ExtractedJobRequirementDto> requirements,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CVFlow.Domain.Entities.JobRequirement>> GetLatestRequirementsAsync(
        Guid jobId, 
        CancellationToken cancellationToken);

    Task SaveEditedVersionAsync(
        Guid jobId,
        int baseVersion,
        IReadOnlyList<CVFlow.Domain.Entities.JobRequirement> newRequirements,
        CancellationToken cancellationToken);

    Task ConfirmVersionAsync(
        Guid jobId,
        int baseVersion,
        CancellationToken cancellationToken);
        
    Task<IEnumerable<CVFlow.Domain.Entities.JobRequirement>> GetRequirementsByVersionAsync(Guid jobId, int version, CancellationToken cancellationToken = default);
}

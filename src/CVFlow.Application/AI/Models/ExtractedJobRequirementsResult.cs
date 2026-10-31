namespace CVFlow.Application.AI.Models;

public sealed record ExtractedJobRequirementsResult(
    IReadOnlyList<ExtractedJobRequirementDto> Requirements);

namespace CVFlow.Application.AI.Models;

public sealed record ExtractedJobRequirementDto(
    string Category,
    string Requirement,
    bool IsHardRequirement);

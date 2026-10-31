using System;

namespace CVFlow.Application.Jobs.Requirements.Models;

public class JobRequirementDto
{
    public Guid Id { get; init; }
    public string Category { get; set; } = string.Empty;
    public string Requirement { get; set; } = string.Empty;
    public bool IsHardRequirement { get; set; }
    public EvaluationRuleDto? EvaluationRule { get; set; }
    public bool IsConfirmed { get; init; }
}

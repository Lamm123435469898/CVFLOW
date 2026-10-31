namespace CVFlow.Application.Jobs.Requirements.Models;

public class EditJobRequirementInput
{
    public string Category { get; set; } = string.Empty;
    public string Requirement { get; set; } = string.Empty;
    public bool IsHardRequirement { get; set; }
    public EvaluationRuleDto? EvaluationRule { get; set; }
}

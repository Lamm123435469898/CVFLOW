using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CVFlow.Api.Models.Requirements;

public class EditJobRequirementsRequest
{
    public int BaseVersion { get; init; }
    [Required, MinLength(1), MaxLength(CVFlow.Application.Jobs.RecruitmentInputLimits.MaxRequirements)]
    public IReadOnlyList<EditJobRequirementItem> Requirements { get; set; } = Array.Empty<EditJobRequirementItem>();
}

public class EditJobRequirementItem
{
    [Required, MaxLength(100)]
    public string Category { get; set; } = string.Empty;
    [Required, MaxLength(CVFlow.Application.Jobs.RecruitmentInputLimits.MaxRequirementLength)]
    public string Requirement { get; set; } = string.Empty;
    public bool IsHardRequirement { get; set; }
    public CVFlow.Application.Jobs.Requirements.Models.EvaluationRuleDto? EvaluationRule { get; set; }
}

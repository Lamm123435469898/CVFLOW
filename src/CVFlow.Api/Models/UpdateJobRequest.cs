using System.ComponentModel.DataAnnotations;

namespace CVFlow.Api.Models;

public sealed class UpdateJobRequest
{
    [Required]
    [MaxLength(255)]
    public required string Title { get; init; }

    [MaxLength(100)]
    public string? Department { get; init; }

    [MaxLength(CVFlow.Application.Jobs.RecruitmentInputLimits.MaxDescriptionLength)]
    public string? Description { get; init; }
}

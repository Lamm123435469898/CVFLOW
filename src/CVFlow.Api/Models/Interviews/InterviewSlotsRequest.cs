using System.ComponentModel.DataAnnotations;

namespace CVFlow.Api.Models.Interviews;

public sealed class InterviewSlotsRequest
{
    [Required]
    [StringLength(1024, MinimumLength = 1)]
    public string Token { get; set; } = string.Empty;
}

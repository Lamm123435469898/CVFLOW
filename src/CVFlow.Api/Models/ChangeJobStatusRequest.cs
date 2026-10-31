using System.ComponentModel.DataAnnotations;

namespace CVFlow.Api.Models;

public sealed class ChangeJobStatusRequest
{
    [Required]
    public required string Status { get; init; }
}

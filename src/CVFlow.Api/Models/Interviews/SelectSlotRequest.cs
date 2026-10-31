using System;
using System.ComponentModel.DataAnnotations;

namespace CVFlow.Api.Models.Interviews;

public class SelectSlotRequest
{
    [Required]
    public string Token { get; set; } = string.Empty;

    [Required]
    public Guid SlotId { get; set; }
    
    [Required]
    public int ExpectedVersion { get; set; }
}

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using CVFlow.Application.Interfaces;

namespace CVFlow.Api.Models.Interviews;

public class CreateInterviewRequest
{
    [Required]
    public Guid CandidateId { get; set; }
    
    [Required]
    public Guid JobId { get; set; }
    
    [Required]
    [MinLength(1, ErrorMessage = "At least one proposed slot is required.")]
    public List<ProposedSlotDto> ProposedSlots { get; set; } = new();
}

using System;
using System.Collections.Generic;

namespace CVFlow.Api.Models.Interviews;

public class CreateInterviewResponse
{
    public Guid InterviewId { get; set; }
    public Guid CandidateId { get; set; }
    public Guid JobId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string ApprovalStatus { get; set; } = string.Empty;
    public List<SlotDto> ProposedSlots { get; set; } = new();
}

public class SlotDto
{
    public Guid Id { get; set; }
    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset EndTime { get; set; }
    public string Status { get; set; } = string.Empty;
    public int Version { get; set; }
}

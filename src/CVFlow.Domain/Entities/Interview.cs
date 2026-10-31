using System;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Entities;

public class Interview
{
    public Guid Id { get; init; }
    public Guid CandidateId { get; init; }
    public Guid JobId { get; init; }
    public InterviewStatus Status { get; private set; }
    public InterviewApprovalStatus ApprovalStatus { get; private set; }
    public Guid? CreatedBy { get; init; }
    public string? CalendarEventId { get; set; }
    public string? MeetingUrl { get; set; }
    
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Interview(Guid id, Guid candidateId, Guid jobId, Guid? createdBy = null)
    {
        Id = id;
        CandidateId = candidateId;
        JobId = jobId;
        CreatedBy = createdBy;
        Status = InterviewStatus.Scheduled;
        ApprovalStatus = InterviewApprovalStatus.Draft;
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Approve()
    {
        if (ApprovalStatus == InterviewApprovalStatus.Approved)
            return;
        
        ApprovalStatus = InterviewApprovalStatus.Approved;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Complete()
    {
        if (Status == InterviewStatus.Completed || Status == InterviewStatus.Cancelled)
            throw new InvalidOperationException($"Cannot complete an interview in {Status} state.");
        
        Status = InterviewStatus.Completed;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Cancel()
    {
        if (Status == InterviewStatus.Completed || Status == InterviewStatus.Cancelled)
            throw new InvalidOperationException($"Cannot cancel an interview in {Status} state.");
        
        Status = InterviewStatus.Cancelled;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void UpdateMeetingMetadata(string? calendarEventId, string? meetingUrl)
    {
        CalendarEventId = calendarEventId ?? CalendarEventId;
        MeetingUrl = meetingUrl ?? MeetingUrl;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

using System;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Entities;

public class InterviewSlot
{
    public Guid Id { get; init; }
    public Guid InterviewId { get; init; }
    public DateTimeOffset StartTime { get; private set; }
    public DateTimeOffset EndTime { get; private set; }
    public InterviewSlotStatus Status { get; private set; }
    public int Version { get; private set; }

    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public InterviewSlot(Guid id, Guid interviewId, DateTimeOffset startTime, DateTimeOffset endTime)
    {
        if (endTime <= startTime)
        {
            throw new ArgumentException("EndTime must be strictly greater than StartTime.");
        }

        Id = id;
        InterviewId = interviewId;
        StartTime = startTime;
        EndTime = endTime;
        Status = InterviewSlotStatus.Available;
        Version = 1;
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Book()
    {
        if (Status != InterviewSlotStatus.Available)
            throw new InvalidOperationException($"Cannot book an interview slot that is {Status}.");
        
        Status = InterviewSlotStatus.Booked;
        Version++;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Cancel()
    {
        if (Status == InterviewSlotStatus.Cancelled)
            throw new InvalidOperationException("Slot is already cancelled.");
        
        Status = InterviewSlotStatus.Cancelled;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

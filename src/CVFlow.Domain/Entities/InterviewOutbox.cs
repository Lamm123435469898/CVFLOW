using System;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Entities;

public class InterviewOutbox
{
    public Guid Id { get; init; }
    public Guid InterviewId { get; init; }
    public string EventType { get; init; }
    public string IdempotencyKey { get; init; }
    public string Payload { get; init; }
    public InterviewOutboxStatus Status { get; private set; }
    public int AttemptCount { get; private set; }
    public DateTimeOffset? NextAttemptAt { get; private set; }
    public string? LastError { get; private set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ProcessedAt { get; private set; }

    public InterviewOutbox(Guid id, Guid interviewId, string eventType, string idempotencyKey, string payload)
    {
        Id = id;
        InterviewId = interviewId;
        EventType = eventType ?? throw new ArgumentNullException(nameof(eventType));
        IdempotencyKey = idempotencyKey ?? throw new ArgumentNullException(nameof(idempotencyKey));
        Payload = payload ?? "{}";
        Status = InterviewOutboxStatus.Pending;
        AttemptCount = 0;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public void MarkProcessing()
    {
        if (Status != InterviewOutboxStatus.Pending && Status != InterviewOutboxStatus.Failed)
            throw new InvalidOperationException($"Cannot transition outbox item to Processing from {Status}.");

        Status = InterviewOutboxStatus.Processing;
        AttemptCount++;
    }

    public void MarkSucceeded()
    {
        if (Status != InterviewOutboxStatus.Processing)
            throw new InvalidOperationException($"Cannot transition outbox item to Succeeded from {Status}.");

        Status = InterviewOutboxStatus.Succeeded;
        ProcessedAt = DateTimeOffset.UtcNow;
    }

    public void MarkFailed(string error, DateTimeOffset? nextAttemptAt = null)
    {
        if (Status != InterviewOutboxStatus.Processing)
            throw new InvalidOperationException($"Cannot transition outbox item to Failed from {Status}.");

        Status = InterviewOutboxStatus.Failed;
        LastError = error;
        NextAttemptAt = nextAttemptAt;
    }

    public void MarkUncertain(string error)
    {
        if (Status != InterviewOutboxStatus.Processing)
            throw new InvalidOperationException($"Cannot transition outbox item to Uncertain from {Status}.");

        Status = InterviewOutboxStatus.Uncertain;
        LastError = error;
        NextAttemptAt = null;
    }
}

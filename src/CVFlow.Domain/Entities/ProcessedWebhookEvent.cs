using System;

namespace CVFlow.Domain.Entities;

public class ProcessedWebhookEvent
{
    public Guid Id { get; init; }
    public string IdempotencyKey { get; init; }
    public string EventType { get; init; }
    public string Payload { get; init; }
    public DateTimeOffset ProcessedAt { get; init; }

    public ProcessedWebhookEvent(Guid id, string idempotencyKey, string eventType, string payload)
    {
        Id = id;
        IdempotencyKey = idempotencyKey ?? throw new ArgumentNullException(nameof(idempotencyKey));
        EventType = eventType ?? throw new ArgumentNullException(nameof(eventType));
        Payload = payload ?? "{}";
        ProcessedAt = DateTimeOffset.UtcNow;
    }
}

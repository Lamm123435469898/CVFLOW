using System;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Entities;

public class AIProcessingJob
{
    public Guid Id { get; init; }
    public AIProcessingEntityType EntityType { get; init; }
    public Guid EntityId { get; init; }
    public string JobType { get; init; }
    public string Payload { get; init; }
    public AIProcessingJobStatus Status { get; set; }
    
    private int _retryCount;
    public int RetryCount
    {
        get => _retryCount;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value), "RetryCount must be non-negative.");
            _retryCount = value;
        }
    }

    private int _maxRetries;
    public int MaxRetries
    {
        get => _maxRetries;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value), "MaxRetries must be non-negative.");
            _maxRetries = value;
        }
    }

    public string? ClaimToken { get; set; }
    public DateTimeOffset? ClaimedAt { get; set; }
    public string? ErrorMessage { get; set; }

    public AIProcessingJob(Guid id, AIProcessingEntityType entityType, Guid entityId, string jobType, string payload)
    {
        Id = id;
        EntityType = entityType;
        EntityId = entityId;
        JobType = jobType;
        Payload = payload;
        
        Status = AIProcessingJobStatus.Pending;
        _retryCount = 0;
        _maxRetries = 3;
    }
}

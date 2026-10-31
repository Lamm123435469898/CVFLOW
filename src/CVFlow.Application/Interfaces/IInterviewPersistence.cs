using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;
using CVFlow.Application.Interviews;

namespace CVFlow.Application.Interfaces;

public interface IInterviewPersistence
{
    Task<Interview?> GetInterviewAsync(Guid interviewId, CancellationToken cancellationToken);
    Task<InterviewAutomationDetails?> GetAutomationDetailsAsync(Guid interviewId, Guid? bookedSlotId, CancellationToken cancellationToken);
    Task<List<InterviewSlot>> GetAvailableSlotsAsync(Guid interviewId, CancellationToken cancellationToken);
    
    Task<Interview> CreateInterviewAsync(Interview interview, List<InterviewSlot> slots, CancellationToken cancellationToken);
    Task ApproveInterviewAsync(Guid interviewId, InterviewOutbox outboxEvent, CancellationToken cancellationToken);
    
    /// <summary>
    /// Atomically books the specified slot, cancels siblings, and inserts the confirmation outbox event.
    /// Uses expectedVersion for optimistic concurrency control on the slot.
    /// </summary>
    Task<bool> SelectSlotAtomicAsync(Guid interviewId, Guid slotId, int expectedVersion, InterviewOutbox outboxEvent, CancellationToken cancellationToken);
    
    Task<InterviewOutbox?> ClaimNextOutboxEventAsync(CancellationToken cancellationToken);
    Task<bool> CompleteOutboxEventAsync(Guid outboxId, int expectedAttemptCount, CancellationToken cancellationToken);
    Task<bool> FailOutboxEventAsync(Guid outboxId, int expectedAttemptCount, string error, DateTimeOffset? nextAttemptAt, CancellationToken cancellationToken);
    Task<bool> MarkOutboxEventUncertainAsync(Guid outboxId, int expectedAttemptCount, CancellationToken cancellationToken);
    Task RecoverAbandonedProcessingEventsAsync(TimeSpan timeout, CancellationToken cancellationToken);
}

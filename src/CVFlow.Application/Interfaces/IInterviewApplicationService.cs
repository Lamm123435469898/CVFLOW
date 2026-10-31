using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;

namespace CVFlow.Application.Interfaces;

public class ProposedSlotDto
{
    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset EndTime { get; set; }
}

public interface IInterviewApplicationService
{
    Task<(Interview Interview, List<InterviewSlot> Slots)> CreateInterviewAsync(Guid jobId, Guid candidateId, List<ProposedSlotDto> proposedSlots, CancellationToken cancellationToken);
    Task ApproveInterviewAsync(Guid interviewId, CancellationToken cancellationToken);
    
    Task<List<InterviewSlot>> GetAvailableSlotsAsync(string token, CancellationToken cancellationToken);
    Task<bool> SelectSlotAtomicAsync(string token, Guid slotId, int expectedVersion, CancellationToken cancellationToken);
}

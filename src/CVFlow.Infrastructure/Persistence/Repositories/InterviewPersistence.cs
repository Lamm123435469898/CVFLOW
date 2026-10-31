using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using CVFlow.Application.Interviews;

namespace CVFlow.Infrastructure.Persistence.Repositories;

public class InterviewPersistence : IInterviewPersistence
{
    private readonly CVFlowDbContext _context;
    private readonly InterviewDispatchOptions _options;

    public InterviewPersistence(CVFlowDbContext context, IOptions<InterviewDispatchOptions>? options = null)
    {
        _context = context;
        _options = options?.Value ?? new InterviewDispatchOptions();
        _options.Validate();
    }

    public async Task<Interview?> GetInterviewAsync(Guid interviewId, CancellationToken cancellationToken)
    {
        return await _context.Interviews.FirstOrDefaultAsync(i => i.Id == interviewId, cancellationToken);
    }

    public async Task<InterviewAutomationDetails?> GetAutomationDetailsAsync(Guid interviewId, Guid? bookedSlotId, CancellationToken cancellationToken)
    {
        var recipient = await (from interview in _context.Interviews
                               join candidate in _context.Candidates on interview.CandidateId equals candidate.Id
                               where interview.Id == interviewId
                               select candidate.Email).SingleOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(recipient)) return null;

        if (!bookedSlotId.HasValue)
            return new InterviewAutomationDetails(recipient, null, null);

        var slot = await _context.InterviewSlots
            .Where(s => s.Id == bookedSlotId.Value && s.InterviewId == interviewId && s.Status == InterviewSlotStatus.Booked)
            .Select(s => new { s.StartTime, s.EndTime })
            .SingleOrDefaultAsync(cancellationToken);
        return slot == null ? null : new InterviewAutomationDetails(recipient, slot.StartTime, slot.EndTime);
    }

    public async Task<List<InterviewSlot>> GetAvailableSlotsAsync(Guid interviewId, CancellationToken cancellationToken)
    {
        return await _context.InterviewSlots
            .Where(s => s.InterviewId == interviewId && s.Status == InterviewSlotStatus.Available)
            .OrderBy(s => s.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<Interview> CreateInterviewAsync(Interview interview, List<InterviewSlot> slots, CancellationToken cancellationToken)
    {
        using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            _context.Interviews.Add(interview);
            _context.InterviewSlots.AddRange(slots);
            
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            
            return interview;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task ApproveInterviewAsync(Guid interviewId, InterviewOutbox outboxEvent, CancellationToken cancellationToken)
    {
        using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            var interview = await _context.Interviews.FindAsync(new object[] { interviewId }, cancellationToken);
            if (interview != null)
            {
                interview.Approve();
                _context.InterviewOutboxes.Add(outboxEvent);
                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            else
            {
                await transaction.RollbackAsync(cancellationToken);
            }
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> SelectSlotAtomicAsync(Guid interviewId, Guid slotId, int expectedVersion, InterviewOutbox outboxEvent, CancellationToken cancellationToken)
    {
        using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            // 1. Atomic optimistic booking of the slot
            var bookSql = @"
                UPDATE interview_slots
                SET status = {0}, version = version + 1, updated_at = NOW()
                WHERE id = {1} AND interview_id = {2} AND status = {3} AND version = {4}";

            var rowsAffected = await _context.Database.ExecuteSqlRawAsync(
                bookSql, 
                new List<object> { InterviewSlotStatus.Booked.ToString(), slotId, interviewId, InterviewSlotStatus.Available.ToString(), expectedVersion },
                cancellationToken);

            if (rowsAffected == 0)
            {
                // Concurrency conflict or slot is no longer available/wrong version
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            // 2. Cancel sibling slots
            var cancelSql = @"
                UPDATE interview_slots
                SET status = {0}, updated_at = NOW()
                WHERE interview_id = {1} AND id != {2} AND status = {3}";

            await _context.Database.ExecuteSqlRawAsync(
                cancelSql,
                new List<object> { InterviewSlotStatus.Cancelled.ToString(), interviewId, slotId, InterviewSlotStatus.Available.ToString() },
                cancellationToken);

            // 3. Add outbox event
            _context.InterviewOutboxes.Add(outboxEvent);

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            
            return true;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<InterviewOutbox?> ClaimNextOutboxEventAsync(CancellationToken cancellationToken)
    {
        var claimSql = @"
            WITH next_item AS (
                SELECT id 
                FROM interview_outbox
                WHERE attempt_count < {0}
                  AND ((status = 'Pending' AND (next_attempt_at IS NULL OR next_attempt_at <= NOW()))
                    OR (status = 'Failed' AND next_attempt_at IS NOT NULL AND next_attempt_at <= NOW()))
                ORDER BY created_at ASC, id ASC
                LIMIT 1
                FOR UPDATE SKIP LOCKED
            )
            UPDATE interview_outbox
            SET status = 'Processing', attempt_count = attempt_count + 1, next_attempt_at = NOW() + {1}
            WHERE id = (SELECT id FROM next_item)
            RETURNING *;";

        var result = await _context.InterviewOutboxes
            .FromSqlRaw(claimSql, _options.MaxAttempts, _options.LeaseDuration)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return result.FirstOrDefault();
    }

    public async Task<bool> CompleteOutboxEventAsync(Guid outboxId, int expectedAttemptCount, CancellationToken cancellationToken)
    {
        // AttemptCount is incremented only by an atomic claim, so it also fences claim generations.
        return await _context.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE interview_outbox SET status = 'Succeeded', processed_at = NOW(), next_attempt_at = NULL
            WHERE id = {outboxId} AND status = 'Processing' AND attempt_count = {expectedAttemptCount}
              AND next_attempt_at > NOW()", cancellationToken) == 1;
    }

    public async Task<bool> FailOutboxEventAsync(Guid outboxId, int expectedAttemptCount, string error, DateTimeOffset? nextAttemptAt, CancellationToken cancellationToken)
    {
        return await _context.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE interview_outbox SET status = 'Failed', last_error = {error},
                next_attempt_at = CASE WHEN attempt_count < {_options.MaxAttempts} THEN CAST({nextAttemptAt} AS timestamptz) ELSE NULL END
            WHERE id = {outboxId} AND status = 'Processing' AND attempt_count = {expectedAttemptCount}
              AND next_attempt_at > NOW()", cancellationToken) == 1;
    }

    public async Task<bool> MarkOutboxEventUncertainAsync(Guid outboxId, int expectedAttemptCount, CancellationToken cancellationToken)
    {
        return await _context.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE interview_outbox SET status = 'Uncertain',
                last_error = 'Automation delivery outcome uncertain; manual reconciliation required.',
                next_attempt_at = NULL
            WHERE id = {outboxId} AND status = 'Processing' AND attempt_count = {expectedAttemptCount}", cancellationToken) == 1;
    }

    public async Task RecoverAbandonedProcessingEventsAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
        // timeout is the minimum processing age. Never recover before the persisted lease expires.
        await _context.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE interview_outbox
            SET status = 'Uncertain', last_error = 'Abandoned processing lease expired; delivery outcome uncertain.',
                next_attempt_at = NULL
            WHERE status = 'Processing' AND next_attempt_at <= NOW()
              AND next_attempt_at <= NOW() + {_options.LeaseDuration} - {timeout}", cancellationToken);
    }
}

using System.Text.Json;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Automation;
using CVFlow.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace CVFlow.Api.Controllers;

[ApiController]
[Route("api/webhooks/n8n")]
[AllowAnonymous]
public class N8nWebhooksController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly CVFlowDbContext _context;
    private readonly N8nOptions _options;
    private readonly ILogger<N8nWebhooksController> _logger;

    public N8nWebhooksController(CVFlowDbContext context, IOptions<N8nOptions> options, ILogger<N8nWebhooksController> logger)
    { _context = context; _options = options.Value; _logger = logger; }

    [HttpPost("interview-events")]
    [RequestSizeLimit(65536)]
    public async Task<IActionResult> HandleInterviewEvent(CancellationToken cancellationToken)
    {
        if (!_options.IsEnabled || string.IsNullOrWhiteSpace(_options.WebhookSecret))
            return StatusCode(503, "N8n integration is unavailable.");
        using var body = new MemoryStream();
        await Request.Body.CopyToAsync(body, cancellationToken);
        var bytes = body.ToArray();
        if (!WebhookSecurity.Verify(Request.Headers["x-cvflow-timestamp"].ToString(),
            Request.Headers["x-cvflow-signature"].ToString(), bytes, _options.WebhookSecret, _options.ReplayWindowSeconds))
            return Unauthorized("Invalid signature or timestamp.");

        N8nWebhookPayload? payload;
        try { payload = JsonSerializer.Deserialize<N8nWebhookPayload>(bytes, JsonOptions); }
        catch (JsonException) { return BadRequest("Malformed JSON payload."); }
        if (payload == null || string.IsNullOrWhiteSpace(payload.EventId) || payload.EventId.Length > 255 ||
            payload.InterviewId == Guid.Empty || string.IsNullOrWhiteSpace(payload.EventType) || payload.EventType.Length > 100)
            return BadRequest("Invalid event contract.");

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var existing = await _context.ProcessedWebhookEvents.AsNoTracking()
                .SingleOrDefaultAsync(e => e.IdempotencyKey == payload.EventId, cancellationToken);
            if (existing != null) return DuplicateResult(existing, payload);
            if (payload.EventType != "InterviewCalendarCreated") return BadRequest("Unsupported EventType.");

            var interview = await _context.Interviews.SingleOrDefaultAsync(i => i.Id == payload.InterviewId, cancellationToken);
            if (interview == null) return NotFound("Interview not found.");
            if (interview.Status == InterviewStatus.Cancelled) return Conflict("Interview is cancelled.");
            if (payload.SlotId.HasValue && !await _context.InterviewSlots.AnyAsync(s => s.Id == payload.SlotId &&
                s.InterviewId == interview.Id && s.Status == InterviewSlotStatus.Booked, cancellationToken))
                return BadRequest("SlotId does not identify a booked slot for this interview.");
            if (payload.CalendarEventId?.Length > 255) return BadRequest("CalendarEventId is too long.");
            if (payload.MeetingUrl != null && (!Uri.TryCreate(payload.MeetingUrl, UriKind.Absolute, out var meeting) || meeting.Scheme != Uri.UriSchemeHttps))
                return BadRequest("MeetingUrl must be an HTTPS URL.");

            // A concurrent duplicate blocks at the unique insert until its winner commits.
            _context.ProcessedWebhookEvents.Add(new ProcessedWebhookEvent(Guid.NewGuid(), payload.EventId, payload.EventType,
                N8nWebhookPayloadFingerprint.Serialize(payload)));
            await _context.SaveChangesAsync(cancellationToken);
            interview.UpdateMeetingMetadata(payload.CalendarEventId, payload.MeetingUrl);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Ok(new { message = "Webhook processed successfully." });
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            await transaction.RollbackAsync(cancellationToken);
            await transaction.DisposeAsync();
            _context.ChangeTracker.Clear();
            var winner = await _context.ProcessedWebhookEvents.AsNoTracking()
                .SingleOrDefaultAsync(e => e.IdempotencyKey == payload.EventId, cancellationToken);
            return winner == null ? StatusCode(500, "Internal server error.") : DuplicateResult(winner, payload);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "Database operation failed processing webhook.");
            return StatusCode(500, "Internal server error.");
        }
    }

    private IActionResult DuplicateResult(ProcessedWebhookEvent existing, N8nWebhookPayload incoming)
    {
        return existing.EventType == incoming.EventType && N8nWebhookPayloadFingerprint.Matches(existing.Payload, incoming)
            ? Ok(new { message = "Idempotent delivery acknowledged." })
            : Conflict("Replayed event ID with conflicting payload.");
    }
}

public class N8nWebhookPayload
{
    public string EventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public Guid InterviewId { get; set; }
    public Guid? SlotId { get; set; }
    public string? CalendarEventId { get; set; }
    public string? MeetingUrl { get; set; }
}


using System.Text.Json;
using CVFlow.Api.Workers;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Interviews;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Automation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

// Isolated synthetic acceptance only. The HMAC key arrives via stdin and is never logged or stored.
var keyLine = await Console.In.ReadLineAsync();
if (string.IsNullOrWhiteSpace(keyLine)) return Error("SYNTHETIC_KEY_INPUT_REQUIRED");

string webhookSecret;
try { webhookSecret = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(keyLine)); }
catch (FormatException) { return Error("SYNTHETIC_KEY_INPUT_INVALID"); }
finally { keyLine = null; }
if (System.Text.Encoding.UTF8.GetByteCount(webhookSecret) < 32) return Error("SYNTHETIC_KEY_TOO_SHORT");

var fixturesPath = Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, "integrations", "n8n", "synthetic-events.json"));
using var fixtures = JsonDocument.Parse(await File.ReadAllTextAsync(fixturesPath));
const string interviewIdText = "22222222-2222-4222-8222-222222222222";
const string candidateIdText = "33333333-3333-4333-8333-333333333333";
const string jobIdText = "44444444-4444-4444-8444-444444444444";
var interviewId = Guid.Parse(interviewIdText);
var candidateId = Guid.Parse(candidateIdText);
var jobId = Guid.Parse(jobIdText);
var interview = new Interview(interviewId, candidateId, jobId, Guid.Parse("77777777-7777-4777-8777-777777777777"));
interview.Approve();
var start = new DateTimeOffset(2030, 4, 5, 3, 0, 0, TimeSpan.Zero);
var end = new DateTimeOffset(2030, 4, 5, 4, 0, 0, TimeSpan.Zero);
var persistence = new SyntheticInterviewPersistence(interview, start, end, fixtures.RootElement);

var options = new N8nOptions
{
    IsEnabled = true,
    WebhookUrl = "http://127.0.0.1:5678/webhook/cvflow/local-synthetic-events",
    WebhookSecret = webhookSecret,
    PublicBaseUrl = "https://cvflow.example.invalid"
};
using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
var adapter = new N8nAdapter(http, Options.Create(options), NullLogger<N8nAdapter>.Instance);
var capture = new CapturingAutomation(adapter);
var tokenSecret = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
var services = new ServiceCollection();
services.AddSingleton<IInterviewPersistence>(persistence);
services.AddSingleton<ICandidateDecisionPersistence>(new SyntheticDecisionPersistence(candidateId, jobId));
services.AddSingleton<IInterviewTokenService>(new InterviewTokenService(new InterviewTokenOptions { SecretKey = tokenSecret, ExpiryDays = 1 }));
services.AddSingleton<IInterviewAutomationService>(capture);
using var provider = services.BuildServiceProvider();
using var worker = new InterviewOutboxDispatcherWorker(provider, NullLogger<InterviewOutboxDispatcherWorker>.Instance,
    Options.Create(new InterviewDispatchOptions { MaxAttempts = 1, PollingInterval = TimeSpan.FromMilliseconds(5), RecoveryInterval = TimeSpan.FromMinutes(1) }),
    Options.Create(options));

try
{
    await worker.StartAsync(CancellationToken.None);
    await persistence.Completed.Task.WaitAsync(TimeSpan.FromSeconds(30));
    if (capture.Events.Count != 2 || persistence.Events.Any(e => e.Status != InterviewOutboxStatus.Succeeded))
        return Error("DISPATCHER_SYNTHETIC_COMPLETION_INVALID");

    var approved = capture.Events.Single(e => e.EventType == "InterviewApproved");
    using var approvedPayload = JsonDocument.Parse(approved.Payload);
    if (approvedPayload.RootElement.GetProperty("RecipientEmail").GetString() != "candidate@example.invalid" ||
        !approvedPayload.RootElement.GetProperty("InvitationUrl").GetString()!.StartsWith("https://cvflow.example.invalid/", StringComparison.Ordinal))
        return Error("APPROVAL_PAYLOAD_CONTRACT_INVALID");
    var inviteUri = new Uri(approvedPayload.RootElement.GetProperty("InvitationUrl").GetString()!);
    const string invitationFragmentPrefix = "#interview=";
    if (inviteUri.AbsolutePath != "/" || !string.IsNullOrEmpty(inviteUri.Query) ||
        !inviteUri.Fragment.StartsWith(invitationFragmentPrefix, StringComparison.Ordinal) ||
        string.IsNullOrWhiteSpace(Uri.UnescapeDataString(inviteUri.Fragment[invitationFragmentPrefix.Length..])))
        return Error("SYNTHETIC_INVITATION_TOKEN_MISSING");

    var confirmed = capture.Events.Single(e => e.EventType == "InterviewConfirmed");
    using var confirmedPayload = JsonDocument.Parse(confirmed.Payload);
    if (confirmedPayload.RootElement.GetProperty("RecipientEmail").GetString() != "candidate@example.invalid" ||
        confirmedPayload.RootElement.GetProperty("StartTimeUtc").GetString() != "2030-04-05T03:00:00.0000000Z" ||
        confirmedPayload.RootElement.GetProperty("EndTimeUtc").GetString() != "2030-04-05T04:00:00.0000000Z")
        return Error("CONFIRMATION_PAYLOAD_CONTRACT_INVALID");

    foreach (var e in capture.Events)
        if (!await adapter.SendEventAsync(e.EventId, e.EventType, e.Payload, CancellationToken.None))
            return Error("DUPLICATE_DELIVERY_NOT_ACKNOWLEDGED");

    var rejected = false;
    try { await adapter.SendEventAsync("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa", "InterviewApproved", approved.Payload, CancellationToken.None); }
    catch (InvalidOperationException) { rejected = true; }
    if (!rejected) return Error("NON_FIXTURE_EVENT_WAS_NOT_REJECTED");

    Console.WriteLine("{\"path\":\"CVFlow.InterviewOutboxDispatcherWorker->N8nAdapter->n8n->synthetic-SQLite-ledger\",\"approved\":true,\"confirmed\":true,\"recipientAndUtcSlotVerified\":true,\"duplicateReplayAcknowledged\":true,\"nonFixtureRejected\":true,\"syntheticOnly\":true}");
    return 0;
}
catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or TaskCanceledException or TimeoutException)
{
    var status = System.Text.RegularExpressions.Regex.Match(exception.Message, @"Status: (\d{3})");
    Console.Error.WriteLine("DISPATCHER_ACCEPTANCE_FAILED:" + exception.GetType().Name +
        (status.Success ? ":HTTP_STATUS_" + status.Groups[1].Value : string.Empty) +
        (persistence.LastFailureCategory == null ? string.Empty : ":" + persistence.LastFailureCategory) +
        (persistence.LastFailedEventType == null ? string.Empty : ":EVENT_" + persistence.LastFailedEventType) +
        (capture.LastFailureCategory == null ? string.Empty : ":" + capture.LastFailureCategory));
    return 1;
}
finally
{
    await worker.StopAsync(CancellationToken.None);
    webhookSecret = string.Empty;
    tokenSecret = string.Empty;
}

static int Error(string category) { Console.Error.WriteLine(category); return 1; }

sealed class CapturingAutomation(IInterviewAutomationService inner) : IInterviewAutomationService
{
    public bool IsEnabled => inner.IsEnabled;
    public string? LastFailureCategory { get; private set; }
    public List<(string EventId, string EventType, string Payload)> Events { get; } = new();
    public Task<bool> SendEventAsync(string eventId, string eventType, string payloadJson, CancellationToken cancellationToken)
    {
        Events.Add((eventId, eventType, payloadJson));
        return SendCoreAsync(eventId, eventType, payloadJson, cancellationToken);
    }
    private async Task<bool> SendCoreAsync(string eventId, string eventType, string payloadJson, CancellationToken cancellationToken)
    {
        try { return await inner.SendEventAsync(eventId, eventType, payloadJson, cancellationToken); }
        catch (Exception exception)
        {
            var status = System.Text.RegularExpressions.Regex.Match(exception.Message, @"Status: (\d{3})");
            LastFailureCategory = status.Success ? "ADAPTER_HTTP_" + status.Groups[1].Value : exception.GetType().Name;
            throw;
        }
    }
}

sealed class SyntheticDecisionPersistence(Guid candidateId, Guid jobId) : ICandidateDecisionPersistence
{
    public Task<CandidateDecision?> GetLatestDecisionAsync(Guid requestedJobId, Guid requestedCandidateId, CancellationToken cancellationToken) =>
        Task.FromResult<CandidateDecision?>(requestedJobId == jobId && requestedCandidateId == candidateId
            ? new CandidateDecision(Guid.NewGuid(), candidateId, jobId, Guid.Parse("77777777-7777-4777-8777-777777777777"), DecisionType.Shortlist, "{}")
            : null);
    public Task<CandidateDecision> RecordDecisionAsync(Guid jobId, Guid candidateId, Guid userId, DecisionType decisionType, string? notes, string evidenceSnapshot, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<bool> HasCandidateBeenScreenedForJobAsync(Guid jobId, Guid candidateId, CancellationToken cancellationToken) => Task.FromResult(false);
}

sealed class SyntheticInterviewPersistence : IInterviewPersistence
{
    private readonly Interview _interview;
    private readonly DateTimeOffset _start;
    private readonly DateTimeOffset _end;
    private readonly Queue<InterviewOutbox> _pending;
    private readonly TaskCompletionSource _completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Completed => _completed;
    public string? LastFailureCategory { get; private set; }
    public string? LastFailedEventType { get; private set; }
    public List<InterviewOutbox> Events { get; }

    public SyntheticInterviewPersistence(Interview interview, DateTimeOffset start, DateTimeOffset end, JsonElement fixtureRoot)
    {
        _interview = interview; _start = start; _end = end;
        var approved = fixtureRoot.GetProperty("approved");
        var confirmed = fixtureRoot.GetProperty("confirmed");
        Events = new List<InterviewOutbox>
        {
            new(Guid.Parse(approved.GetProperty("eventId").GetString()!), interview.Id, "InterviewApproved", "synthetic-approval",
                JsonSerializer.Serialize(new { InterviewId = interview.Id, Action = "Approve" })),
            new(Guid.Parse(confirmed.GetProperty("eventId").GetString()!), interview.Id, "InterviewConfirmed", "synthetic-confirmed",
                JsonSerializer.Serialize(new { InterviewId = interview.Id, SlotId = Guid.Parse(confirmed.GetProperty("payload").GetProperty("SlotId").GetString()!), Action = "Confirm" }))
        };
        _pending = new Queue<InterviewOutbox>(Events);
    }

    public Task<Interview?> GetInterviewAsync(Guid interviewId, CancellationToken cancellationToken) => Task.FromResult<Interview?>(interviewId == _interview.Id ? _interview : null);
    public Task<InterviewAutomationDetails?> GetAutomationDetailsAsync(Guid interviewId, Guid? bookedSlotId, CancellationToken cancellationToken) =>
        Task.FromResult<InterviewAutomationDetails?>(interviewId == _interview.Id && (!bookedSlotId.HasValue || bookedSlotId == Guid.Parse("66666666-6666-4666-8666-666666666666"))
            ? new InterviewAutomationDetails("candidate@example.invalid", bookedSlotId.HasValue ? _start : null, bookedSlotId.HasValue ? _end : null)
            : null);
    public Task<List<InterviewSlot>> GetAvailableSlotsAsync(Guid interviewId, CancellationToken cancellationToken) => Task.FromResult(new List<InterviewSlot>());
    public Task<Interview> CreateInterviewAsync(Interview interview, List<InterviewSlot> slots, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task ApproveInterviewAsync(Guid interviewId, InterviewOutbox outboxEvent, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<bool> SelectSlotAtomicAsync(Guid interviewId, Guid slotId, int expectedVersion, InterviewOutbox outboxEvent, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<InterviewOutbox?> ClaimNextOutboxEventAsync(CancellationToken cancellationToken)
    {
        if (!_pending.TryDequeue(out var item)) return Task.FromResult<InterviewOutbox?>(null);
        item.MarkProcessing(); return Task.FromResult<InterviewOutbox?>(item);
    }
    public Task<bool> CompleteOutboxEventAsync(Guid outboxId, int expectedAttemptCount, CancellationToken cancellationToken)
    {
        var item = Events.Single(e => e.Id == outboxId);
        if (item.AttemptCount != expectedAttemptCount || item.Status != InterviewOutboxStatus.Processing) return Task.FromResult(false);
        item.MarkSucceeded();
        if (Events.All(e => e.Status == InterviewOutboxStatus.Succeeded)) _completed.TrySetResult();
        return Task.FromResult(true);
    }
    public Task<bool> FailOutboxEventAsync(Guid outboxId, int expectedAttemptCount, string error, DateTimeOffset? nextAttemptAt, CancellationToken cancellationToken)
    {
        LastFailureCategory = error == "Automation configuration or contract failure." ? "CONTRACT_FAILURE" : "TRANSPORT_FAILURE";
        var failedEvent = Events.Single(e => e.Id == outboxId);
        LastFailedEventType = failedEvent.EventType;
        failedEvent.MarkFailed(error, nextAttemptAt);
        _completed.TrySetException(new InvalidOperationException("SYNTHETIC_OUTBOX_FAILED"));
        return Task.FromResult(true);
    }
    public Task<bool> MarkOutboxEventUncertainAsync(Guid outboxId, int expectedAttemptCount, CancellationToken cancellationToken)
    {
        var item = Events.Single(e => e.Id == outboxId);
        if (item.AttemptCount != expectedAttemptCount || item.Status != InterviewOutboxStatus.Processing) return Task.FromResult(false);
        item.MarkUncertain("Synthetic adapter outcome uncertain.");
        _completed.TrySetException(new InvalidOperationException("SYNTHETIC_OUTBOX_UNCERTAIN"));
        return Task.FromResult(true);
    }
    public Task RecoverAbandonedProcessingEventsAsync(TimeSpan timeout, CancellationToken cancellationToken) => Task.CompletedTask;
}

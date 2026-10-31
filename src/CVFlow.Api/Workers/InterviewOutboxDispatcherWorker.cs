using System.Text.Json.Nodes;
using System.Globalization;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Interviews;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Automation;
using Microsoft.Extensions.Options;

namespace CVFlow.Api.Workers;

public class InterviewOutboxDispatcherWorker : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly ILogger<InterviewOutboxDispatcherWorker> _logger;
    private readonly InterviewDispatchOptions _options;
    private readonly N8nOptions _n8n;

    public InterviewOutboxDispatcherWorker(IServiceProvider services, ILogger<InterviewOutboxDispatcherWorker> logger,
        IOptions<InterviewDispatchOptions> options, IOptions<N8nOptions> n8n)
    {
        _services = services;
        _logger = logger;
        _options = options.Value;
        _options.Validate();
        _n8n = n8n.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var nextRecovery = DateTimeOffset.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Disabled mode does not claim, recover, or call HTTP.
                if (!_n8n.IsEnabled)
                {
                    await Task.Delay(_options.PollingInterval, stoppingToken);
                    continue;
                }
                using var scope = _services.CreateScope();
                var persistence = scope.ServiceProvider.GetRequiredService<IInterviewPersistence>();
                var automation = scope.ServiceProvider.GetRequiredService<IInterviewAutomationService>();
                if (!automation.IsEnabled)
                {
                    await Task.Delay(_options.PollingInterval, stoppingToken);
                    continue;
                }
                if (DateTimeOffset.UtcNow >= nextRecovery)
                {
                    await persistence.RecoverAbandonedProcessingEventsAsync(_options.LeaseDuration, stoppingToken);
                    nextRecovery = DateTimeOffset.UtcNow + _options.RecoveryInterval;
                }
                var item = await persistence.ClaimNextOutboxEventAsync(stoppingToken);
                if (item == null)
                {
                    await Task.Delay(_options.PollingInterval, stoppingToken);
                    continue;
                }
                await DispatchAsync(scope.ServiceProvider, persistence, automation, item, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Interview dispatcher iteration failed.");
                try { await Task.Delay(_options.PollingInterval, stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            }
        }
    }

    private async Task DispatchAsync(IServiceProvider services, IInterviewPersistence persistence,
        IInterviewAutomationService automation, InterviewOutbox item, CancellationToken token)
    {
        try
        {
            var interview = await persistence.GetInterviewAsync(item.InterviewId, token);
            if (interview == null || interview.ApprovalStatus != InterviewApprovalStatus.Approved || interview.Status != InterviewStatus.Scheduled)
                throw new InvalidOperationException("Interview is not approved and active.");

            var payload = item.Payload;
            if (item.EventType == "InterviewApproved")
            {
                var decision = await services.GetRequiredService<ICandidateDecisionPersistence>()
                    .GetLatestDecisionAsync(interview.JobId, interview.CandidateId, token);
                if (decision?.DecisionType != DecisionType.Shortlist)
                    throw new InvalidOperationException("Candidate is no longer Shortlisted for this job.");
                var publicBase = WebhookSecurity.ValidateEndpoint(_n8n.PublicBaseUrl);
                if (publicBase.AbsolutePath != "/" || !string.IsNullOrEmpty(publicBase.Query))
                    throw new InvalidOperationException("N8n:PublicBaseUrl must be an origin URL.");
                var deliveryDetails = await persistence.GetAutomationDetailsAsync(interview.Id, null, token);
                if (deliveryDetails == null || string.IsNullOrWhiteSpace(deliveryDetails.RecipientEmail))
                    throw new InvalidOperationException("Interview recipient is unavailable.");
                var invitationToken = services.GetRequiredService<IInterviewTokenService>()
                    .GenerateInvitationToken(interview.Id, interview.CandidateId);
                var envelope = JsonNode.Parse(item.Payload)?.AsObject() ?? new JsonObject();
                envelope["InvitationUrl"] = new Uri(publicBase, "/#interview=" + Uri.EscapeDataString(invitationToken)).AbsoluteUri;
                envelope["CandidateId"] = interview.CandidateId.ToString();
                envelope["JobId"] = interview.JobId.ToString();
                envelope["RecipientEmail"] = deliveryDetails.RecipientEmail;
                payload = envelope.ToJsonString();
            }
            else if (item.EventType == "InterviewConfirmed")
            {
                var envelope = JsonNode.Parse(item.Payload)?.AsObject() ?? throw new InvalidOperationException("Interview confirmation payload is invalid.");
                if (!Guid.TryParse(envelope["SlotId"]?.GetValue<string>(), out var slotId))
                    throw new InvalidOperationException("Interview confirmation slot is missing.");
                var deliveryDetails = await persistence.GetAutomationDetailsAsync(interview.Id, slotId, token);
                if (deliveryDetails == null || string.IsNullOrWhiteSpace(deliveryDetails.RecipientEmail) ||
                    !deliveryDetails.SlotStartTime.HasValue || !deliveryDetails.SlotEndTime.HasValue)
                    throw new InvalidOperationException("Booked interview delivery details are unavailable.");
                envelope["RecipientEmail"] = deliveryDetails.RecipientEmail;
                envelope["StartTimeUtc"] = deliveryDetails.SlotStartTime.Value.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
                envelope["EndTimeUtc"] = deliveryDetails.SlotEndTime.Value.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
                payload = envelope.ToJsonString();
            }
            else throw new InvalidOperationException("Unsupported interview automation event.");

            if (!await automation.SendEventAsync(item.Id.ToString(), item.EventType, payload, token))
                throw new AutomationOutcomeUncertainException();
            if (!await persistence.CompleteOutboxEventAsync(item.Id, item.AttemptCount, token))
                _logger.LogWarning("Outbox {OutboxId} completion rejected because ownership expired.", item.Id);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Leave the durable lease for recovery; shutdown is not a delivery failure.
            throw;
        }
        catch (AutomationOutcomeUncertainException)
        {
            await persistence.MarkOutboxEventUncertainAsync(item.Id, item.AttemptCount, token);
            _logger.LogWarning("Outbox {OutboxId} has an uncertain delivery outcome and requires reconciliation.", item.Id);
        }
        catch (Exception ex)
        {
            var transient = ex is HttpRequestException or OperationCanceledException;
            DateTimeOffset? retryAt = transient && item.AttemptCount < _options.MaxAttempts
                ? DateTimeOffset.UtcNow + TimeSpan.FromMilliseconds(_options.RetryBaseDelay.TotalMilliseconds * Math.Pow(2, item.AttemptCount))
                : null;
            // Persist a category, never HTTP payloads, URLs, or token-bearing exceptions.
            await persistence.FailOutboxEventAsync(item.Id, item.AttemptCount,
                transient ? "Automation transport failure." : "Automation configuration or contract failure.", retryAt, token);
            _logger.LogWarning("Outbox {OutboxId} attempt {AttemptCount} failed; retryable={Retryable}.", item.Id, item.AttemptCount, retryAt != null);
        }
    }
}


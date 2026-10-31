using System;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CVFlow.Infrastructure.Automation;

public class N8nAdapter : IN8nAdapter
{
    private const int MaxAcknowledgementBytes = 16 * 1024;
    public bool IsEnabled => _options.IsEnabled;
    private readonly HttpClient _httpClient;
    private readonly N8nOptions _options;
    private readonly ILogger<N8nAdapter> _logger;

    public N8nAdapter(HttpClient httpClient, IOptions<N8nOptions> options, ILogger<N8nAdapter> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<bool> SendEventAsync(string eventId, string eventType, string payloadJson, CancellationToken cancellationToken)
    {
        if (!_options.IsEnabled)
        {
            throw new InvalidOperationException("N8n integration is disabled; no delivery was attempted.");
        }

        if (string.IsNullOrWhiteSpace(_options.WebhookUrl) || string.IsNullOrWhiteSpace(_options.WebhookSecret))
        {
            _logger.LogError("N8n integration is enabled but missing URL or Secret.");
            throw new InvalidOperationException("N8n integration is enabled but missing configuration.");
        }

        var endpoint = WebhookSecurity.ValidateEndpoint(_options.WebhookUrl);

        // We assume payloadJson is already valid JSON. Wrap it so we have a consistent envelope.
        var wrapper = new
        {
            eventId = eventId,
            eventType = eventType,
            payload = JsonSerializer.Deserialize<object>(payloadJson ?? "{}")
        };
        
        var requestBodyBytes = JsonSerializer.SerializeToUtf8Bytes(wrapper);

        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
        var signature = Convert.ToHexString(WebhookSecurity.Sign(timestamp, requestBodyBytes, _options.WebhookSecret)).ToLowerInvariant();

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new ByteArrayContent(requestBodyBytes)
        };
        request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        request.Headers.Add("x-cvflow-signature", signature);
        request.Headers.Add("x-cvflow-timestamp", timestamp);

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.OK)
            {
                if (!await HasValidAcknowledgementAsync(response.Content, eventId, cancellationToken))
                {
                    _logger.LogWarning("n8n acknowledgement could not confirm event {EventId}.", eventId);
                    throw new AutomationOutcomeUncertainException();
                }
                return true;
            }
            
            var statusCode = (int)response.StatusCode;
            if (statusCode == 408 || statusCode == 409 || statusCode == 425 || statusCode == 429 ||
                statusCode >= 500 || (statusCode >= 200 && statusCode < 300))
            {
                _logger.LogWarning("n8n delivery outcome is uncertain for event {EventId}: {StatusCode}.", eventId, statusCode);
                throw new AutomationOutcomeUncertainException();
            }
            else
            {
                // To avoid logging sensitive Candidate payloads in exception messages, just log status.
                _logger.LogError("Non-transient error sending event {EventId} to n8n: {StatusCode}", eventId, statusCode);
                throw new InvalidOperationException($"Non-transient error sending event to n8n. Status: {statusCode}");
            }
        }
        catch (HttpRequestException)
        {
            _logger.LogWarning("Transport failed while delivering event {EventId}; outcome is uncertain.", eventId);
            throw new AutomationOutcomeUncertainException();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Delivery timed out for event {EventId}; outcome is uncertain.", eventId);
            throw new AutomationOutcomeUncertainException();
        }
        catch (System.IO.IOException)
        {
            _logger.LogWarning("Acknowledgement stream failed for event {EventId}; outcome is uncertain.", eventId);
            throw new AutomationOutcomeUncertainException();
        }
    }

    private static async Task<bool> HasValidAcknowledgementAsync(HttpContent content, string expectedEventId,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(content.Headers.ContentType?.MediaType, "application/json", StringComparison.OrdinalIgnoreCase))
            return false;

        if (content.Headers.ContentLength is > MaxAcknowledgementBytes)
            return false;

        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        var buffer = new byte[MaxAcknowledgementBytes + 1];
        var length = 0;
        while (length < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(length, buffer.Length - length), cancellationToken);
            if (read == 0) break;
            length += read;
        }

        if (length == 0 || length > MaxAcknowledgementBytes)
            return false;

        try
        {
            using var document = JsonDocument.Parse(buffer.AsMemory(0, length));
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object &&
                   root.TryGetProperty("accepted", out var accepted) && accepted.ValueKind == JsonValueKind.True &&
                   root.TryGetProperty("eventId", out var eventId) && eventId.ValueKind == JsonValueKind.String &&
                   string.Equals(eventId.GetString(), expectedEventId, StringComparison.Ordinal);
        }
        catch (JsonException)
        {
            return false;
        }
    }

}

using System.Security.Cryptography;
using System.Text.Json;

namespace CVFlow.Api.Controllers;

internal static class N8nWebhookPayloadFingerprint
{
    private static readonly JsonSerializerOptions LegacyJsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static string Serialize(N8nWebhookPayload payload)
    {
        var digest = Convert.ToHexString(SHA256.HashData(CanonicalBytes(payload)));
        return JsonSerializer.Serialize(new { fingerprintVersion = 1, sha256 = digest });
    }

    public static bool Matches(string storedPayload, N8nWebhookPayload incoming)
    {
        try
        {
            using var document = JsonDocument.Parse(storedPayload);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("fingerprintVersion", out var version))
            {
                if (version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var versionNumber) || versionNumber != 1 ||
                    !root.TryGetProperty("sha256", out var hash) || hash.ValueKind != JsonValueKind.String)
                    return false;
                var expected = Convert.FromHexString(hash.GetString()!);
                return expected.Length == SHA256.HashSizeInBytes &&
                    CryptographicOperations.FixedTimeEquals(expected, SHA256.HashData(CanonicalBytes(incoming)));
            }

            // Existing rows contain the original JSON payload; keep their dedup behavior during rollout.
            var original = JsonSerializer.Deserialize<N8nWebhookPayload>(storedPayload, LegacyJsonOptions);
            return original != null && original.EventType == incoming.EventType &&
                original.InterviewId == incoming.InterviewId && original.SlotId == incoming.SlotId &&
                original.CalendarEventId == incoming.CalendarEventId && original.MeetingUrl == incoming.MeetingUrl;
        }
        catch (JsonException) { return false; }
        catch (FormatException) { return false; }
    }

    private static byte[] CanonicalBytes(N8nWebhookPayload payload) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        payload.EventType,
        payload.InterviewId,
        payload.SlotId,
        payload.CalendarEventId,
        payload.MeetingUrl
    });
}

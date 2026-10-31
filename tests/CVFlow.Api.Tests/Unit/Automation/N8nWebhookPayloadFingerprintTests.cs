using System.Text.Json;
using CVFlow.Api.Controllers;
using Xunit;

namespace CVFlow.Api.Tests.Unit.Automation;

public class N8nWebhookPayloadFingerprintTests
{
    private static N8nWebhookPayload Payload() => new()
    {
        EventId = "event-1",
        EventType = "InterviewCalendarCreated",
        InterviewId = Guid.Parse("22222222-2222-4222-8222-222222222222"),
        SlotId = Guid.Parse("66666666-6666-4666-8666-666666666666"),
        CalendarEventId = "calendar-event-1",
        MeetingUrl = "https://meet.example.invalid/private-room"
    };

    [Fact]
    public void Fingerprint_DeduplicatesEquivalentPayloadWithoutStoringMeetingUrl()
    {
        var payload = Payload();
        var stored = N8nWebhookPayloadFingerprint.Serialize(payload);

        Assert.DoesNotContain(payload.MeetingUrl!, stored, StringComparison.Ordinal);
        Assert.DoesNotContain(payload.CalendarEventId!, stored, StringComparison.Ordinal);
        Assert.True(N8nWebhookPayloadFingerprint.Matches(stored, Payload()));
    }

    [Theory]
    [InlineData("EventType")]
    [InlineData("InterviewId")]
    [InlineData("SlotId")]
    [InlineData("CalendarEventId")]
    [InlineData("MeetingUrl")]
    public void Fingerprint_RejectsMeaningfulPayloadChange(string changedField)
    {
        var original = Payload();
        var stored = N8nWebhookPayloadFingerprint.Serialize(original);
        var changed = Payload();
        switch (changedField)
        {
            case "EventType": changed.EventType = "Other"; break;
            case "InterviewId": changed.InterviewId = Guid.NewGuid(); break;
            case "SlotId": changed.SlotId = Guid.NewGuid(); break;
            case "CalendarEventId": changed.CalendarEventId = "calendar-event-2"; break;
            case "MeetingUrl": changed.MeetingUrl = "https://meet.example.invalid/other-room"; break;
        }

        Assert.False(N8nWebhookPayloadFingerprint.Matches(stored, changed));
    }

    [Fact]
    public void LegacyPayload_RemainsComparableDuringRollout()
    {
        var legacy = JsonSerializer.Serialize(Payload());

        Assert.True(N8nWebhookPayloadFingerprint.Matches(legacy, Payload()));
        var changed = Payload();
        changed.MeetingUrl = "https://meet.example.invalid/other-room";
        Assert.False(N8nWebhookPayloadFingerprint.Matches(legacy, changed));
    }

    [Theory]
    [InlineData("not-json")]
    [InlineData("{\"fingerprintVersion\":2,\"sha256\":\"00\"}")]
    [InlineData("{\"fingerprintVersion\":1,\"sha256\":\"not-hex\"}")]
    [InlineData("{\"fingerprintVersion\":1,\"sha256\":\"00\"}")]
    public void MalformedOrUnsupportedStoredFingerprint_FailsClosed(string stored)
        => Assert.False(N8nWebhookPayloadFingerprint.Matches(stored, Payload()));
}

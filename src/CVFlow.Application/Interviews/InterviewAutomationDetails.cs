namespace CVFlow.Application.Interviews;

/// <summary>Minimal candidate delivery data for an approved interview automation event.</summary>
public sealed record InterviewAutomationDetails(
    string RecipientEmail,
    DateTimeOffset? SlotStartTime,
    DateTimeOffset? SlotEndTime);

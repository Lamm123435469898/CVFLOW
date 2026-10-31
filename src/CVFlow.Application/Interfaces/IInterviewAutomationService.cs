namespace CVFlow.Application.Interfaces;

public interface IInterviewAutomationService
{
    bool IsEnabled { get; }
    Task<bool> SendEventAsync(string eventId, string eventType, string payloadJson, CancellationToken cancellationToken);
}

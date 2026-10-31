namespace CVFlow.Infrastructure.Automation;

/// <summary>
/// The receiver may have accepted an event, but CVFlow cannot prove the outcome.
/// Such deliveries must not be retried automatically.
/// </summary>
public sealed class AutomationOutcomeUncertainException : InvalidOperationException
{
    public AutomationOutcomeUncertainException() : base("Automation delivery outcome is uncertain.") { }
}

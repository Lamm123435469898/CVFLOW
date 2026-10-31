namespace CVFlow.Application.AI.Exceptions;

// No provider request was authorized by the budget gate. Never expose backing-store diagnostics.
public sealed class AIRequestBudgetException(bool unconfirmed) : AIEngineException(
    unconfirmed ? "Provider request budget could not be confirmed." : "Provider request budget denied.")
{
    public bool Unconfirmed { get; } = unconfirmed;
}

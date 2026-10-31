using System;

namespace CVFlow.Application.AI.Exceptions;

public class AIEngineException : Exception
{
    public bool IsTransient { get; }

    public AIEngineException(string message, bool isTransient = false) : base(message)
    {
        IsTransient = isTransient;
    }

    public AIEngineException(string message, Exception innerException, bool isTransient = false) : base(message, innerException)
    {
        IsTransient = isTransient;
    }
}

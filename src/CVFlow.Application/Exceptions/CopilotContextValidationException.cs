using System;

namespace CVFlow.Application.Exceptions;

public class CopilotContextValidationException : Exception
{
    public CopilotContextValidationException(string message) : base(message)
    {
    }
}

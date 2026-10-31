using System;

namespace CVFlow.Application.AI.Exceptions;

public class AIConfigurationException : Exception
{
    public AIConfigurationException(string message) : base(message) { }
    
    public AIConfigurationException(string message, Exception innerException) : base(message, innerException) { }
}

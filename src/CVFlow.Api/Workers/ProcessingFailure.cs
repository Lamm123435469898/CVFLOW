using CVFlow.Application.AI.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Api.Workers;

// Error codes are deliberately finite. Exception messages/inner exceptions can contain
// provider content, file paths, SQL details or credentials and must not be queued/logged.
internal static class ProcessingFailure
{
    internal static string Code(Exception error) => error switch
    {
        AIConfigurationException => "AI_CONFIGURATION",
        AIRequestBudgetException { Unconfirmed: true } => "AI_BUDGET_UNCONFIRMED",
        AIRequestBudgetException => "AI_BUDGET_EXHAUSTED",
        AIEngineException { IsTransient: true } => "AI_PROVIDER_TRANSIENT",
        AIEngineException => "AI_PROVIDER_FAILURE",
        OperationCanceledException => "PROCESSING_CANCELLED",
        FileNotFoundException or DirectoryNotFoundException => "CV_FILE_MISSING",
        FormatException or InvalidDataException => "INVALID_PROCESSING_DATA",
        DbUpdateException => "PERSISTENCE_FAILURE",
        CVFlow.Application.Exceptions.ConcurrencyConflictException => "PROCESSING_CONFLICT",
        _ => "PROCESSING_FAILURE"
    };
}

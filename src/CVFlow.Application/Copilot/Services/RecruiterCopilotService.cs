using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.AI;
using CVFlow.Application.Auth;
using CVFlow.Application.Copilot.Models;
using CVFlow.Application.Copilot.Validation;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace CVFlow.Application.Copilot.Services;

public class RecruiterCopilotService : IRecruiterCopilotService
{
    private readonly ICopilotContextQueryService _contextQueryService;
    private readonly IAIService _aiService;
    private readonly ICopilotCitationValidator _citationValidator;
    private readonly IJobAccessAuthorizer _authorizer;
    private readonly ILogger<RecruiterCopilotService>? _logger;

    public RecruiterCopilotService(
        ICopilotContextQueryService contextQueryService,
        IAIService aiService,
        ICopilotCitationValidator citationValidator,
        IJobAccessAuthorizer authorizer,
        ILogger<RecruiterCopilotService>? logger = null)
    {
        _contextQueryService = contextQueryService ?? throw new ArgumentNullException(nameof(contextQueryService));
        _aiService = aiService ?? throw new ArgumentNullException(nameof(aiService));
        _citationValidator = citationValidator ?? throw new ArgumentNullException(nameof(citationValidator));
        _authorizer = authorizer ?? throw new ArgumentNullException(nameof(authorizer));
        _logger = logger;
    }

    public async Task<CopilotAnalysisResult> AskAsync(
        Guid runId,
        Guid candidateId,
        string? question,
        CancellationToken cancellationToken = default)
    {
        // Authorize the run's owning Job before loading candidate context or calling the AI provider.
        await _authorizer.RequireRunAccessAsync(runId, cancellationToken);

        if (question != null && question.Length > 1000)
        {
            throw new ArgumentException("Question exceeds maximum length of 1000 characters.", nameof(question));
        }

        CopilotPromptContext context;
        try
        {
            context = await _contextQueryService.GetContextAsync(runId, candidateId, cancellationToken);
        }
        catch (CopilotContextValidationException ex) when (ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
        {
            throw new KeyNotFoundException(ex.Message, ex);
        }

        if (context == null)
        {
            throw new KeyNotFoundException($"Copilot context not found for RunId '{runId}' and CandidateId '{candidateId}'.");
        }

        var rawResult = await _aiService.GenerateCopilotResponseAsync(context, question, cancellationToken);

        var validatedCitations = new List<CopilotCitationDto>();
        if (rawResult.Citations != null)
        {
            foreach (var citation in rawResult.Citations)
            {
                var validation = _citationValidator.ValidateCitation(
                    context,
                    citation.JobRequirementId,
                    citation.Quote,
                    citation.SourceReference);

                if (validation.IsValid && validation.ValidatedJobRequirementId.HasValue &&
                    !string.IsNullOrWhiteSpace(validation.ValidatedQuote))
                {
                    validatedCitations.Add(new CopilotCitationDto(
                        validation.ValidatedJobRequirementId.Value,
                        validation.ValidatedQuote,
                        validation.ValidatedSourceReference));
                }
                else
                {
                    // Validator diagnostics may contain an untrusted provider source reference.
                    // Keep the rejection observable without copying CV/provider content into logs.
                    _logger?.LogWarning("Dropped invalid copilot citation for Requirement {ReqId}.",
                        citation.JobRequirementId);
                    
                    return new CopilotAnalysisResult(
                        "AI đã trả lời nhưng trích dẫn chưa khớp với CV hoặc minh chứng của hồ sơ này, nên câu trả lời chưa được hiển thị. Đây là lỗi kiểm chứng câu trả lời, không phải kết luận ứng viên thiếu kỹ năng.",
                        Array.Empty<string>(),
                        Array.Empty<string>(),
                        Array.Empty<CopilotCitationDto>(),
                        Array.Empty<string>(),
                        "Fallback"
                    );
                }
            }
        }

        // A provider can return persuasive prose and an empty citation array. Never
        // present that as evidence-based analysis merely because no invalid item existed.
        if (validatedCitations.Count == 0)
        {
            return new CopilotAnalysisResult(
                "AI chưa kèm đoạn trích từ CV hoặc minh chứng để hỗ trợ câu trả lời này. Chưa thể kết luận CV có hay không có thông tin được hỏi.",
                Array.Empty<string>(), Array.Empty<string>(), Array.Empty<CopilotCitationDto>(),
                Array.Empty<string>(), "Fallback");
        }

        return new CopilotAnalysisResult(
            rawResult.Answer ?? string.Empty,
            rawResult.Strengths ?? Array.Empty<string>(),
            rawResult.Gaps ?? Array.Empty<string>(),
            validatedCitations,
            rawResult.SuggestedInterviewQuestions ?? Array.Empty<string>(),
            rawResult.ContextCoverage ?? "Standard");
    }
}

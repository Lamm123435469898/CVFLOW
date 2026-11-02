using System;
using CVFlow.Application.Copilot.Models;
using System.Linq;

namespace CVFlow.Application.Copilot.Validation;

public record CopilotCitationValidationResult(
    bool IsValid,
    string? ErrorMessage,
    Guid? ValidatedJobRequirementId,
    string? ValidatedQuote,
    string? ValidatedSourceReference
);

public interface ICopilotCitationValidator
{
    /// <summary>
    /// Validates an AI-generated citation against the server-controlled context catalog.
    /// </summary>
    CopilotCitationValidationResult ValidateCitation(
        CopilotPromptContext context,
        Guid jobRequirementId,
        string? citationQuote,
        string? sourceReference);
}

public class CopilotCitationValidator : ICopilotCitationValidator
{
    public CopilotCitationValidationResult ValidateCitation(
        CopilotPromptContext context, 
        Guid jobRequirementId, 
        string? citationQuote, 
        string? sourceReference)
    {
        // 1. JobRequirementId must belong to the selected historical requirement set
        var requirement = context.Requirements.FirstOrDefault(r => r.JobRequirementId == jobRequirementId);
        if (requirement == null)
        {
            return new CopilotCitationValidationResult(false, $"JobRequirementId {jobRequirementId} does not belong to the historical context.", null, null, null);
        }

        // A CV quote is a distinct source, not a newly calculated screening result.
        // The context query has already resolved the authorized candidate's single CV.
        if (sourceReference == "candidate-resume")
        {
            if (string.IsNullOrWhiteSpace(citationQuote) || citationQuote.Trim().Length < 5 ||
                string.IsNullOrWhiteSpace(context.Candidate.ResumeText) ||
                !context.Candidate.ResumeText.Contains(citationQuote, StringComparison.OrdinalIgnoreCase))
                return new(false, "Resume citation is not supported by the selected candidate's CV.", null, null, null);
            return new(true, null, requirement.JobRequirementId, citationQuote, "candidate-resume");
        }

        // 2 & 3. SourceReference must match the approved source in the retrieved context
        if (!string.IsNullOrWhiteSpace(sourceReference) && sourceReference != requirement.Evidence?.SourceReference)
        {
            return new CopilotCitationValidationResult(false, $"SourceReference '{sourceReference}' does not match the approved source in the context.", null, null, null);
        }

        // 4. The quote must match the approved source text according to an explicitly documented comparison rule.
        // Comparison Rule: The citation quote must be a case-insensitive substring of the server-controlled evidence text.
        if (citationQuote != null)
        {
            if (string.IsNullOrWhiteSpace(citationQuote))
            {
                return new CopilotCitationValidationResult(false, "Citation quote cannot be empty or whitespace.", null, null, null);
            }

            if (citationQuote.Trim().Length < 5)
            {
                return new CopilotCitationValidationResult(false, "Citation quote is too short to be validated as meaningful evidence.", null, null, null);
            }

            if (string.IsNullOrWhiteSpace(requirement.Evidence?.EvidenceText))
            {
                // Missing evidence quote must not be represented as a fabricated citation.
                return new CopilotCitationValidationResult(false, "Citation quote provided, but no evidence text exists in the context for this requirement.", null, null, null);
            }

            if (!requirement.Evidence.EvidenceText.Contains(citationQuote, StringComparison.OrdinalIgnoreCase))
            {
                return new CopilotCitationValidationResult(false, "Citation quote is not a valid substring of the server-controlled evidence text.", null, null, null);
            }
        }

        // 5. AI-generated IDs or references cannot create new evidence entries.
        // This is satisfied because we only return validated fields from the context.

        return new CopilotCitationValidationResult(
            IsValid: true,
            ErrorMessage: null,
            ValidatedJobRequirementId: requirement.JobRequirementId,
            ValidatedQuote: citationQuote,
            ValidatedSourceReference: requirement.Evidence?.SourceReference
        );
    }
}

using System.ComponentModel.DataAnnotations;

namespace CVFlow.Api.Models.Copilot;

/// <summary>
/// Request body for asking the Recruiter Copilot a question regarding a candidate's screening evaluation.
/// 
/// Security and Integrity Invariants:
/// - Question is optional: null, missing, empty, or whitespace triggers a comprehensive summary.
/// - Question length cannot exceed 1000 characters.
/// - Does not accept client-controlled actor identity, role, scores, decisions, or ground truth overrides.
/// </summary>
public sealed class AskCopilotRequest
{
    /// <summary>
    /// Optional question to ask the Recruiter Copilot.
    /// If null, empty, or whitespace, the copilot generates a general candidate evaluation summary.
    /// Maximum length is 1000 characters.
    /// </summary>
    [MaxLength(1000, ErrorMessage = "Question cannot exceed 1000 characters.")]
    public string? Question { get; set; }
}

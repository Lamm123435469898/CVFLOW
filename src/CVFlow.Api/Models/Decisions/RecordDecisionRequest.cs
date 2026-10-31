using System;
using System.ComponentModel.DataAnnotations;

namespace CVFlow.Api.Models.Decisions;

/// <summary>
/// Request body for recording a recruiter's decision on a candidate for a specific job.
/// 
/// Actor identity (UserId) comes exclusively from ICurrentUser (JWT sub claim).
/// JobId and CandidateId come from the route. 
/// Neither may be supplied in the body.
/// </summary>
public sealed class RecordDecisionRequest
{
    /// <summary>
    /// The recruiter's decision. Must be exactly one of: Shortlist, OnHold, Reject.
    /// </summary>
    [Required]
    public string Decision { get; set; } = string.Empty;

    /// <summary>
    /// Optional recruiter notes. May be null or omitted.
    /// </summary>
    public string? Notes { get; set; }
}

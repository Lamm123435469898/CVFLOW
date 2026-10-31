using System;

namespace CVFlow.Api.Models.Decisions;

/// <summary>
/// Safe response representing the effective candidate decision.
/// 
/// NEVER exposes: PasswordHash, User entity, JWT token, EF navigation properties.
/// Returns the effective decision — either the newly recorded or the existing (idempotent NO-OP) decision.
/// </summary>
public sealed class RecordDecisionResponse
{
    /// <summary>The unique ID of the effective decision row.</summary>
    public Guid DecisionId { get; init; }

    /// <summary>The job this decision applies to.</summary>
    public Guid JobId { get; init; }

    /// <summary>The candidate this decision applies to.</summary>
    public Guid CandidateId { get; init; }

    /// <summary>The decision: Shortlist, OnHold, or Reject.</summary>
    public string Decision { get; init; } = string.Empty;

    /// <summary>Optional recruiter notes.</summary>
    public string? Notes { get; init; }

    /// <summary>
    /// The UserId of the actor who created this decision row.
    /// For idempotent NO-OP returns, this will be the original recorder's UserId.
    /// </summary>
    public Guid ActorUserId { get; init; }
}

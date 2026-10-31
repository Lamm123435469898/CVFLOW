using System;
using CVFlow.Domain.ValueObjects;

namespace CVFlow.Domain.Entities;

public class JobRequirement
{
    public Guid Id { get; init; }
    public Guid JobId { get; init; }
    public string Category { get; init; }
    public string Requirement { get; init; }
    public bool IsHardRequirement { get; private set; }
    public EvaluationRule? EvaluationRule { get; private set; }
    public bool IsConfirmed { get; set; }
    public int Version { get; init; }

    public JobRequirement(Guid id, Guid jobId, string category, string requirement, int version = 1)
    {
        if (version <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(version), "Version must be strictly positive.");
        }
        if (string.IsNullOrWhiteSpace(category))
        {
            throw new ArgumentException("Category cannot be empty.", nameof(category));
        }
        if (category.Length > 100)
        {
            throw new ArgumentException("Category exceeds maximum allowed length.", nameof(category));
        }
        if (string.IsNullOrWhiteSpace(requirement))
        {
            throw new ArgumentException("Requirement cannot be empty.", nameof(requirement));
        }

        Id = id;
        JobId = jobId;
        Category = category;
        Requirement = requirement;
        Version = version;
        
        IsHardRequirement = false;
        IsConfirmed = false;
        EvaluationRule = null;
    }

    public void SetConfiguration(bool isHardRequirement, EvaluationRule? evaluationRule)
    {
        if (!isHardRequirement && evaluationRule != null)
        {
            throw new InvalidOperationException("Optional requirements cannot have an evaluation rule.");
        }

        IsHardRequirement = isHardRequirement;
        EvaluationRule = evaluationRule;
    }
}

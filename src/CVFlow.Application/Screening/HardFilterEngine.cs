using System;
using System.Collections.Generic;
using System.Linq;
using CVFlow.Application.Screening.Models;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;

namespace CVFlow.Application.Screening;

public class HardFilterEngine : IHardFilterEngine
{
    public HardFilterEvaluationResult Evaluate(Candidate candidate, IReadOnlyList<JobRequirement> requirements)
    {
        var hardRequirements = requirements.Where(r => r.IsHardRequirement).ToList();

        if (hardRequirements.Count == 0)
        {
            return new HardFilterEvaluationResult(HardFilterStatus.Pass, Array.Empty<HardFilterRequirementResult>());
        }

        var results = new List<HardFilterRequirementResult>(hardRequirements.Count);
        bool hasFail = false;
        bool hasUnknown = false;

        foreach (var req in hardRequirements)
        {
            var status = EvaluateRequirement(candidate, req);
            results.Add(new HardFilterRequirementResult(req.Id, status));

            if (status == HardFilterStatus.Fail) hasFail = true;
            else if (status == HardFilterStatus.Unknown) hasUnknown = true;
        }

        var aggregate = hasFail ? HardFilterStatus.Fail
                      : hasUnknown ? HardFilterStatus.Unknown
                      : HardFilterStatus.Pass;

        return new HardFilterEvaluationResult(aggregate, results);
    }

    private HardFilterStatus EvaluateRequirement(Candidate candidate, JobRequirement requirement)
    {
        if (requirement.EvaluationRule == null)
        {
            return HardFilterStatus.Unknown;
        }

        if (requirement.EvaluationRule.Type != "required_skill")
        {
            throw new InvalidOperationException($"Unsupported EvaluationRule Type: {requirement.EvaluationRule.Type}");
        }

        if (requirement.EvaluationRule.Operator != "equals_normalized")
        {
            throw new InvalidOperationException($"Unsupported EvaluationRule Operator: {requirement.EvaluationRule.Operator}");
        }

        bool hasUsableSkills = candidate.Skills != null && 
                               candidate.Skills.Any(s => !string.IsNullOrWhiteSpace(s));

        if (!hasUsableSkills)
        {
            return HardFilterStatus.Unknown;
        }

        var requiredSkill = requirement.EvaluationRule.Value;
        
        bool isMatch = candidate.Skills!.Any(candidateSkill => 
            !string.IsNullOrWhiteSpace(candidateSkill) &&
            candidateSkill.Trim().Equals(requiredSkill, StringComparison.OrdinalIgnoreCase)
        );

        return isMatch ? HardFilterStatus.Pass : HardFilterStatus.Fail;
    }
}

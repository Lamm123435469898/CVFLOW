using System.Collections.Generic;
using CVFlow.Domain.Enums;

namespace CVFlow.Application.Screening.Models;

public record HardFilterEvaluationResult(
    HardFilterStatus AggregateStatus,
    IReadOnlyList<HardFilterRequirementResult> RequirementResults
);

using System.Collections.Generic;
using CVFlow.Application.Screening.Models;
using CVFlow.Domain.Entities;

namespace CVFlow.Application.Screening;

public interface IHardFilterEngine
{
    HardFilterEvaluationResult Evaluate(Candidate candidate, IReadOnlyList<JobRequirement> requirements);
}

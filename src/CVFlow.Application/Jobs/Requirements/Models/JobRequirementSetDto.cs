using System;
using System.Collections.Generic;

namespace CVFlow.Application.Jobs.Requirements.Models;

public class JobRequirementSetDto
{
    public int Version { get; init; }
    public bool IsConfirmed { get; init; }
    public IReadOnlyList<JobRequirementDto> Requirements { get; init; } = Array.Empty<JobRequirementDto>();
}

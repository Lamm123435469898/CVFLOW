using System;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Entities;

public class ScreeningRun
{
    public Guid Id { get; init; }
    public Guid JobId { get; init; }
    public int RequirementVersion { get; init; }
    public ScreeningRunStatus Status { get; set; }
    public Guid? CreatedBy { get; init; }

    public ScreeningRun(Guid id, Guid jobId, int requirementVersion)
    {
        if (requirementVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(requirementVersion), "RequirementVersion must be strictly positive.");
        }

        Id = id;
        JobId = jobId;
        RequirementVersion = requirementVersion;
        Status = ScreeningRunStatus.Pending;
    }
}

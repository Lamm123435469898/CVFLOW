using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CVFlow.Api.Models.Screening;

public class StartScreeningRequest
{
    [MaxLength(CVFlow.Application.Jobs.RecruitmentInputLimits.MaxScreeningCandidates)]
    public List<Guid>? CandidateIds { get; set; }
}

using System;
using System.Collections.Generic;
using CVFlow.Domain.Entities;

namespace CVFlow.Application.Screening;

public interface ICandidateRankingEngine
{
    IReadOnlyDictionary<Guid, int?> RankCandidates(IReadOnlyList<CandidateScreeningResult> results);
}

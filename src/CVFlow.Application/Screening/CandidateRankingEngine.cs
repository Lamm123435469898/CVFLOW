using System;
using System.Collections.Generic;
using System.Linq;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;

namespace CVFlow.Application.Screening;

public class CandidateRankingEngine : ICandidateRankingEngine
{
    public IReadOnlyDictionary<Guid, int?> RankCandidates(IReadOnlyList<CandidateScreeningResult> results)
    {
        if (results == null) throw new ArgumentNullException(nameof(results));

        var ranksByCandidateId = new Dictionary<Guid, int?>();
        if (results.Count == 0)
        {
            return ranksByCandidateId;
        }

        // Enforce ranking scope: strictly to ONE ScreeningRun
        var distinctRunIds = results.Select(r => r.RunId).Distinct().ToList();
        if (distinctRunIds.Count > 1)
        {
            throw new ArgumentException("All CandidateScreeningResults must belong to the same ScreeningRun.", nameof(results));
        }

        // Participating candidates: PASS or UNKNOWN with non-null OverallScore
        var participating = results
            .Where(r => r.HardRequirementResult != HardFilterStatus.Fail && r.OverallScore.HasValue)
            .OrderByDescending(r => r.OverallScore!.Value)
            .ThenBy(r => r.CandidateId)
            .ToList();

        // Assign unique sequential ranks 1, 2, ..., N
        int currentRank = 1;
        foreach (var candidate in participating)
        {
            candidate.Rank = currentRank;
            ranksByCandidateId[candidate.CandidateId] = currentRank;
            currentRank++;
        }

        // Non-participating candidates: FAIL or candidates missing non-null overall score
        var nonParticipating = results
            .Where(r => r.HardRequirementResult == HardFilterStatus.Fail || !r.OverallScore.HasValue);

        foreach (var candidate in nonParticipating)
        {
            candidate.Rank = null;
            ranksByCandidateId[candidate.CandidateId] = null;
        }

        return ranksByCandidateId;
    }
}

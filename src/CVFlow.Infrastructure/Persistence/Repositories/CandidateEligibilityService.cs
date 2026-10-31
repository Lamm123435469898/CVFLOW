using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Screening;
using CVFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Persistence.Repositories;

public class CandidateEligibilityService : ICandidateEligibilityService
{
    private readonly CVFlowDbContext _context;

    public CandidateEligibilityService(CVFlowDbContext context)
    {
        _context = context;
    }

    public async Task<List<Guid>> GetEligibleCandidateIdsAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        return await _context.Resumes
            .Where(r => r.JobId == jobId && r.ParsingStatus == ResumeParsingStatus.Parsed && r.CandidateId != null)
            .Select(r => r.CandidateId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Guid>> ValidateAndGetEligibleCandidateIdsAsync(Guid jobId, List<Guid> candidateIds, CancellationToken cancellationToken = default)
    {
        var eligibleIds = await _context.Resumes
            .Where(r => r.JobId == jobId && r.ParsingStatus == ResumeParsingStatus.Parsed && r.CandidateId != null && candidateIds.Contains(r.CandidateId.Value))
            .Select(r => r.CandidateId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

        // Normalize candidateIds list by removing duplicates
        var requestedIds = candidateIds.Distinct().ToList();

        // If count doesn't match, some candidates are ineligible (or don't exist for this job)
        if (eligibleIds.Count != requestedIds.Count)
        {
            var invalidIds = requestedIds.Except(eligibleIds).ToList();
            throw new ArgumentException($"The following candidates are not eligible for this job: {string.Join(", ", invalidIds)}");
        }

        return eligibleIds;
    }
}

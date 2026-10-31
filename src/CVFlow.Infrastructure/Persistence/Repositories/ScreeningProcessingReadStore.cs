using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Persistence.Repositories;

public class ScreeningProcessingReadStore : IScreeningProcessingReadStore
{
    private readonly CVFlowDbContext _dbContext;

    public ScreeningProcessingReadStore(CVFlowDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ScreeningRun?> GetScreeningRunAsync(Guid screeningRunId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.ScreeningRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(sr => sr.Id == screeningRunId, cancellationToken);
    }

    public async Task<Candidate?> GetCandidateAsync(Guid candidateId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Candidates
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == candidateId, cancellationToken);
    }

    public async Task<IReadOnlyList<Resume>> GetParsedResumesAsync(Guid candidateId, Guid jobId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Resumes
            .AsNoTracking()
            .Where(r => r.CandidateId == candidateId && r.JobId == jobId && r.ParsingStatus == ResumeParsingStatus.Parsed)
            .ToListAsync(cancellationToken);
    }
}

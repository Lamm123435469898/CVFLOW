using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Jobs;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CVFlow.Application.Jobs.Analysis;

public class AnalyzeJobDescriptionService
{
    private readonly IJobRepository _jobRepository;
    private readonly IAIProcessingJobRepository _aiProcessingJobRepository;
    private readonly IJobAccessAuthorizer _authorizer;

    public AnalyzeJobDescriptionService(
        IJobRepository jobRepository, 
        IAIProcessingJobRepository aiProcessingJobRepository,
        IJobAccessAuthorizer authorizer)
    {
        _jobRepository = jobRepository;
        _aiProcessingJobRepository = aiProcessingJobRepository;
        _authorizer = authorizer;
    }

    public async Task<Guid?> AnalyzeJobDescriptionAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        await _authorizer.RequireJobAccessAsync(jobId, cancellationToken);

        var job = await _jobRepository.GetByIdAsync(jobId, cancellationToken);
        if (job == null) return null;

        RecruitmentInputLimits.Description(job.Description, required: true);

        var processingJobId = Guid.NewGuid();
        var payload = JsonSerializer.Serialize(new { });

        var aiProcessingJob = new AIProcessingJob(
            processingJobId,
            AIProcessingEntityType.Job,
            job.Id,
            "AnalyzeJobDescription",
            payload
        );

        return await _aiProcessingJobRepository.EnqueueJobAnalysisAsync(aiProcessingJob, job.Description!, cancellationToken);
    }
}

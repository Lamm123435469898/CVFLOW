using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Jobs.Models;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Application.Auth;
using CVFlow.Application.Exceptions;

namespace CVFlow.Application.Jobs;

public class JobService
{
    private readonly IJobRepository _jobRepository;
    private readonly IJobAccessAuthorizer _authorizer;

    public JobService(IJobRepository jobRepository, IJobAccessAuthorizer authorizer)
    {
        _jobRepository = jobRepository ?? throw new ArgumentNullException(nameof(jobRepository));
        _authorizer = authorizer ?? throw new ArgumentNullException(nameof(authorizer));
    }

    public async Task<JobResult> CreateJobAsync(CreateJobInput input, CancellationToken cancellationToken = default)
    {
        var actorId = _authorizer.RequireRecruitmentActor();
        RecruitmentInputLimits.Job(input.Title, input.Department, input.Description);
        var job = new Job(Guid.NewGuid(), input.Title)
        {
            CreatedBy = actorId,
            Department = input.Department,
            Description = input.Description
        };

        await _jobRepository.AddAsync(job, cancellationToken);

        return MapToResult(job);
    }

    public async Task<JobResult?> GetJobAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _authorizer.RequireJobAccessAsync(id, cancellationToken);
        var job = await _jobRepository.GetByIdAsync(id, cancellationToken);
        if (job == null) throw new RecruitmentAccessException(RecruitmentAccessFailure.ResourceNotFound);

        return MapToResult(job);
    }

    public async Task<JobResult?> UpdateJobAsync(Guid id, UpdateJobInput input, CancellationToken cancellationToken = default)
    {
        await _authorizer.RequireJobAccessAsync(id, cancellationToken);
        var job = await _jobRepository.GetByIdAsync(id, cancellationToken);
        if (job == null) throw new RecruitmentAccessException(RecruitmentAccessFailure.ResourceNotFound);

        RecruitmentInputLimits.Job(input.Title, input.Department, input.Description);
        job.Title = input.Title;
        job.Department = input.Department;
        job.Description = input.Description;

        await _jobRepository.UpdateAsync(job, cancellationToken);

        return MapToResult(job);
    }

    public async Task<JobResult?> ChangeJobStatusAsync(Guid id, JobStatus newStatus, CancellationToken cancellationToken = default)
    {
        await _authorizer.RequireJobAccessAsync(id, cancellationToken);
        var job = await _jobRepository.GetByIdAsync(id, cancellationToken);
        if (job == null) throw new RecruitmentAccessException(RecruitmentAccessFailure.ResourceNotFound);

        job.Status = newStatus;

        await _jobRepository.UpdateAsync(job, cancellationToken);

        return MapToResult(job);
    }

    private static JobResult MapToResult(Job job)
    {
        return new JobResult(job.Id, job.Title, job.Department, job.Description, job.Status);
    }
}

using CVFlow.Application.AI;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CVFlow.Api.Workers;

public class AIProcessingWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AIProcessingWorker> _logger;
    private readonly TimeSpan _pollingInterval = TimeSpan.FromSeconds(5);
    private readonly TimeSpan _staleRecoveryInterval = TimeSpan.FromMinutes(2);
    private DateTimeOffset _lastStaleRecovery = DateTimeOffset.MinValue;

    public AIProcessingWorker(IServiceProvider serviceProvider, ILogger<AIProcessingWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AIProcessingWorker is starting.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RecoverStaleJobsAsync(stoppingToken);
                var jobProcessed = await TryProcessNextJobAsync(stoppingToken);

                if (!jobProcessed)
                {
                    // No job found, wait before polling again
                    await Task.Delay(_pollingInterval, stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                // Graceful shutdown
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError("JD worker loop failed: {FailureCode}", ProcessingFailure.Code(ex));
                await Task.Delay(_pollingInterval, stoppingToken); // Prevent tight failure loop
            }
        }

        _logger.LogInformation("AIProcessingWorker is stopping.");
    }

    private async Task<bool> TryProcessNextJobAsync(CancellationToken stoppingToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var jobRepo = scope.ServiceProvider.GetRequiredService<IAIProcessingJobRepository>();

        var claimToken = Guid.NewGuid().ToString();
        var job = await jobRepo.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.AnalyzeJobDescription, AIProcessingEntityType.Job.ToString(), claimToken, stoppingToken);

        if (job == null)
        {
            return false;
        }

        _logger.LogInformation("Claimed AIProcessingJob {JobId} of type {JobType}", job.Id, job.JobType);

        try
        {
            stoppingToken.ThrowIfCancellationRequested();
            if (job.JobType != "AnalyzeJobDescription" || job.EntityType != AIProcessingEntityType.Job)
            {
                throw new InvalidOperationException($"Unsupported JobType: {job.JobType} or EntityType: {job.EntityType}");
            }

            var aiService = scope.ServiceProvider.GetRequiredService<IAIService>();
            var jobRequirementPersistence = scope.ServiceProvider.GetRequiredService<IJobRequirementPersistence>();
            var innerJobRepo = scope.ServiceProvider.GetRequiredService<CVFlow.Application.Jobs.IJobRepository>();
            
            // 1. Load Job Description
            var domainJob = await innerJobRepo.GetByIdAsync(job.EntityId, stoppingToken);
            stoppingToken.ThrowIfCancellationRequested();
            if (domainJob == null || string.IsNullOrWhiteSpace(domainJob.Description))
            {
                throw new InvalidOperationException($"Job {job.EntityId} not found or missing description.");
            }

            // 2. Call AI Service (outside of DB transaction)
            CVFlow.Application.Jobs.RecruitmentInputLimits.Description(domainJob.Description, required: true);
            var extractedResult = await aiService.ExtractJobRequirementsAsync(domainJob.Description, stoppingToken);
            stoppingToken.ThrowIfCancellationRequested();

            // 3. Conditionally complete job and persist requirements in atomic transaction
            await jobRequirementPersistence.CompleteJobAndSaveRequirementsAsync(
                job.Id,
                job.EntityId,
                claimToken,
                domainJob.Description,
                extractedResult.Requirements,
                stoppingToken
            );

            _logger.LogInformation("Successfully completed AIProcessingJob {JobId}", job.Id);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (CVFlow.Application.AI.Exceptions.AIConfigurationException ex)
        {
            stoppingToken.ThrowIfCancellationRequested();
            // Terminal Failed
            _logger.LogError("Terminal failure for AIProcessingJob {JobId}: {FailureCode}", job.Id, ProcessingFailure.Code(ex));
            await SetTerminalFailureAsync(scope, job.Id, claimToken, ProcessingFailure.Code(ex), stoppingToken);
        }
        catch (Exception ex)
        {
            stoppingToken.ThrowIfCancellationRequested();
            // Retryable (transient, schema error, etc)
            _logger.LogWarning("Retryable failure for AIProcessingJob {JobId}: {FailureCode}", job.Id, ProcessingFailure.Code(ex));
            await jobRepo.FailJobAsync(job.Id, claimToken, ProcessingFailure.Code(ex), stoppingToken);
        }

        return true;
    }

    private async Task SetTerminalFailureAsync(IServiceScope scope, Guid processingJobId, string claimToken, string error, CancellationToken ct)
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<CVFlow.Infrastructure.Persistence.CVFlowDbContext>();

        // Conditional update: zero rows if the claim was recovered by another worker,
        // so a stale terminal failure can never overwrite a newer claim.
        await dbContext.AIProcessingJobs
            .Where(j => j.Id == processingJobId
                && j.ClaimToken == claimToken
                && j.Status == AIProcessingJobStatus.Processing)
            .ExecuteUpdateAsync(s => s
                .SetProperty(j => j.Status, AIProcessingJobStatus.Failed)
                .SetProperty(j => j.ErrorMessage, error)
                .SetProperty(j => j.ClaimToken, (string?)null)
                .SetProperty(j => j.ClaimedAt, (DateTimeOffset?)null), ct);
    }

    private async Task RecoverStaleJobsAsync(CancellationToken stoppingToken)
    {
        if (DateTimeOffset.UtcNow - _lastStaleRecovery < _staleRecoveryInterval)
        {
            return;
        }

        using var scope = _serviceProvider.CreateScope();
        var jobRepo = scope.ServiceProvider.GetRequiredService<IAIProcessingJobRepository>();
        
        await jobRepo.RecoverStaleJobsAsync(stoppingToken);
        _lastStaleRecovery = DateTimeOffset.UtcNow;
    }
}

using CVFlow.Application.AI;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Resumes;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CVFlow.Api.Workers;

public class ResumeProcessingWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ResumeProcessingWorker> _logger;
    private readonly TimeSpan _pollingInterval = TimeSpan.FromSeconds(5);
    private readonly TimeSpan _staleRecoveryInterval = TimeSpan.FromMinutes(2);
    private DateTimeOffset _lastStaleRecovery = DateTimeOffset.MinValue;

    public ResumeProcessingWorker(IServiceProvider serviceProvider, ILogger<ResumeProcessingWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ResumeProcessingWorker is starting.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RecoverStaleJobsAsync(stoppingToken);
                var jobProcessed = await TryProcessNextJobAsync(stoppingToken);

                if (!jobProcessed)
                {
                    await Task.Delay(_pollingInterval, stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError("Resume worker loop failed: {FailureCode}", ProcessingFailure.Code(ex));
                await Task.Delay(_pollingInterval, stoppingToken);
            }
        }

        _logger.LogInformation("ResumeProcessingWorker is stopping.");
    }

    private async Task<bool> TryProcessNextJobAsync(CancellationToken stoppingToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var jobRepo = scope.ServiceProvider.GetRequiredService<IAIProcessingJobRepository>();

        var claimToken = Guid.NewGuid().ToString();
        var job = await jobRepo.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.ProcessResume, AIProcessingEntityType.Resume.ToString(), claimToken, stoppingToken);

        if (job == null)
        {
            return false;
        }

        _logger.LogInformation("Claimed AIProcessingJob {JobId} of type {JobType}", job.Id, job.JobType);

        try
        {
            stoppingToken.ThrowIfCancellationRequested();
            if (job.JobType != CVFlow.Domain.Constants.AIJobTypes.ProcessResume || job.EntityType != AIProcessingEntityType.Resume)
            {
                throw new InvalidOperationException($"Unsupported JobType: {job.JobType} or EntityType: {job.EntityType}");
            }

            var aiService = scope.ServiceProvider.GetRequiredService<IAIService>();
            var resumePersistence = scope.ServiceProvider.GetRequiredService<IResumePersistence>();
            var fileStorage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
            var extractors = scope.ServiceProvider.GetRequiredService<IEnumerable<IResumeTextExtractor>>();
            var chunker = scope.ServiceProvider.GetRequiredService<IResumeTextChunker>();
            var embeddingService = scope.ServiceProvider.GetRequiredService<IEmbeddingService>();
            
            // Note: need a way to get the resume
            var dbContext = scope.ServiceProvider.GetRequiredService<CVFlow.Infrastructure.Persistence.CVFlowDbContext>();
            var resume = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstOrDefaultAsync(
                dbContext.Resumes, r => r.Id == job.EntityId, stoppingToken);
            stoppingToken.ThrowIfCancellationRequested();
                
            if (resume == null)
            {
                throw new InvalidOperationException($"Resume {job.EntityId} not found.");
            }

            // ClaimNextJobAsync already transitions Pending -> Processing atomically.
            // Never make an unfenced pre-AI write that a recovered worker could repeat.

            var extension = Path.GetExtension(resume.FileName);
            var extractor = extractors.FirstOrDefault(e => e.Supports(extension));
            if (extractor == null)
            {
                throw new NotSupportedException($"File extension {extension} is not supported.");
            }

            await using var fileStream = await fileStorage.OpenReadAsync(resume.StorageKey, stoppingToken);
            stoppingToken.ThrowIfCancellationRequested();
            var parsedText = await extractor.ExtractTextAsync(fileStream, stoppingToken);
            stoppingToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(parsedText))
            {
                throw new InvalidOperationException($"Extracted text is empty or whitespace for resume {resume.Id}.");
            }

            // Validate the full downstream work shape before sending any text to
            // a provider. Do not silently truncate evidence or create partial work.
            var chunks = chunker.ChunkText(parsedText);
            stoppingToken.ThrowIfCancellationRequested();
            if (chunks.Count is < 1 or > ResumeTextChunker.MaxChunks)
                throw new FormatException("Resume exceeds the supported processing capacity.");

            var candidateProfile = await aiService.ExtractCandidateProfileAsync(parsedText, stoppingToken);
            stoppingToken.ThrowIfCancellationRequested();

            var newCandidate = new Candidate(Guid.NewGuid(), candidateProfile.FullName, candidateProfile.Email)
            {
                Phone = candidateProfile.Phone,
                Education = candidateProfile.Education.ToList(),
                Experience = candidateProfile.Experience.ToList(),
                Skills = candidateProfile.Skills.ToList()
            };

            resume.ParsedText = parsedText;
            resume.ParsingStatus = ResumeParsingStatus.Parsed;
            resume.CandidateId = newCandidate.Id;

            var embeddings = new List<ResumeEmbedding>();
            for (int i = 0; i < chunks.Count; i++)
            {
                stoppingToken.ThrowIfCancellationRequested();
                var vector = await embeddingService.GenerateEmbeddingAsync(chunks[i], stoppingToken);
                stoppingToken.ThrowIfCancellationRequested();
                if (vector.Length != 768)
                {
                    throw new InvalidOperationException($"Invalid embedding dimension: expected 768, got {vector.Length}");
                }
                embeddings.Add(new ResumeEmbedding(Guid.NewGuid(), resume.Id, i, chunks[i], vector.ToArray()));
            }

            stoppingToken.ThrowIfCancellationRequested();
            await resumePersistence.CompleteResumeProcessingAsync(
                job.Id,
                claimToken,
                resume,
                newCandidate,
                embeddings,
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
            _logger.LogError("Terminal failure for AIProcessingJob {JobId}: {FailureCode}", job.Id, ProcessingFailure.Code(ex));
            await SetTerminalFailureAsync(scope, job.Id, claimToken, ProcessingFailure.Code(ex), stoppingToken);
        }
        catch (Exception ex)
        {
            stoppingToken.ThrowIfCancellationRequested();
            _logger.LogWarning("Retryable failure for AIProcessingJob {JobId}: {FailureCode}", job.Id, ProcessingFailure.Code(ex));
            // Repository owns both claim fencing and the dependent transition in one
            // transaction. Never perform a second unfenced reset from this stale scope.
            await jobRepo.FailJobAsync(job.Id, claimToken, ProcessingFailure.Code(ex), stoppingToken);
        }

        return true;
    }

    private async Task SetTerminalFailureAsync(IServiceScope scope, Guid processingJobId, string claimToken, string error, CancellationToken ct)
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<CVFlow.Infrastructure.Persistence.CVFlowDbContext>();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var job = (await dbContext.AIProcessingJobs.FromSqlInterpolated(
            $"SELECT * FROM ai_processing_jobs WHERE id = {processingJobId} FOR UPDATE")
            .AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        if (job == null || job.Status != AIProcessingJobStatus.Processing || job.ClaimToken != claimToken
            || job.EntityType != AIProcessingEntityType.Resume || job.JobType != CVFlow.Domain.Constants.AIJobTypes.ProcessResume)
            return;
        await dbContext.AIProcessingJobs.Where(j => j.Id == processingJobId && j.ClaimToken == claimToken
                && j.Status == AIProcessingJobStatus.Processing)
            .ExecuteUpdateAsync(s => s.SetProperty(j => j.Status, AIProcessingJobStatus.Failed)
                .SetProperty(j => j.ErrorMessage, error).SetProperty(j => j.ClaimToken, (string?)null)
                .SetProperty(j => j.ClaimedAt, (DateTimeOffset?)null), ct);
        await dbContext.Resumes.Where(r => r.Id == job.EntityId && r.ParsingStatus != ResumeParsingStatus.Parsed)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ParsingStatus, ResumeParsingStatus.Failed), ct);
        await transaction.CommitAsync(ct);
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

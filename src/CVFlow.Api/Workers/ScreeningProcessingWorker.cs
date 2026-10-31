using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Screening;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CVFlow.Api.Workers;

public class ScreeningProcessingWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ScreeningProcessingWorker> _logger;
    private readonly TimeSpan _pollingInterval = TimeSpan.FromSeconds(5);

    public ScreeningProcessingWorker(IServiceProvider serviceProvider, ILogger<ScreeningProcessingWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ScreeningProcessingWorker is starting.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                bool processed = await TryProcessNextJobAsync(stoppingToken);

                if (!processed)
                {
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
                _logger.LogError("Screening worker loop failed: {FailureCode}", ProcessingFailure.Code(ex));
                await Task.Delay(_pollingInterval, stoppingToken);
            }
        }

        _logger.LogInformation("ScreeningProcessingWorker is stopping.");
    }

    private async Task<bool> TryProcessNextJobAsync(CancellationToken stoppingToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var jobRepo = scope.ServiceProvider.GetRequiredService<IAIProcessingJobRepository>();

        var claimToken = Guid.NewGuid().ToString();
        var job = await jobRepo.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), claimToken, stoppingToken);

        if (job == null)
        {
            return false;
        }

        _logger.LogInformation("Claimed AIProcessingJob {JobId} of type {JobType} for ScreeningRun {EntityId}", job.Id, job.JobType, job.EntityId);

        try
        {
            stoppingToken.ThrowIfCancellationRequested();
            if (job.JobType != CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun || job.EntityType != AIProcessingEntityType.ScreeningRun)
            {
                throw new InvalidOperationException($"Unsupported JobType: {job.JobType} or EntityType: {job.EntityType}");
            }

            var readStore = scope.ServiceProvider.GetRequiredService<IScreeningProcessingReadStore>();
            var reqPersistence = scope.ServiceProvider.GetRequiredService<IJobRequirementPersistence>();
            var hardFilterEngine = scope.ServiceProvider.GetRequiredService<IHardFilterEngine>();
            var semanticEngine = scope.ServiceProvider.GetRequiredService<ISemanticMatchingEngine>();
            var scoringEngine = scope.ServiceProvider.GetRequiredService<ICandidateScoringEngine>();
            var rankingEngine = scope.ServiceProvider.GetRequiredService<ICandidateRankingEngine>();
            var runPersistence = scope.ServiceProvider.GetRequiredService<IScreeningRunPersistence>();

            // Phase 2: Prepare
            var screeningRun = await readStore.GetScreeningRunAsync(job.EntityId, stoppingToken);
            stoppingToken.ThrowIfCancellationRequested();

            if (screeningRun == null)
            {
                throw new InvalidOperationException($"ScreeningRun {job.EntityId} not found.");
            }

            var candidateIds = ScreeningPayloadValidator.ParseAndValidateCandidateIds(job.Payload);

            var requirements = (await reqPersistence.GetRequirementsByVersionAsync(screeningRun.JobId, screeningRun.RequirementVersion, stoppingToken)).ToList();
            stoppingToken.ThrowIfCancellationRequested();
            
            if (requirements.Count == 0)
            {
                throw new InvalidOperationException($"No historical JobRequirements found for Job {screeningRun.JobId} version {screeningRun.RequirementVersion}.");
            }
            CVFlow.Application.Jobs.RecruitmentInputLimits.Requirements(requirements.Select(r =>
                ((string?)r.Category, (string?)r.Requirement, r.EvaluationRule?.Value)));

            // Phase 3: Process Candidates
            var allResults = new List<CandidateScreeningResult>();
            var batch = new List<ScreeningCandidateWrite>();

            foreach (var candidateId in candidateIds)
            {
                stoppingToken.ThrowIfCancellationRequested();
                var candidate = await readStore.GetCandidateAsync(candidateId, stoppingToken);
                stoppingToken.ThrowIfCancellationRequested();

                if (candidate == null)
                {
                    throw new InvalidOperationException($"Candidate {candidateId} not found.");
                }

                var resumes = await readStore.GetParsedResumesAsync(candidateId, screeningRun.JobId, stoppingToken);
                stoppingToken.ThrowIfCancellationRequested();

                if (resumes.Count != 1)
                {
                    throw new InvalidOperationException($"Expected exactly 1 parsed resume for Candidate {candidateId} and Job {screeningRun.JobId}, found {resumes.Count}.");
                }

                var resume = resumes.First();

                var hardFilterResult = hardFilterEngine.Evaluate(candidate, requirements);
                stoppingToken.ThrowIfCancellationRequested();

                var result = new CandidateScreeningResult(Guid.NewGuid(), screeningRun.Id, candidate.Id, hardFilterResult.AggregateStatus);
                result.Rank = null;

                var evaluations = hardFilterResult.RequirementResults.Select(r => new CandidateRequirementEvaluation(
                    Guid.NewGuid(),
                    result.Id,
                    r.JobRequirementId,
                    r.Status
                )).ToList();

                var evidenceList = new List<MatchEvidence>();

                if (hardFilterResult.AggregateStatus != HardFilterStatus.Fail)
                {
                    var semanticMatches = await semanticEngine.PerformSemanticMatchingAsync(resume.Id, requirements, stoppingToken);
                    stoppingToken.ThrowIfCancellationRequested();
                    
                    if (semanticMatches.Count != requirements.Count)
                    {
                        throw new InvalidOperationException($"Semantic matching returned {semanticMatches.Count} matches, expected {requirements.Count}.");
                    }

                    foreach (var match in semanticMatches)
                    {
                        var evidenceScore = scoringEngine.CalculateEvidenceScore(match.BestSimilarity);
                        var evidence = new MatchEvidence(
                            Guid.NewGuid(),
                            result.Id,
                            match.JobRequirementId,
                            match.BestSimilarity,
                            match.BestResumeChunkContent,
                            $"resume:{resume.Id}:chunk:{match.BestResumeChunkIndex}"
                        );
                        evidence.SetScore(evidenceScore);
                        evidenceList.Add(evidence);
                    }

                    result.OverallScore = scoringEngine.CalculateOverallScore(hardFilterResult.AggregateStatus, evidenceList, requirements.Count);
                }
                else
                {
                    result.OverallScore = null;
                }

                batch.Add(new ScreeningCandidateWrite(result, evaluations, evidenceList));
                allResults.Add(result);
            }

            // Phase 4: Rank Candidates
            rankingEngine.RankCandidates(allResults);
            stoppingToken.ThrowIfCancellationRequested();

            // Phase 5: Finalize
            await runPersistence.CompleteScreeningBatchAsync(screeningRun.Id, job.Id, claimToken, batch, stoppingToken);
            
            _logger.LogInformation("Successfully completed ProcessScreeningRun job {JobId}", job.Id);
            return true;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Leave the claim for bounded stale recovery; shutdown must not write a failure.
            throw;
        }
        catch (Exception ex)
        {
            stoppingToken.ThrowIfCancellationRequested();
            _logger.LogError("Error processing job {JobId}: {FailureCode}", job.Id, ProcessingFailure.Code(ex));
            try
            {
                using var failScope = _serviceProvider.CreateScope();
                var failRepo = failScope.ServiceProvider.GetRequiredService<IAIProcessingJobRepository>();
                await failRepo.FailJobAsync(job.Id, claimToken, ProcessingFailure.Code(ex), stoppingToken);
            }
            catch (Exception innerEx)
            {
                _logger.LogError("Failed to update job {JobId} failure state: {FailureCode}", job.Id, ProcessingFailure.Code(innerEx));
            }
            return true; // We processed it (and failed it), so don't delay
        }
    }
}

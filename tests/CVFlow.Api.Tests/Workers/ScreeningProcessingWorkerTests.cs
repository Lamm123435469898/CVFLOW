using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Api.Workers;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Screening;
using CVFlow.Application.Screening.Models;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Workers;

public class ScreeningProcessingWorkerTests
{
    private readonly ServiceCollection _services;
    private readonly Mock<IAIProcessingJobRepository> _mockJobRepo;
    private readonly Mock<IScreeningProcessingReadStore> _mockReadStore;
    private readonly Mock<IJobRequirementPersistence> _mockReqPersistence;
    private readonly Mock<IHardFilterEngine> _mockHardFilterEngine;
    private readonly Mock<ISemanticMatchingEngine> _mockSemanticEngine;
    private readonly Mock<ICandidateScreeningResultPersistence> _mockResultPersistence;
    private readonly Mock<IScreeningRunPersistence> _mockRunPersistence;
    private readonly Mock<ILogger<ScreeningProcessingWorker>> _mockLogger;

    public ScreeningProcessingWorkerTests()
    {
        _services = new ServiceCollection();

        _mockJobRepo = new Mock<IAIProcessingJobRepository>();
        _mockReadStore = new Mock<IScreeningProcessingReadStore>();
        _mockReqPersistence = new Mock<IJobRequirementPersistence>();
        _mockHardFilterEngine = new Mock<IHardFilterEngine>();
        _mockSemanticEngine = new Mock<ISemanticMatchingEngine>();
        _mockResultPersistence = new Mock<ICandidateScreeningResultPersistence>();
        _mockRunPersistence = new Mock<IScreeningRunPersistence>();
        _mockLogger = new Mock<ILogger<ScreeningProcessingWorker>>();

        _services.AddSingleton(_mockJobRepo.Object);
        _services.AddSingleton(_mockReadStore.Object);
        _services.AddSingleton(_mockReqPersistence.Object);
        _services.AddSingleton(_mockHardFilterEngine.Object);
        _services.AddSingleton(_mockSemanticEngine.Object);
        _services.AddSingleton(_mockResultPersistence.Object);
        _services.AddSingleton(_mockRunPersistence.Object);
        _services.AddSingleton<ICandidateScoringEngine>(new CandidateScoringEngine());
        _services.AddSingleton<ICandidateRankingEngine>(new CandidateRankingEngine());
    }

    [Fact]
    public async Task ExecuteAsync_MixedCandidates_PassUnknownFail()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var reqVersion = 1;
        var screeningRunId = Guid.NewGuid();

        var screeningRun = new ScreeningRun(screeningRunId, jobId, reqVersion);
        _mockReadStore.Setup(s => s.GetScreeningRunAsync(screeningRunId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(screeningRun);

        var candidatePassId = Guid.NewGuid();
        var candidateUnknownId = Guid.NewGuid();
        var candidateFailId = Guid.NewGuid();

        var candidatePass = new Candidate(candidatePassId, "Pass", "pass@example.com");
        var candidateUnknown = new Candidate(candidateUnknownId, "Unk", "unk@example.com");
        var candidateFail = new Candidate(candidateFailId, "Fail", "fail@example.com");

        _mockReadStore.Setup(s => s.GetCandidateAsync(candidatePassId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidatePass);
        _mockReadStore.Setup(s => s.GetCandidateAsync(candidateUnknownId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidateUnknown);
        _mockReadStore.Setup(s => s.GetCandidateAsync(candidateFailId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidateFail);

        var resumePassId = Guid.NewGuid();
        var resumeUnknownId = Guid.NewGuid();
        var resumeFailId = Guid.NewGuid();

        var resumePass = new Resume(resumePassId, jobId, candidatePassId, "p.pdf", "hash", "h") { ParsingStatus = ResumeParsingStatus.Parsed };
        var resumeUnknown = new Resume(resumeUnknownId, jobId, candidateUnknownId, "u.pdf", "hash", "h") { ParsingStatus = ResumeParsingStatus.Parsed };
        var resumeFail = new Resume(resumeFailId, jobId, candidateFailId, "f.pdf", "hash", "h") { ParsingStatus = ResumeParsingStatus.Parsed };

        _mockReadStore.Setup(s => s.GetParsedResumesAsync(candidatePassId, jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Resume> { resumePass });
        _mockReadStore.Setup(s => s.GetParsedResumesAsync(candidateUnknownId, jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Resume> { resumeUnknown });
        _mockReadStore.Setup(s => s.GetParsedResumesAsync(candidateFailId, jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Resume> { resumeFail });

        var aiJob = new AIProcessingJob(
            Guid.NewGuid(),
            AIProcessingEntityType.ScreeningRun,
            screeningRunId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun,
            JsonSerializer.Serialize(new { candidateIds = new[] { candidatePassId, candidateUnknownId, candidateFailId } })
        );

        _mockJobRepo.Setup(x => x.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiJob);

        var requirement = new JobRequirement(Guid.NewGuid(), jobId, "General", "Must know C#", reqVersion);
        _mockReqPersistence.Setup(x => x.GetRequirementsByVersionAsync(jobId, reqVersion, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<JobRequirement> { requirement });

        _mockHardFilterEngine.Setup(x => x.Evaluate(It.Is<Candidate>(c => c.Id == candidatePassId), It.IsAny<IReadOnlyList<JobRequirement>>()))
            .Returns(new HardFilterEvaluationResult(HardFilterStatus.Pass, new List<HardFilterRequirementResult> { new HardFilterRequirementResult(requirement.Id, HardFilterStatus.Pass) }));

        _mockHardFilterEngine.Setup(x => x.Evaluate(It.Is<Candidate>(c => c.Id == candidateUnknownId), It.IsAny<IReadOnlyList<JobRequirement>>()))
            .Returns(new HardFilterEvaluationResult(HardFilterStatus.Unknown, new List<HardFilterRequirementResult> { new HardFilterRequirementResult(requirement.Id, HardFilterStatus.Unknown) }));

        _mockHardFilterEngine.Setup(x => x.Evaluate(It.Is<Candidate>(c => c.Id == candidateFailId), It.IsAny<IReadOnlyList<JobRequirement>>()))
            .Returns(new HardFilterEvaluationResult(HardFilterStatus.Fail, new List<HardFilterRequirementResult> { new HardFilterRequirementResult(requirement.Id, HardFilterStatus.Fail) }));

        var semanticMatch = new RequirementSemanticMatch { JobRequirementId = requirement.Id, BestResumeChunkIndex = 1, BestResumeChunkContent = "Content", BestSimilarity = 0.9f };
        _mockSemanticEngine.Setup(x => x.PerformSemanticMatchingAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<JobRequirement>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<RequirementSemanticMatch> { semanticMatch });

        var serviceProvider = _services.BuildServiceProvider();
        var worker = new ScreeningProcessingWorker(serviceProvider, _mockLogger.Object);
        var cts = new CancellationTokenSource();

        // Act
        var method = typeof(ScreeningProcessingWorker).GetMethod("TryProcessNextJobAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = await (Task<bool>)method!.Invoke(worker, new object[] { cts.Token })!;

        // Assert
        Assert.True(result);

        var call = Assert.Single(_mockRunPersistence.Invocations);
        Assert.Equal(nameof(IScreeningRunPersistence.CompleteScreeningBatchAsync), call.Method.Name);
        Assert.Equal(screeningRunId, call.Arguments[0]);
        Assert.Equal(aiJob.Id, call.Arguments[1]);
        Assert.False(string.IsNullOrWhiteSpace((string)call.Arguments[2]));
        var batch = Assert.IsAssignableFrom<IReadOnlyList<ScreeningCandidateWrite>>(call.Arguments[3]);
        Assert.Equal(3, batch.Count);
        foreach (var item in batch)
        {
            Assert.Equal(screeningRunId, item.Result.RunId);
            var evaluation = Assert.Single(item.Evaluations);
            Assert.Equal(requirement.Id, evaluation.JobRequirementId);
            Assert.Equal(item.Result.HardRequirementResult, evaluation.Status);
            Assert.Equal(item.Result.Id, evaluation.CandidateScreeningResultId);
            if (item.Result.CandidateId == candidateFailId)
            {
                Assert.Equal(HardFilterStatus.Fail, item.Result.HardRequirementResult);
                Assert.Null(item.Result.OverallScore);
                Assert.Null(item.Result.Rank);
                Assert.Empty(item.Evidence);
            }
            else
            {
                Assert.Equal(item.Result.CandidateId == candidatePassId ? HardFilterStatus.Pass : HardFilterStatus.Unknown,
                    item.Result.HardRequirementResult);
                Assert.Equal(90m, item.Result.OverallScore);
                Assert.NotNull(item.Result.Rank);
                var evidence = Assert.Single(item.Evidence);
                Assert.Equal(90m, evidence.Score);
                Assert.Equal(item.Result.Id, evidence.ResultId);
            }
        }
        Assert.Equal(new[] { 1, 2 }, batch.Where(x => x.Result.Rank.HasValue).Select(x => x.Result.Rank!.Value).OrderBy(x => x));
        _mockResultPersistence.VerifyNoOtherCalls();
        _mockSemanticEngine.Verify(x => x.PerformSemanticMatchingAsync(resumePassId, It.IsAny<IReadOnlyList<JobRequirement>>(), It.IsAny<CancellationToken>()), Times.Once);
        _mockSemanticEngine.Verify(x => x.PerformSemanticMatchingAsync(resumeUnknownId, It.IsAny<IReadOnlyList<JobRequirement>>(), It.IsAny<CancellationToken>()), Times.Once);
        _mockSemanticEngine.Verify(x => x.PerformSemanticMatchingAsync(resumeFailId, It.IsAny<IReadOnlyList<JobRequirement>>(), It.IsAny<CancellationToken>()), Times.Never);

    }

    [Fact]
    public async Task ExecuteAsync_CandidateMissingResume_FailsJobAndStops()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var reqVersion = 1;
        var screeningRunId = Guid.NewGuid();

        var screeningRun = new ScreeningRun(screeningRunId, jobId, reqVersion);
        _mockReadStore.Setup(s => s.GetScreeningRunAsync(screeningRunId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(screeningRun);

        var candidate1Id = Guid.NewGuid();
        var candidate2Id = Guid.NewGuid(); // Missing resume

        var candidate1 = new Candidate(candidate1Id, "C1", "c1@example.com");
        var candidate2 = new Candidate(candidate2Id, "C2", "c2@example.com");

        _mockReadStore.Setup(s => s.GetCandidateAsync(candidate1Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidate1);
        _mockReadStore.Setup(s => s.GetCandidateAsync(candidate2Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidate2);

        var resume1Id = Guid.NewGuid();
        var resume1 = new Resume(resume1Id, jobId, candidate1Id, "c1.pdf", "hash", "h") { ParsingStatus = ResumeParsingStatus.Parsed };

        _mockReadStore.Setup(s => s.GetParsedResumesAsync(candidate1Id, jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Resume> { resume1 });
        _mockReadStore.Setup(s => s.GetParsedResumesAsync(candidate2Id, jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Resume>()); // 0 resumes

        var aiJob = new AIProcessingJob(
            Guid.NewGuid(),
            AIProcessingEntityType.ScreeningRun,
            screeningRunId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun,
            JsonSerializer.Serialize(new { candidateIds = new[] { candidate1Id, candidate2Id } })
        );

        _mockJobRepo.Setup(x => x.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiJob);

        var requirement = new JobRequirement(Guid.NewGuid(), jobId, "General", "Must know C#", reqVersion);
        _mockReqPersistence.Setup(x => x.GetRequirementsByVersionAsync(jobId, reqVersion, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<JobRequirement> { requirement });

        _mockHardFilterEngine.Setup(x => x.Evaluate(It.Is<Candidate>(c => c.Id == candidate1Id), It.IsAny<IReadOnlyList<JobRequirement>>()))
            .Returns(new HardFilterEvaluationResult(HardFilterStatus.Pass, new List<HardFilterRequirementResult>()));

        var semanticMatch = new RequirementSemanticMatch { JobRequirementId = requirement.Id, BestResumeChunkIndex = 1, BestResumeChunkContent = "Content", BestSimilarity = 0.9f };
        _mockSemanticEngine.Setup(x => x.PerformSemanticMatchingAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<JobRequirement>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<RequirementSemanticMatch> { semanticMatch });

        var serviceProvider = _services.BuildServiceProvider();
        var worker = new ScreeningProcessingWorker(serviceProvider, _mockLogger.Object);
        var cts = new CancellationTokenSource();

        // Act
        var method = typeof(ScreeningProcessingWorker).GetMethod("TryProcessNextJobAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = await (Task<bool>)method!.Invoke(worker, new object[] { cts.Token })!;

        // Assert
        Assert.True(result);
        // No partial writes when a later candidate fails.
        _mockResultPersistence.VerifyNoOtherCalls();
        // Then it should have failed on candidate2 and called FailJobAsync
        _mockJobRepo.Verify(x => x.FailJobAsync(aiJob.Id, It.IsAny<string>(), "PROCESSING_FAILURE", It.IsAny<CancellationToken>()), Times.Once);

        // Finalization should not be called
        _mockRunPersistence.Verify(x => x.CompleteScreeningBatchAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<ScreeningCandidateWrite>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_CandidateMultipleResumes_FailsJobAndStops()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var reqVersion = 1;
        var screeningRunId = Guid.NewGuid();

        var screeningRun = new ScreeningRun(screeningRunId, jobId, reqVersion);
        _mockReadStore.Setup(s => s.GetScreeningRunAsync(screeningRunId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(screeningRun);

        var candidateId = Guid.NewGuid();
        var candidate = new Candidate(candidateId, "C1", "c1@example.com");
        _mockReadStore.Setup(s => s.GetCandidateAsync(candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidate);

        var resume1 = new Resume(Guid.NewGuid(), jobId, candidateId, "r1.pdf", "hash1", "h1") { ParsingStatus = ResumeParsingStatus.Parsed };
        var resume2 = new Resume(Guid.NewGuid(), jobId, candidateId, "r2.pdf", "hash2", "h2") { ParsingStatus = ResumeParsingStatus.Parsed };

        _mockReadStore.Setup(s => s.GetParsedResumesAsync(candidateId, jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Resume> { resume1, resume2 }); // 2 parsed resumes -> cardinality error

        var aiJob = new AIProcessingJob(
            Guid.NewGuid(),
            AIProcessingEntityType.ScreeningRun,
            screeningRunId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun,
            JsonSerializer.Serialize(new { candidateIds = new[] { candidateId } })
        );

        _mockJobRepo.Setup(x => x.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiJob);

        var requirement = new JobRequirement(Guid.NewGuid(), jobId, "General", "Must know C#", reqVersion);
        _mockReqPersistence.Setup(x => x.GetRequirementsByVersionAsync(jobId, reqVersion, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<JobRequirement> { requirement });

        var serviceProvider = _services.BuildServiceProvider();
        var worker = new ScreeningProcessingWorker(serviceProvider, _mockLogger.Object);

        // Act
        var method = typeof(ScreeningProcessingWorker).GetMethod("TryProcessNextJobAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = await (Task<bool>)method!.Invoke(worker, new object[] { CancellationToken.None })!;

        // Assert
        Assert.True(result);
        _mockJobRepo.Verify(x => x.FailJobAsync(aiJob.Id, It.IsAny<string>(), "PROCESSING_FAILURE", It.IsAny<CancellationToken>()), Times.Once);
        _mockRunPersistence.Verify(x => x.CompleteScreeningBatchAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<ScreeningCandidateWrite>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_CandidateNotFound_FailsJobAndStops()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var reqVersion = 1;
        var screeningRunId = Guid.NewGuid();

        var screeningRun = new ScreeningRun(screeningRunId, jobId, reqVersion);
        _mockReadStore.Setup(s => s.GetScreeningRunAsync(screeningRunId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(screeningRun);

        var candidateId = Guid.NewGuid();
        _mockReadStore.Setup(s => s.GetCandidateAsync(candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Candidate?)null); // Candidate not found

        var aiJob = new AIProcessingJob(
            Guid.NewGuid(),
            AIProcessingEntityType.ScreeningRun,
            screeningRunId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun,
            JsonSerializer.Serialize(new { candidateIds = new[] { candidateId } })
        );

        _mockJobRepo.Setup(x => x.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiJob);

        var requirement = new JobRequirement(Guid.NewGuid(), jobId, "General", "Must know C#", reqVersion);
        _mockReqPersistence.Setup(x => x.GetRequirementsByVersionAsync(jobId, reqVersion, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<JobRequirement> { requirement });

        var serviceProvider = _services.BuildServiceProvider();
        var worker = new ScreeningProcessingWorker(serviceProvider, _mockLogger.Object);

        // Act
        var method = typeof(ScreeningProcessingWorker).GetMethod("TryProcessNextJobAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = await (Task<bool>)method!.Invoke(worker, new object[] { CancellationToken.None })!;

        // Assert
        Assert.True(result);
        _mockJobRepo.Verify(x => x.FailJobAsync(aiJob.Id, It.IsAny<string>(), "PROCESSING_FAILURE", It.IsAny<CancellationToken>()), Times.Once);
        _mockRunPersistence.Verify(x => x.CompleteScreeningBatchAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<ScreeningCandidateWrite>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_ScreeningRunNotFound_FailsJob()
    {
        // Arrange
        var screeningRunId = Guid.NewGuid();

        _mockReadStore.Setup(s => s.GetScreeningRunAsync(screeningRunId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScreeningRun?)null); // ScreeningRun not found

        var aiJob = new AIProcessingJob(
            Guid.NewGuid(),
            AIProcessingEntityType.ScreeningRun,
            screeningRunId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun,
            JsonSerializer.Serialize(new { candidateIds = new[] { Guid.NewGuid() } })
        );

        _mockJobRepo.Setup(x => x.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiJob);

        var serviceProvider = _services.BuildServiceProvider();
        var worker = new ScreeningProcessingWorker(serviceProvider, _mockLogger.Object);

        // Act
        var method = typeof(ScreeningProcessingWorker).GetMethod("TryProcessNextJobAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = await (Task<bool>)method!.Invoke(worker, new object[] { CancellationToken.None })!;

        // Assert
        Assert.True(result);
        _mockJobRepo.Verify(x => x.FailJobAsync(aiJob.Id, It.IsAny<string>(), "PROCESSING_FAILURE", It.IsAny<CancellationToken>()), Times.Once);
        _mockRunPersistence.Verify(x => x.CompleteScreeningBatchAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<ScreeningCandidateWrite>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_NoHistoricalRequirements_FailsJob()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var reqVersion = 1;
        var screeningRunId = Guid.NewGuid();

        var screeningRun = new ScreeningRun(screeningRunId, jobId, reqVersion);
        _mockReadStore.Setup(s => s.GetScreeningRunAsync(screeningRunId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(screeningRun);

        var aiJob = new AIProcessingJob(
            Guid.NewGuid(),
            AIProcessingEntityType.ScreeningRun,
            screeningRunId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun,
            JsonSerializer.Serialize(new { candidateIds = new[] { Guid.NewGuid() } })
        );

        _mockJobRepo.Setup(x => x.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiJob);

        _mockReqPersistence.Setup(x => x.GetRequirementsByVersionAsync(jobId, reqVersion, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<JobRequirement>()); // Empty requirements

        var serviceProvider = _services.BuildServiceProvider();
        var worker = new ScreeningProcessingWorker(serviceProvider, _mockLogger.Object);

        // Act
        var method = typeof(ScreeningProcessingWorker).GetMethod("TryProcessNextJobAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = await (Task<bool>)method!.Invoke(worker, new object[] { CancellationToken.None })!;

        // Assert
        Assert.True(result);
        _mockJobRepo.Verify(x => x.FailJobAsync(aiJob.Id, It.IsAny<string>(), "PROCESSING_FAILURE", It.IsAny<CancellationToken>()), Times.Once);
        _mockRunPersistence.Verify(x => x.CompleteScreeningBatchAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<ScreeningCandidateWrite>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_SemanticMatchCountMismatch_FailsJob()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var reqVersion = 1;
        var screeningRunId = Guid.NewGuid();

        var screeningRun = new ScreeningRun(screeningRunId, jobId, reqVersion);
        _mockReadStore.Setup(s => s.GetScreeningRunAsync(screeningRunId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(screeningRun);

        var candidateId = Guid.NewGuid();
        var candidate = new Candidate(candidateId, "PassCandidate", "pass@example.com");
        _mockReadStore.Setup(s => s.GetCandidateAsync(candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidate);

        var resume = new Resume(Guid.NewGuid(), jobId, candidateId, "r.pdf", "hash", "h") { ParsingStatus = ResumeParsingStatus.Parsed };
        _mockReadStore.Setup(s => s.GetParsedResumesAsync(candidateId, jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Resume> { resume });

        var aiJob = new AIProcessingJob(
            Guid.NewGuid(),
            AIProcessingEntityType.ScreeningRun,
            screeningRunId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun,
            JsonSerializer.Serialize(new { candidateIds = new[] { candidateId } })
        );

        _mockJobRepo.Setup(x => x.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiJob);

        var requirement = new JobRequirement(Guid.NewGuid(), jobId, "General", "Must know C#", reqVersion);
        _mockReqPersistence.Setup(x => x.GetRequirementsByVersionAsync(jobId, reqVersion, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<JobRequirement> { requirement });

        _mockHardFilterEngine.Setup(x => x.Evaluate(It.IsAny<Candidate>(), It.IsAny<IReadOnlyList<JobRequirement>>()))
            .Returns(new HardFilterEvaluationResult(HardFilterStatus.Pass, new List<HardFilterRequirementResult>()));

        // Returns 0 matches when 1 expected
        _mockSemanticEngine.Setup(x => x.PerformSemanticMatchingAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<JobRequirement>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<RequirementSemanticMatch>());

        var serviceProvider = _services.BuildServiceProvider();
        var worker = new ScreeningProcessingWorker(serviceProvider, _mockLogger.Object);

        // Act
        var method = typeof(ScreeningProcessingWorker).GetMethod("TryProcessNextJobAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = await (Task<bool>)method!.Invoke(worker, new object[] { CancellationToken.None })!;

        // Assert
        Assert.True(result);
        _mockJobRepo.Verify(x => x.FailJobAsync(aiJob.Id, It.IsAny<string>(), "PROCESSING_FAILURE", It.IsAny<CancellationToken>()), Times.Once);
        _mockResultPersistence.Verify(x => x.UpdateRanksAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyDictionary<Guid, int?>>(), It.IsAny<CancellationToken>()), Times.Never);
        _mockRunPersistence.Verify(x => x.CompleteScreeningBatchAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<ScreeningCandidateWrite>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_RankingFailure_FailsJobAndNeverFinalizes()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var reqVersion = 1;
        var screeningRunId = Guid.NewGuid();

        var screeningRun = new ScreeningRun(screeningRunId, jobId, reqVersion);
        _mockReadStore.Setup(s => s.GetScreeningRunAsync(screeningRunId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(screeningRun);

        var candidateId = Guid.NewGuid();
        var candidate = new Candidate(candidateId, "Name", "email@example.com");
        _mockReadStore.Setup(s => s.GetCandidateAsync(candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidate);

        var resume = new Resume(Guid.NewGuid(), jobId, candidateId, "r.pdf", "hash", "h") { ParsingStatus = ResumeParsingStatus.Parsed };
        _mockReadStore.Setup(s => s.GetParsedResumesAsync(candidateId, jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Resume> { resume });

        var aiJob = new AIProcessingJob(
            Guid.NewGuid(),
            AIProcessingEntityType.ScreeningRun,
            screeningRunId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun,
            JsonSerializer.Serialize(new { candidateIds = new[] { candidateId } })
        );

        _mockJobRepo.Setup(x => x.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiJob);

        var requirement = new JobRequirement(Guid.NewGuid(), jobId, "General", "Req", reqVersion);
        _mockReqPersistence.Setup(x => x.GetRequirementsByVersionAsync(jobId, reqVersion, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<JobRequirement> { requirement });

        _mockHardFilterEngine.Setup(x => x.Evaluate(It.IsAny<Candidate>(), It.IsAny<IReadOnlyList<JobRequirement>>()))
            .Returns(new HardFilterEvaluationResult(HardFilterStatus.Pass, new List<HardFilterRequirementResult>()));

        var semanticMatch = new RequirementSemanticMatch { JobRequirementId = requirement.Id, BestResumeChunkIndex = 0, BestResumeChunkContent = "C", BestSimilarity = 0.8f };
        _mockSemanticEngine.Setup(x => x.PerformSemanticMatchingAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<JobRequirement>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<RequirementSemanticMatch> { semanticMatch });

        var ranking = new Mock<ICandidateRankingEngine>();
        ranking.Setup(x => x.RankCandidates(It.IsAny<IReadOnlyList<CandidateScreeningResult>>()))
            .Throws(new InvalidOperationException("DB deadlock on ranking."));
        _services.AddSingleton(ranking.Object);
        var serviceProvider = _services.BuildServiceProvider();
        var worker = new ScreeningProcessingWorker(serviceProvider, _mockLogger.Object);

        // Act
        var method = typeof(ScreeningProcessingWorker).GetMethod("TryProcessNextJobAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = await (Task<bool>)method!.Invoke(worker, new object[] { CancellationToken.None })!;

        // Assert
        Assert.True(result);
        _mockJobRepo.Verify(x => x.FailJobAsync(aiJob.Id, It.IsAny<string>(), "PROCESSING_FAILURE", It.IsAny<CancellationToken>()), Times.Once);
        _mockRunPersistence.Verify(x => x.CompleteScreeningBatchAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<ScreeningCandidateWrite>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_CandidateFailure_RankingNeverInvoked()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var reqVersion = 1;
        var screeningRunId = Guid.NewGuid();

        var screeningRun = new ScreeningRun(screeningRunId, jobId, reqVersion);
        _mockReadStore.Setup(s => s.GetScreeningRunAsync(screeningRunId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(screeningRun);

        var candidate1Id = Guid.NewGuid();
        var candidate2Id = Guid.NewGuid(); // Fails: candidate not found

        var candidate1 = new Candidate(candidate1Id, "C1", "c1@example.com");
        _mockReadStore.Setup(s => s.GetCandidateAsync(candidate1Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidate1);
        _mockReadStore.Setup(s => s.GetCandidateAsync(candidate2Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Candidate?)null);

        var resume1 = new Resume(Guid.NewGuid(), jobId, candidate1Id, "r1.pdf", "hash", "h") { ParsingStatus = ResumeParsingStatus.Parsed };
        _mockReadStore.Setup(s => s.GetParsedResumesAsync(candidate1Id, jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Resume> { resume1 });

        var aiJob = new AIProcessingJob(
            Guid.NewGuid(),
            AIProcessingEntityType.ScreeningRun,
            screeningRunId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun,
            JsonSerializer.Serialize(new { candidateIds = new[] { candidate1Id, candidate2Id } })
        );

        _mockJobRepo.Setup(x => x.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun.ToString(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiJob);

        var requirement = new JobRequirement(Guid.NewGuid(), jobId, "General", "Req", reqVersion);
        _mockReqPersistence.Setup(x => x.GetRequirementsByVersionAsync(jobId, reqVersion, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<JobRequirement> { requirement });

        _mockHardFilterEngine.Setup(x => x.Evaluate(It.IsAny<Candidate>(), It.IsAny<IReadOnlyList<JobRequirement>>()))
            .Returns(new HardFilterEvaluationResult(HardFilterStatus.Pass, new List<HardFilterRequirementResult>()));

        var semanticMatch = new RequirementSemanticMatch { JobRequirementId = requirement.Id, BestResumeChunkIndex = 0, BestResumeChunkContent = "C", BestSimilarity = 0.8f };
        _mockSemanticEngine.Setup(x => x.PerformSemanticMatchingAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<JobRequirement>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<RequirementSemanticMatch> { semanticMatch });

        var serviceProvider = _services.BuildServiceProvider();
        var worker = new ScreeningProcessingWorker(serviceProvider, _mockLogger.Object);

        // Act
        var method = typeof(ScreeningProcessingWorker).GetMethod("TryProcessNextJobAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = await (Task<bool>)method!.Invoke(worker, new object[] { CancellationToken.None })!;

        // Assert
        Assert.True(result);
        _mockResultPersistence.Verify(x => x.UpdateRanksAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyDictionary<Guid, int?>>(), It.IsAny<CancellationToken>()), Times.Never);
        _mockRunPersistence.Verify(x => x.CompleteScreeningBatchAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<ScreeningCandidateWrite>>(), It.IsAny<CancellationToken>()), Times.Never);
    }
    [Fact]
    public async Task Cancellation_DoesNotMarkClaimFailed()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var job = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.ScreeningRun, Guid.NewGuid(),
            CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun, "{}");
        _mockJobRepo.Setup(x => x.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun,
            AIProcessingEntityType.ScreeningRun.ToString(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(job);
        _mockReadStore.Setup(x => x.GetScreeningRunAsync(job.EntityId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException(cancellation.Token));
        using var provider = _services.BuildServiceProvider();
        using var worker = new ScreeningProcessingWorker(provider, _mockLogger.Object);
        var method = typeof(ScreeningProcessingWorker).GetMethod("TryProcessNextJobAsync",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        await Assert.ThrowsAsync<OperationCanceledException>(() => (Task<bool>)method.Invoke(worker, new object[] { cancellation.Token })!);
        _mockJobRepo.Verify(x => x.FailJobAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _mockRunPersistence.VerifyNoOtherCalls();
        _mockResultPersistence.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task NoJob_DoesNotReadOrWriteBusinessState()
    {
        using var provider = _services.BuildServiceProvider();
        using var worker = new ScreeningProcessingWorker(provider, _mockLogger.Object);
        var method = typeof(ScreeningProcessingWorker).GetMethod("TryProcessNextJobAsync",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        Assert.False(await (Task<bool>)method.Invoke(worker, new object[] { CancellationToken.None })!);
        _mockReadStore.VerifyNoOtherCalls();
        _mockRunPersistence.VerifyNoOtherCalls();
        _mockResultPersistence.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OversizedLegacyWork_FailsBeforeCandidateReadOrSemanticProvider(bool oversizedCandidatePayload)
    {
        var parent = Guid.NewGuid(); var run = new ScreeningRun(Guid.NewGuid(), parent, 1);
        var ids = Enumerable.Range(0, oversizedCandidatePayload ? 101 : 1).Select(_ => Guid.NewGuid()).ToArray();
        var job = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.ScreeningRun, run.Id,
            CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun, JsonSerializer.Serialize(new { candidateIds = ids }));
        _mockJobRepo.Setup(j => j.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.ProcessScreeningRun,
            "ScreeningRun", It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(job);
        _mockReadStore.Setup(s => s.GetScreeningRunAsync(run.Id, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        if (!oversizedCandidatePayload)
            _mockReqPersistence.Setup(r => r.GetRequirementsByVersionAsync(parent, 1, It.IsAny<CancellationToken>()))
                .ReturnsAsync(Enumerable.Range(0, 21).Select(_ => new JobRequirement(Guid.NewGuid(), parent, "Skills", "C#")).ToList());
        using var provider = _services.BuildServiceProvider(); using var worker = new ScreeningProcessingWorker(provider, _mockLogger.Object);
        var method = typeof(ScreeningProcessingWorker).GetMethod("TryProcessNextJobAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        Assert.True(await (Task<bool>)method.Invoke(worker, new object[] { CancellationToken.None })!);
        _mockReadStore.Verify(s => s.GetCandidateAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _mockSemanticEngine.VerifyNoOtherCalls(); _mockHardFilterEngine.VerifyNoOtherCalls();
        _mockRunPersistence.VerifyNoOtherCalls(); _mockResultPersistence.VerifyNoOtherCalls();
        _mockJobRepo.Verify(j => j.FailJobAsync(job.Id, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}

using System.Reflection;
using System.Text.Json;
using CVFlow.Api.Tests.Helpers;
using CVFlow.Api.Workers;
using CVFlow.Application.AI;
using CVFlow.Application.AI.Models;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Jobs;
using CVFlow.Application.Resumes;
using CVFlow.Application.Screening;
using CVFlow.Domain.Constants;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Workers;

// Fake external boundaries; InMemory is only used for the resume lookup.
// These tests do not prove PostgreSQL claims, transactions or process-crash recovery.
public sealed class WorkerCancellationBoundaryTests
{
    private static Task<bool> Tick(object worker, CancellationToken ct) => (Task<bool>)worker.GetType()
        .GetMethod("TryProcessNextJobAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(worker, new object[] { ct })!;
    private static Mock<IAIProcessingJobRepository> Queue(AIProcessingJob job, string type, AIProcessingEntityType entity)
    {
        var queue = new Mock<IAIProcessingJobRepository>();
        queue.Setup(x => x.ClaimNextJobAsync(type, entity.ToString(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(job);
        return queue;
    }
    private static void NoFailureWrite(Mock<IAIProcessingJobRepository> queue) => queue.Verify(x =>
        x.FailJobAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);

    [Theory]
    [InlineData(false, "AI_BUDGET_EXHAUSTED")]
    [InlineData(true, "AI_BUDGET_UNCONFIRMED")]
    public async Task BudgetOutcome_CurrentWorkerFailurePathIsCategorical_StartupGuardStillRequired(bool unconfirmed, string code)
    {
        // Characterizes the existing retry path, not a new budget pause/resume policy.
        // Budget + workers must remain refused by startup until that policy is approved.
        var id = Guid.NewGuid(); var job = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Job, id, AIJobTypes.AnalyzeJobDescription, "{}");
        var queue = Queue(job, AIJobTypes.AnalyzeJobDescription, AIProcessingEntityType.Job);
        var jobs = new Mock<IJobRepository>(); jobs.Setup(x => x.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Job(id, "Synthetic") { Description = "Synthetic C# API" });
        var ai = new Mock<IAIService>(); ai.Setup(x => x.ExtractJobRequirementsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CVFlow.Application.AI.Exceptions.AIRequestBudgetException(unconfirmed));
        var persistence = new Mock<IJobRequirementPersistence>();
        using var services = new ServiceCollection().AddSingleton(queue.Object).AddSingleton(jobs.Object).AddSingleton(ai.Object).AddSingleton(persistence.Object).BuildServiceProvider();
        Assert.True(await Tick(new AIProcessingWorker(services, NullLogger<AIProcessingWorker>.Instance), default));
        queue.Verify(x => x.FailJobAsync(job.Id, It.IsAny<string>(), code, It.IsAny<CancellationToken>()), Times.Once);
        persistence.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("read")]
    [InlineData("provider")]
    [InlineData("provider-error")]
    public async Task JdShutdown_LateSuccessNeverBeginsAnotherProviderOrCompletion(string boundary)
    {
        using var cancel = new CancellationTokenSource(); var id = Guid.NewGuid();
        var job = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Job, id, AIJobTypes.AnalyzeJobDescription, "{}");
        var queue = Queue(job, AIJobTypes.AnalyzeJobDescription, AIProcessingEntityType.Job);
        var jobs = new Mock<IJobRepository>();
        jobs.Setup(x => x.GetByIdAsync(id, It.IsAny<CancellationToken>())).Returns(() =>
        { if (boundary == "read") cancel.Cancel(); return Task.FromResult<Job?>(new Job(id, "Synthetic") { Description = "Synthetic C# API" }); });
        var ai = new Mock<IAIService>();
        ai.Setup(x => x.ExtractJobRequirementsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(() =>
        { cancel.Cancel(); if (boundary == "provider-error") throw new IOException("SYNTHETIC_PROVIDER_FAILURE"); return Task.FromResult(new ExtractedJobRequirementsResult(new[] { new ExtractedJobRequirementDto("Skills", "C#", false) })); });
        var persistence = new Mock<IJobRequirementPersistence>();
        using var services = new ServiceCollection().AddSingleton(queue.Object).AddSingleton(jobs.Object).AddSingleton(ai.Object)
            .AddSingleton(persistence.Object).BuildServiceProvider();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Tick(new AIProcessingWorker(services, NullLogger<AIProcessingWorker>.Instance), cancel.Token));
        ai.Verify(x => x.ExtractJobRequirementsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), boundary == "read" ? Times.Never() : Times.Once());
        persistence.VerifyNoOtherCalls(); NoFailureWrite(queue);
    }

    [Theory]
    [InlineData("storage")]
    [InlineData("parser")]
    [InlineData("profile")]
    [InlineData("embedding")]
    [InlineData("profile-error")]
    public async Task ResumeShutdown_LateSuccessNeverAdvancesToNextSendOrCompletion(string boundary)
    {
        using var cancel = new CancellationTokenSource(); var id = Guid.NewGuid(); var jobId = Guid.NewGuid();
        var job = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Resume, id, AIJobTypes.ProcessResume, "{}");
        var queue = Queue(job, AIJobTypes.ProcessResume, AIProcessingEntityType.Resume);
        var options = new DbContextOptionsBuilder<CVFlowDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using (var seed = new TestCVFlowDbContext(options))
        { seed.Resumes.Add(new Resume(id, jobId, null, "synthetic.pdf", "synthetic.pdf", "synthetic-hash")); await seed.SaveChangesAsync(); }
        var files = new Mock<IFileStorage>(); files.Setup(x => x.OpenReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(() =>
        { if (boundary == "storage") cancel.Cancel(); return Task.FromResult<Stream>(new MemoryStream()); });
        var parser = new Mock<IResumeTextExtractor>(); parser.Setup(x => x.Supports(".pdf")).Returns(true);
        parser.Setup(x => x.ExtractTextAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())).Returns(() =>
        { if (boundary == "parser") cancel.Cancel(); return Task.FromResult("SYNTHETIC ONLY"); });
        var ai = new Mock<IAIService>(); ai.Setup(x => x.ExtractCandidateProfileAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(() =>
        { if (boundary is "profile" or "profile-error") cancel.Cancel(); if (boundary == "profile-error") throw new IOException("SYNTHETIC_PROVIDER_FAILURE"); return Task.FromResult(new ExtractedCandidateProfileResult("Synthetic", "synthetic@example.invalid", null,
            Array.Empty<CandidateEducation>(), Array.Empty<CandidateExperience>(), Array.Empty<string>())); });
        var chunks = new Mock<IResumeTextChunker>(); chunks.Setup(x => x.ChunkText(It.IsAny<string>())).Returns(new List<string> { "synthetic-a", "synthetic-b" });
        var embeddings = new Mock<IEmbeddingService>(); embeddings.Setup(x => x.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(() =>
        { if (boundary == "embedding") cancel.Cancel(); return Task.FromResult<ReadOnlyMemory<float>>(new float[768]); });
        var persistence = new Mock<IResumePersistence>();
        using var services = new ServiceCollection().AddSingleton(queue.Object).AddSingleton(files.Object).AddSingleton(parser.Object)
            .AddSingleton(ai.Object).AddSingleton(chunks.Object).AddSingleton(embeddings.Object).AddSingleton(persistence.Object)
            .AddScoped<CVFlowDbContext>(_ => new TestCVFlowDbContext(options)).BuildServiceProvider();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Tick(new ResumeProcessingWorker(services, NullLogger<ResumeProcessingWorker>.Instance), cancel.Token));
        parser.Verify(x => x.ExtractTextAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()), boundary == "storage" ? Times.Never() : Times.Once());
        ai.Verify(x => x.ExtractCandidateProfileAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), boundary is "storage" or "parser" ? Times.Never() : Times.Once());
        embeddings.Verify(x => x.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), boundary == "embedding" ? Times.Once() : Times.Never());
        persistence.VerifyNoOtherCalls(); NoFailureWrite(queue);
        await using var verify = new TestCVFlowDbContext(options);
        var saved = await verify.Resumes.SingleAsync(x => x.Id == id);
        Assert.Equal(ResumeParsingStatus.Pending, saved.ParsingStatus); Assert.Null(saved.CandidateId); Assert.Null(saved.ParsedText);
    }

    [Theory]
    [InlineData("read")]
    [InlineData("semantic")]
    [InlineData("semantic-error")]
    public async Task ScreeningShutdown_LateSuccessNeverCompletesBatch(string boundary)
    {
        using var cancel = new CancellationTokenSource(); var jobId = Guid.NewGuid(); var runId = Guid.NewGuid(); var candidateId = Guid.NewGuid();
        var job = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.ScreeningRun, runId, AIJobTypes.ProcessScreeningRun,
            JsonSerializer.Serialize(new { candidateIds = new[] { candidateId } }));
        var queue = Queue(job, AIJobTypes.ProcessScreeningRun, AIProcessingEntityType.ScreeningRun);
        var read = new Mock<IScreeningProcessingReadStore>(); read.Setup(x => x.GetScreeningRunAsync(runId, It.IsAny<CancellationToken>())).Returns(() =>
        { if (boundary == "read") cancel.Cancel(); return Task.FromResult<ScreeningRun?>(new ScreeningRun(runId, jobId, 1)); });
        var candidate = new Candidate(candidateId, "Synthetic", "synthetic@example.invalid");
        read.Setup(x => x.GetCandidateAsync(candidateId, It.IsAny<CancellationToken>())).ReturnsAsync(candidate);
        var resume = new Resume(Guid.NewGuid(), jobId, candidateId, "synthetic.pdf", "synthetic.pdf", "synthetic-hash") { ParsingStatus = ResumeParsingStatus.Parsed };
        read.Setup(x => x.GetParsedResumesAsync(candidateId, jobId, It.IsAny<CancellationToken>())).ReturnsAsync(new[] { resume });
        var requirement = new JobRequirement(Guid.NewGuid(), jobId, "Skills", "C#");
        var requirements = new Mock<IJobRequirementPersistence>(); requirements.Setup(x => x.GetRequirementsByVersionAsync(jobId, 1, It.IsAny<CancellationToken>())).ReturnsAsync(new[] { requirement });
        var semantic = new Mock<ISemanticMatchingEngine>(); semantic.Setup(x => x.PerformSemanticMatchingAsync(resume.Id, It.IsAny<IReadOnlyList<JobRequirement>>(), It.IsAny<CancellationToken>())).Returns(() =>
        { cancel.Cancel(); if (boundary == "semantic-error") throw new IOException("SYNTHETIC_PROVIDER_FAILURE"); return Task.FromResult(new List<RequirementSemanticMatch> { new() { JobRequirementId = requirement.Id, BestResumeChunkContent = "SYNTHETIC ONLY", BestSimilarity = .5f } }); });
        var persistence = new Mock<IScreeningRunPersistence>();
        using var services = new ServiceCollection().AddSingleton(queue.Object).AddSingleton(read.Object).AddSingleton(requirements.Object)
            .AddSingleton<IHardFilterEngine, HardFilterEngine>().AddSingleton(semantic.Object)
            .AddSingleton(Mock.Of<ICandidateScoringEngine>()).AddSingleton(Mock.Of<ICandidateRankingEngine>()).AddSingleton(persistence.Object).BuildServiceProvider();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Tick(new ScreeningProcessingWorker(services, NullLogger<ScreeningProcessingWorker>.Instance), cancel.Token));
        semantic.Verify(x => x.PerformSemanticMatchingAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<JobRequirement>>(), It.IsAny<CancellationToken>()), boundary == "read" ? Times.Never() : Times.Once());
        persistence.VerifyNoOtherCalls(); NoFailureWrite(queue);
    }
}

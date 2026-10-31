using System.Reflection;
using CVFlow.Api.Workers;
using CVFlow.Application.AI;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Resumes;
using CVFlow.Domain.Constants;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using CVFlow.Infrastructure.Tests.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Moq;
using Npgsql;
using Xunit;

namespace CVFlow.Api.Tests.PostgresAcceptance;

public class ResumeRetryIsolationPostgresTests
{
    private const string Marker = "SYNTHETIC_PRIVATE_EXCEPTION_CONTENT";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ResumeRetry_UsesOnlyFencedRepositoryTransition_AndDoesNotLogPrivateException(bool newerGenerationCompletes)
    {
        var connection = TestConnectionHelper.GetConnectionString();
        Assert.True(PostgreSqlTestDatabase.IsOwnedVerificationTarget(new NpgsqlConnectionStringBuilder(connection), Environment.GetEnvironmentVariable("CVFLOW_TEST_SESSION")));
        await PostgreSqlTestDatabase.ResetAsync();
        var jobId = Guid.NewGuid(); var resumeId = Guid.NewGuid(); var queueId = Guid.NewGuid();
        await using (var seed = TestConnectionHelper.CreateContext())
        {
            seed.Jobs.Add(new Job(jobId, "Synthetic retry isolation")); await seed.SaveChangesAsync();
            seed.Resumes.Add(new Resume(resumeId, jobId, null, "synthetic.pdf", "synthetic-key", "synthetic-hash"));
            seed.AIProcessingJobs.Add(new AIProcessingJob(queueId, AIProcessingEntityType.Resume, resumeId, AIJobTypes.ProcessResume, "{}"));
            await seed.SaveChangesAsync();
        }
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var extractor = new PausingExtractor(); var logger = new CapturedLogger();
        var ai = new Mock<IAIService>(MockBehavior.Strict); var embedding = new Mock<IEmbeddingService>(MockBehavior.Strict);
        var storage = new Mock<IFileStorage>(MockBehavior.Strict);
        storage.Setup(x => x.OpenReadAsync("synthetic-key", It.IsAny<CancellationToken>())).ReturnsAsync(() => new MemoryStream(new byte[] { 1 }));
        var services = new ServiceCollection().AddLogging().AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddInfrastructure(connection); services.RemoveAll<IResumeTextExtractor>();
        services.AddSingleton<IResumeTextExtractor>(extractor); services.AddSingleton(ai.Object); services.AddSingleton(embedding.Object); services.AddSingleton(storage.Object);
        using var provider = services.BuildServiceProvider(); using var worker = new ResumeProcessingWorker(provider, logger);
        var method = typeof(ResumeProcessingWorker).GetMethod("TryProcessNextJobAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var processing = (Task<bool>)method.Invoke(worker, new object[] { budget.Token })!;
        Guid? candidateId = null;
        try
        {
            await extractor.Started.Task.WaitAsync(budget.Token);
            if (newerGenerationCompletes)
            {
                await using (var age = TestConnectionHelper.CreateContext())
                    await age.AIProcessingJobs.Where(j => j.Id == queueId).ExecuteUpdateAsync(s => s.SetProperty(j => j.ClaimedAt, DateTimeOffset.UtcNow.AddMinutes(-20)), budget.Token);
                await using (var recover = TestConnectionHelper.CreateContext()) await new AIProcessingJobRepository(recover).RecoverStaleJobsAsync(budget.Token);
                await using var newer = TestConnectionHelper.CreateContext(); var repository = new AIProcessingJobRepository(newer);
                Assert.Equal(queueId, (await repository.ClaimNextJobAsync(AIJobTypes.ProcessResume, "Resume", "new-generation", budget.Token))!.Id);
                var resume = await newer.Resumes.SingleAsync(r => r.Id == resumeId, budget.Token);
                var candidate = new Candidate(Guid.NewGuid(), "Synthetic newer candidate", "newer@example.invalid"); candidateId = candidate.Id;
                resume.CandidateId = candidate.Id; resume.ParsedText = "NEW_GENERATION_PARSED_SENTINEL"; resume.ParsingStatus = ResumeParsingStatus.Parsed;
                await new ResumePersistence(newer).CompleteResumeProcessingAsync(queueId, "new-generation", resume, candidate, Array.Empty<ResumeEmbedding>(), budget.Token);
            }
            extractor.Release.TrySetResult(); Assert.True(await processing);
        }
        finally
        {
            extractor.Release.TrySetResult(); budget.Cancel();
            try { await processing; } catch (OperationCanceledException) when (budget.IsCancellationRequested) { }
        }
        await using var verify = TestConnectionHelper.CreateContext();
        var durableJob = await verify.AIProcessingJobs.AsNoTracking().SingleAsync(j => j.Id == queueId);
        var durableResume = await verify.Resumes.AsNoTracking().SingleAsync(r => r.Id == resumeId);
        Assert.Equal(newerGenerationCompletes ? AIProcessingJobStatus.Completed : AIProcessingJobStatus.Pending, durableJob.Status);
        Assert.Equal(newerGenerationCompletes ? ResumeParsingStatus.Parsed : ResumeParsingStatus.Pending, durableResume.ParsingStatus);
        Assert.Equal(1, durableJob.RetryCount); Assert.Equal(candidateId, durableResume.CandidateId);
        Assert.Equal(newerGenerationCompletes ? "NEW_GENERATION_PARSED_SENTINEL" : null, durableResume.ParsedText);
        Assert.DoesNotContain(Marker, durableJob.ErrorMessage ?? "");
        if (!newerGenerationCompletes) Assert.Equal("PROCESSING_FAILURE", durableJob.ErrorMessage);
        Assert.DoesNotContain(Marker, string.Join('\n', logger.Events)); Assert.False(logger.SawException);
        ai.VerifyNoOtherCalls(); embedding.VerifyNoOtherCalls();
    }

    private sealed class PausingExtractor : IResumeTextExtractor
    {
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Supports(string extension) => extension == ".pdf";
        public async Task<string> ExtractTextAsync(Stream stream, CancellationToken ct)
        { Started.TrySetResult(); await Release.Task.WaitAsync(ct); throw new IOException(Marker); }
    }
    private sealed class CapturedLogger : ILogger<ResumeProcessingWorker>
    {
        public List<string> Events = new(); public bool SawException;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        { Events.Add(formatter(state, exception)); SawException |= exception != null; }
    }
}

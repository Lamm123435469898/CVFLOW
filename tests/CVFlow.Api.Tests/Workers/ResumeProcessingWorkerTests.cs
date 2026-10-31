using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Api.Workers;
using CVFlow.Application.AI;
using CVFlow.Application.AI.Models;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Resumes;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using CVFlow.Api.Tests.Helpers;

namespace CVFlow.Api.Tests.Workers;

public class ResumeProcessingWorkerTests
{
    // A robust integration-like test would be needed to actually test the worker's TryProcessNextJobAsync, 
    // but the task 010 requirements ask for worker routing audit tests:
    // "ResumeProcessingWorker requests exactly: ProcessResume + Resume"
    
    [Fact]
    public async Task ResumeProcessingWorker_ShouldRequest_ProcessResume_And_Resume()
    {
        // This is a static code inspection assertion, but we can verify it by mocking IAIProcessingJobRepository 
        // and calling TryProcessNextJobAsync via reflection or just relying on the integration tests.
        // The worker is designed to call `ClaimNextJobAsync("ProcessResume", "Resume", ...)`
        
        var mockRepo = new Mock<IAIProcessingJobRepository>();
        mockRepo.Setup(r => r.ClaimNextJobAsync("ProcessResume", "Resume", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIProcessingJob?)null)
            .Verifiable();
            
        var services = new ServiceCollection();
        services.AddScoped(_ => mockRepo.Object);
        var provider = services.BuildServiceProvider();
        
        var worker = new ResumeProcessingWorker(provider, Mock.Of<ILogger<ResumeProcessingWorker>>());
        
        var method = typeof(ResumeProcessingWorker).GetMethod("TryProcessNextJobAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var task = (Task<bool>)method!.Invoke(worker, new object[] { CancellationToken.None })!;
        await task;
        
        mockRepo.Verify();
    }

    [Fact]
    public async Task ResumeProcessingWorker_HappyPath_CompletesWithEmbeddings()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var resumeId = Guid.NewGuid();
        var aiJobId = Guid.NewGuid();
        var claimToken = "claim-token";

        var mockJobRepo = new Mock<IAIProcessingJobRepository>();
        var aiJob = new AIProcessingJob(aiJobId, AIProcessingEntityType.Resume, resumeId, CVFlow.Domain.Constants.AIJobTypes.ProcessResume, "{}");
        // Reflection to set claim token which is internal/private or we can just mock it returning a processing job
        aiJob.Status = AIProcessingJobStatus.Processing;
        aiJob.ClaimToken = claimToken;
        
        mockJobRepo.Setup(r => r.ClaimNextJobAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiJob);

        var mockAiService = new Mock<IAIService>();
        mockAiService.Setup(s => s.ExtractCandidateProfileAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExtractedCandidateProfileResult("Jane Doe", "jane@example.com", null, Array.Empty<CandidateEducation>(), Array.Empty<CandidateExperience>(), Array.Empty<string>()));

        var mockPersistence = new Mock<IResumePersistence>();
        mockPersistence.Setup(p => p.CompleteResumeProcessingAsync(
            It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Resume>(), It.IsAny<Candidate>(), It.IsAny<IReadOnlyList<ResumeEmbedding>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Verifiable();

        var mockStorage = new Mock<IFileStorage>();
        mockStorage.Setup(s => s.OpenReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MemoryStream());

        var mockExtractor = new Mock<IResumeTextExtractor>();
        mockExtractor.Setup(e => e.Supports(It.IsAny<string>())).Returns(true);
        mockExtractor.Setup(e => e.ExtractTextAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("extracted text");

        var mockChunker = new Mock<IResumeTextChunker>();
        mockChunker.Setup(c => c.ChunkText(It.IsAny<string>()))
            .Returns(Enumerable.Range(1, 16).Select(i => $"chunk {i}").ToList());

        var mockEmbeddingService = new Mock<IEmbeddingService>();
        mockEmbeddingService.Setup(s => s.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new float[768]); // Valid embedding

        // Setup DbContext
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var dbContext = new TestCVFlowDbContext(options);
        var resume = new Resume(resumeId, jobId, null, "test.pdf", "key", "hash");
        dbContext.Resumes.Add(resume);
        dbContext.AIProcessingJobs.Add(aiJob);
        await dbContext.SaveChangesAsync();

        var services = new ServiceCollection();
        services.AddScoped(_ => mockJobRepo.Object);
        services.AddScoped(_ => mockAiService.Object);
        services.AddScoped(_ => mockPersistence.Object);
        services.AddScoped(_ => mockStorage.Object);
        services.AddScoped<IEnumerable<IResumeTextExtractor>>(_ => new[] { mockExtractor.Object });
        services.AddScoped(_ => mockChunker.Object);
        services.AddScoped(_ => mockEmbeddingService.Object);
        services.AddScoped<CVFlowDbContext>(_ => dbContext);

        var provider = services.BuildServiceProvider();
        var worker = new ResumeProcessingWorker(provider, Mock.Of<ILogger<ResumeProcessingWorker>>());

        // Act
        var method = typeof(ResumeProcessingWorker).GetMethod("TryProcessNextJobAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = await (Task<bool>)method!.Invoke(worker, new object[] { CancellationToken.None })!;

        // Assert
        Assert.True(result);
        mockPersistence.Verify(p => p.CompleteResumeProcessingAsync(
            aiJobId, 
            It.IsAny<string>(), 
            It.Is<Resume>(r => r.ParsedText == "extracted text" && r.ParsingStatus == ResumeParsingStatus.Parsed), 
            It.Is<Candidate>(c => c.FullName == "Jane Doe"), 
            It.Is<IReadOnlyList<ResumeEmbedding>>(list => list.Count == 16 && list[0].Embedding.Count == 768),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ResumeProcessingWorker_InvalidEmbeddingDimension_FailsJobAndCreatesNoCandidate()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var resumeId = Guid.NewGuid();
        var aiJobId = Guid.NewGuid();
        
        var mockJobRepo = new Mock<IAIProcessingJobRepository>();
        var aiJob = new AIProcessingJob(aiJobId, AIProcessingEntityType.Resume, resumeId, CVFlow.Domain.Constants.AIJobTypes.ProcessResume, "{}");
        aiJob.Status = AIProcessingJobStatus.Processing;
        aiJob.ClaimToken = "claim";
        
        mockJobRepo.Setup(r => r.ClaimNextJobAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiJob);
            
        mockJobRepo.Setup(r => r.FailJobAsync(aiJobId, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Verifiable();

        var mockAiService = new Mock<IAIService>();
        mockAiService.Setup(s => s.ExtractCandidateProfileAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExtractedCandidateProfileResult("Jane Doe", null!, null, Array.Empty<CandidateEducation>(), Array.Empty<CandidateExperience>(), Array.Empty<string>()));

        var mockPersistence = new Mock<IResumePersistence>();

        var mockStorage = new Mock<IFileStorage>();
        mockStorage.Setup(s => s.OpenReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(new MemoryStream());

        var mockExtractor = new Mock<IResumeTextExtractor>();
        mockExtractor.Setup(e => e.Supports(It.IsAny<string>())).Returns(true);
        mockExtractor.Setup(e => e.ExtractTextAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())).ReturnsAsync("text");

        var mockChunker = new Mock<IResumeTextChunker>();
        mockChunker.Setup(c => c.ChunkText(It.IsAny<string>()))
            .Returns(new List<string> { "chunk 1" });

        var mockEmbeddingService = new Mock<IEmbeddingService>();
        mockEmbeddingService.Setup(s => s.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new float[767]); // INVALID embedding dimension

        var options = new DbContextOptionsBuilder<CVFlowDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var dbContext = new TestCVFlowDbContext(options);
        dbContext.Resumes.Add(new Resume(resumeId, jobId, null, "test.pdf", "key", "hash"));
        dbContext.AIProcessingJobs.Add(aiJob);
        await dbContext.SaveChangesAsync();

        var services = new ServiceCollection();
        services.AddScoped(_ => mockJobRepo.Object);
        services.AddScoped(_ => mockAiService.Object);
        services.AddScoped(_ => mockPersistence.Object);
        services.AddScoped(_ => mockStorage.Object);
        services.AddScoped<IEnumerable<IResumeTextExtractor>>(_ => new[] { mockExtractor.Object });
        services.AddScoped(_ => mockChunker.Object);
        services.AddScoped(_ => mockEmbeddingService.Object);
        services.AddScoped<CVFlowDbContext>(_ => dbContext);

        var worker = new ResumeProcessingWorker(services.BuildServiceProvider(), Mock.Of<ILogger<ResumeProcessingWorker>>());

        // Act
        var method = typeof(ResumeProcessingWorker).GetMethod("TryProcessNextJobAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = await (Task<bool>)method!.Invoke(worker, new object[] { CancellationToken.None })!;

        // Assert
        Assert.True(result);
        
        // Ensure CompleteResumeProcessingAsync was NOT called, meaning no Candidate was saved
        mockPersistence.Verify(p => p.CompleteResumeProcessingAsync(
            It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Resume>(), It.IsAny<Candidate>(), It.IsAny<IReadOnlyList<ResumeEmbedding>>(), It.IsAny<CancellationToken>()), Times.Never);
            
        // Ensure job was failed
        mockJobRepo.Verify();
    }

    [Fact]
    public async Task ResumeProcessingWorker_OverCapacityResume_IsRejectedBeforeAnyProviderCall()
    {
        var jobId = Guid.NewGuid();
        var resumeId = Guid.NewGuid();
        var aiJobId = Guid.NewGuid();
        var aiJob = new AIProcessingJob(aiJobId, AIProcessingEntityType.Resume, resumeId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessResume, "{}")
        { Status = AIProcessingJobStatus.Processing, ClaimToken = "capacity-claim" };

        var jobRepository = new Mock<IAIProcessingJobRepository>(MockBehavior.Strict);
        jobRepository.Setup(r => r.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.ProcessResume,
                AIProcessingEntityType.Resume.ToString(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiJob);
        jobRepository.Setup(r => r.FailJobAsync(aiJobId, It.IsAny<string>(), "INVALID_PROCESSING_DATA",
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var ai = new Mock<IAIService>(MockBehavior.Strict);
        var embeddings = new Mock<IEmbeddingService>(MockBehavior.Strict);
        var persistence = new Mock<IResumePersistence>(MockBehavior.Strict);
        var storage = new Mock<IFileStorage>(MockBehavior.Strict);
        storage.Setup(s => s.OpenReadAsync("synthetic-key", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MemoryStream());
        var extractor = new Mock<IResumeTextExtractor>(MockBehavior.Strict);
        extractor.Setup(e => e.Supports(".pdf")).Returns(true);
        extractor.Setup(e => e.ExtractTextAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new string('x', 25_000));

        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var dbContext = new TestCVFlowDbContext(options);
        dbContext.Resumes.Add(new Resume(resumeId, jobId, null, "synthetic.pdf", "synthetic-key", "synthetic-hash"));
        dbContext.AIProcessingJobs.Add(aiJob);
        await dbContext.SaveChangesAsync();

        var services = new ServiceCollection();
        services.AddScoped(_ => jobRepository.Object);
        services.AddScoped(_ => ai.Object);
        services.AddScoped(_ => persistence.Object);
        services.AddScoped(_ => storage.Object);
        services.AddScoped<IEnumerable<IResumeTextExtractor>>(_ => new[] { extractor.Object });
        services.AddScoped<IResumeTextChunker, ResumeTextChunker>();
        services.AddScoped(_ => embeddings.Object);
        services.AddScoped<CVFlowDbContext>(_ => dbContext);
        var worker = new ResumeProcessingWorker(services.BuildServiceProvider(), Mock.Of<ILogger<ResumeProcessingWorker>>());

        var method = typeof(ResumeProcessingWorker).GetMethod("TryProcessNextJobAsync",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var processed = await (Task<bool>)method.Invoke(worker, new object[] { CancellationToken.None })!;

        Assert.True(processed);
        ai.VerifyNoOtherCalls();
        embeddings.VerifyNoOtherCalls();
        persistence.VerifyNoOtherCalls();
        jobRepository.Verify(r => r.FailJobAsync(aiJobId, It.IsAny<string>(), "INVALID_PROCESSING_DATA",
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \t  \r\n  ")]
    public async Task ResumeProcessingWorker_EmptyOrWhitespaceExtractedText_FailsJobAndPreventsDownstreamProcessing(string emptyOrWhitespaceText)
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var resumeId = Guid.NewGuid();
        var aiJobId = Guid.NewGuid();
        var claimToken = "claim-token-empty-text";

        var mockJobRepo = new Mock<IAIProcessingJobRepository>();
        var aiJob = new AIProcessingJob(aiJobId, AIProcessingEntityType.Resume, resumeId, CVFlow.Domain.Constants.AIJobTypes.ProcessResume, "{}");
        aiJob.Status = AIProcessingJobStatus.Processing;
        aiJob.ClaimToken = claimToken;

        mockJobRepo.Setup(r => r.ClaimNextJobAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiJob);

        mockJobRepo.Setup(r => r.FailJobAsync(aiJobId, It.IsAny<string>(), "PROCESSING_FAILURE", It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Verifiable();

        var mockAiService = new Mock<IAIService>();
        var mockPersistence = new Mock<IResumePersistence>();
        var mockStorage = new Mock<IFileStorage>();
        mockStorage.Setup(s => s.OpenReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(new MemoryStream());

        var mockExtractor = new Mock<IResumeTextExtractor>();
        mockExtractor.Setup(e => e.Supports(It.IsAny<string>())).Returns(true);
        mockExtractor.Setup(e => e.ExtractTextAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(emptyOrWhitespaceText);

        var mockChunker = new Mock<IResumeTextChunker>();
        var mockEmbeddingService = new Mock<IEmbeddingService>();

        var inMemoryDbName = Guid.NewGuid().ToString();
        var options = new DbContextOptionsBuilder<CVFlowDbContext>().UseInMemoryDatabase(inMemoryDbName).Options;
        using (var setupContext = new TestCVFlowDbContext(options))
        {
            var resume = new Resume(resumeId, jobId, null, "scanned_or_empty.pdf", "key", "hash");
            setupContext.Resumes.Add(resume);
            setupContext.AIProcessingJobs.Add(aiJob);
            await setupContext.SaveChangesAsync();
        }

        var services = new ServiceCollection();
        services.AddScoped(_ => mockJobRepo.Object);
        services.AddScoped(_ => mockAiService.Object);
        services.AddScoped(_ => mockPersistence.Object);
        services.AddScoped(_ => mockStorage.Object);
        services.AddScoped<IEnumerable<IResumeTextExtractor>>(_ => new[] { mockExtractor.Object });
        services.AddScoped(_ => mockChunker.Object);
        services.AddScoped(_ => mockEmbeddingService.Object);
        services.AddScoped<CVFlowDbContext>(_ => new TestCVFlowDbContext(options));

        var worker = new ResumeProcessingWorker(services.BuildServiceProvider(), Mock.Of<ILogger<ResumeProcessingWorker>>());

        // Act
        var method = typeof(ResumeProcessingWorker).GetMethod("TryProcessNextJobAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = await (Task<bool>)method!.Invoke(worker, new object[] { CancellationToken.None })!;

        // Assert
        Assert.True(result);

        // 1 & 2: Empty/whitespace string extraction halts pipeline
        // 3: Gemini is never called
        mockAiService.Verify(s => s.ExtractCandidateProfileAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);

        // 4: Chunker is never called
        mockChunker.Verify(c => c.ChunkText(It.IsAny<string>()), Times.Never);

        // 5: Embedding service is never called
        mockEmbeddingService.Verify(e => e.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);

        // 6: Candidate persistence never occurs
        mockPersistence.Verify(p => p.CompleteResumeProcessingAsync(
            It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Resume>(), It.IsAny<Candidate>(), It.IsAny<IReadOnlyList<ResumeEmbedding>>(), It.IsAny<CancellationToken>()), Times.Never);

        // 7: Resume is NOT marked Parsed; CandidateId is NOT linked
        using var verifyContext = new TestCVFlowDbContext(options);
        var updatedResume = await verifyContext.Resumes.FindAsync(resumeId);
        Assert.NotNull(updatedResume);
        Assert.NotEqual(ResumeParsingStatus.Parsed, updatedResume.ParsingStatus);
        Assert.Equal(ResumeParsingStatus.Pending, updatedResume.ParsingStatus);
        Assert.Null(updatedResume.CandidateId);
        Assert.Null(updatedResume.ParsedText);

        // 8 & 9: FailJobAsync is invoked with retry preserved
        mockJobRepo.Verify(r => r.FailJobAsync(aiJobId, It.IsAny<string>(), "PROCESSING_FAILURE", It.IsAny<CancellationToken>()), Times.Once);
    }
}

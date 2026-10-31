using CVFlow.Application.AI;
using CVFlow.Application.AI.Models;
using CVFlow.Application.Marketplace;
using CVFlow.Application.Screening;
using CVFlow.Domain.Entities;
using Moq;
using Xunit;

namespace CVFlow.Application.Tests.Marketplace;

public class PrivateCheckCapacityTests
{
    private static PublicJob Job(int count) => new(Guid.NewGuid(), "Synthetic capacity", "Synthetic", "Synthetic JD", 1, 1,
        DateTimeOffset.UtcNow, Enumerable.Range(0, count).Select(i => new PublicRequirement(Guid.NewGuid(), "Skills", "Synthetic skill " + i, false, null, null, null)).ToArray());
    private static Mock<IAIService> Ai()
    {
        var ai = new Mock<IAIService>(MockBehavior.Strict);
        ai.Setup(x => x.ExtractCandidateProfileAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(
            new ExtractedCandidateProfileResult("Synthetic", "synthetic@example.invalid", null, Array.Empty<CandidateEducation>(), Array.Empty<CandidateExperience>(), new[] { "C#" }));
        return ai;
    }
    private static Mock<IResumeTextChunker> Chunks(int count)
    {
        var chunker = new Mock<IResumeTextChunker>(); chunker.Setup(x => x.ChunkText(It.IsAny<string>()))
            .Returns(Enumerable.Range(0, count).Select(i => "Synthetic chunk " + i).ToList()); return chunker;
    }

    [Fact]
    public async Task MaximumAcceptedShape_UsesOneProfileAnd36Embeddings_WithoutRepeatingChunksPerCriterion()
    {
        var ai = Ai(); var embedding = new Mock<IEmbeddingService>(); var vector = new float[768]; vector[0] = 1;
        embedding.Setup(x => x.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(new ReadOnlyMemory<float>(vector));
        var evaluator = new PrivateCvEvaluator(ai.Object, embedding.Object, Chunks(16).Object, new HardFilterEngine(), new CandidateScoringEngine());
        var result = await evaluator.EvaluateAsync("Synthetic CV", Job(20), CancellationToken.None);
        Assert.Equal(20, result.Requirements.Count); Assert.Equal(100m, result.OverallScore);
        ai.Verify(x => x.ExtractCandidateProfileAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        embedding.Verify(x => x.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(36));
    }

    [Theory]
    [InlineData(17, 20)]
    [InlineData(16, 21)]
    public async Task ExceededShape_IsRejectedBeforeAnyProviderWork(int chunks, int requirements)
    {
        var ai = new Mock<IAIService>(MockBehavior.Strict); var embedding = new Mock<IEmbeddingService>(MockBehavior.Strict);
        var evaluator = new PrivateCvEvaluator(ai.Object, embedding.Object, Chunks(chunks).Object, new HardFilterEngine(), new CandidateScoringEngine());
        var error = await Assert.ThrowsAsync<MarketplaceException>(() => evaluator.EvaluateAsync("Synthetic CV", Job(requirements), CancellationToken.None));
        Assert.Equal(400, error.Status); ai.VerifyNoOtherCalls(); embedding.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task LegacyPublicationWithOversizedCriterion_IsRejectedBeforeProfileOrEmbedding()
    {
        var ai = new Mock<IAIService>(MockBehavior.Strict); var embedding = new Mock<IEmbeddingService>(MockBehavior.Strict);
        var job = Job(1); job = job with { Requirements = new[] { job.Requirements[0] with { Requirement = new string('x', 2001) } } };
        var evaluator = new PrivateCvEvaluator(ai.Object, embedding.Object, Chunks(1).Object, new HardFilterEngine(), new CandidateScoringEngine());
        var error = await Assert.ThrowsAsync<MarketplaceException>(() => evaluator.EvaluateAsync("Synthetic CV", job, default));
        Assert.Equal(400, error.Status); ai.VerifyNoOtherCalls(); embedding.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task CancellationDuringEmbedding_StopsBeforeRemainingRequestsOrAResult()
    {
        using var cancellation = new CancellationTokenSource(); var ai = Ai(); var embedding = new Mock<IEmbeddingService>();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        embedding.Setup(x => x.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (string _, CancellationToken ct) => { started.TrySetResult(); await Task.Delay(Timeout.InfiniteTimeSpan, ct); return ReadOnlyMemory<float>.Empty; });
        var evaluator = new PrivateCvEvaluator(ai.Object, embedding.Object, Chunks(16).Object, new HardFilterEngine(), new CandidateScoringEngine());
        var task = evaluator.EvaluateAsync("Synthetic CV", Job(20), cancellation.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2)); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        embedding.Verify(x => x.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}

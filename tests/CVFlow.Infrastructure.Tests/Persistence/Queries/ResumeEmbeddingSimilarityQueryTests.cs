using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Queries;
using FluentAssertions;
using Xunit;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Tests.Persistence.Queries;

[Collection("PostgreSQL Integration")]
public class ResumeEmbeddingSimilarityQueryTests : IAsyncLifetime
{
    private readonly CVFlowDbContext _context;
    private readonly ResumeEmbeddingSimilarityQuery _query;
    private readonly CVFlowDbContext _seedingContext;

    public ResumeEmbeddingSimilarityQueryTests()
    {
        _context = TestConnectionHelper.CreateContext();
        _seedingContext = TestConnectionHelper.CreateContext();
        _query = new ResumeEmbeddingSimilarityQuery(_context);
    }

    public async Task InitializeAsync()
    {
        await _seedingContext.Database.EnsureCreatedAsync();

        // Clear existing data from tests
        await _seedingContext.Database.ExecuteSqlRawAsync("TRUNCATE TABLE resume_embeddings CASCADE;");
        await _seedingContext.Database.ExecuteSqlRawAsync("TRUNCATE TABLE resumes CASCADE;");
        await _seedingContext.Database.ExecuteSqlRawAsync("TRUNCATE TABLE jobs CASCADE;");
    }

    public Task DisposeAsync()
    {
        _context.Dispose();
        _seedingContext.Dispose();
        return Task.CompletedTask;
    }

    private async Task SeedResumeAndEmbeddingsAsync(Guid resumeId, params (int chunkIndex, string content, float[] vector)[] chunks)
    {
        var job = new Job(Guid.NewGuid(), "Job");
        var resume = new Resume(resumeId, job.Id, null, "test.pdf", "raw", "{}");
        
        await _seedingContext.Set<Job>().AddAsync(job);
        await _seedingContext.Set<Resume>().AddAsync(resume);
        await _seedingContext.SaveChangesAsync();
        
        foreach (var c in chunks)
        {
            var emb = new ResumeEmbedding(Guid.NewGuid(), resumeId, c.chunkIndex, c.content, c.vector);
            await _seedingContext.Set<ResumeEmbedding>().AddAsync(emb);
        }
        await _seedingContext.SaveChangesAsync();
    }

    [Fact]
    public async Task FindBestMatchAsync_IdenticalVector_DistanceIsApproximatelyZero()
    {
        // Arrange
        var resumeId = Guid.NewGuid();
        var vector = new float[768];
        Array.Fill(vector, 0.1f);
        await SeedResumeAndEmbeddingsAsync(resumeId, (1, "Content", vector));

        // Act
        var result = await _query.FindBestMatchAsync(resumeId, vector, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result!.ChunkIndex.Should().Be(1);
        result.Content.Should().Be("Content");
        result.CosineDistance.Should().BeApproximately(0, 0.0001);
    }

    [Fact]
    public async Task FindBestMatchAsync_OrthogonalVector_DistanceIsApproximatelyOne()
    {
        // Arrange
        var resumeId = Guid.NewGuid();
        var v1 = new float[768];
        v1[0] = 1.0f; // Vector [1, 0, 0...]
        var v2 = new float[768];
        v2[1] = 1.0f; // Vector [0, 1, 0...] Orthogonal
        await SeedResumeAndEmbeddingsAsync(resumeId, (1, "Content", v1));

        // Act
        var result = await _query.FindBestMatchAsync(resumeId, v2, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result!.CosineDistance.Should().BeApproximately(1, 0.0001); // Cosine distance = 1 - cosine similarity (which is 0)
    }

    [Fact]
    public async Task FindBestMatchAsync_NegativeCosine_DistanceIsApproximatelyTwo()
    {
        // Arrange
        var resumeId = Guid.NewGuid();
        var v1 = new float[768];
        v1[0] = 1.0f;
        var v2 = new float[768];
        v2[0] = -1.0f; // Opposite direction
        await SeedResumeAndEmbeddingsAsync(resumeId, (1, "Content", v1));

        // Act
        var result = await _query.FindBestMatchAsync(resumeId, v2, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result!.CosineDistance.Should().BeApproximately(2, 0.0001); // 1 - (-1) = 2
    }

    [Fact]
    public async Task FindBestMatchAsync_NearestOfMultipleChunksSelected()
    {
        // Arrange
        var resumeId = Guid.NewGuid();
        
        var queryVector = new float[768];
        queryVector[0] = 1.0f;

        var farVector = new float[768];
        farVector[1] = 1.0f; // distance ~1

        var closeVector = new float[768];
        closeVector[0] = 0.9f; // very close distance ~0

        await SeedResumeAndEmbeddingsAsync(resumeId, 
            (1, "Far Chunk", farVector),
            (2, "Close Chunk", closeVector)
        );

        // Act
        var result = await _query.FindBestMatchAsync(resumeId, queryVector, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result!.ChunkIndex.Should().Be(2);
        result.Content.Should().Be("Close Chunk");
    }

    [Fact]
    public async Task FindBestMatchAsync_QueryScopedToResumeId_DoesNotLeak()
    {
        // Arrange
        var targetResumeId = Guid.NewGuid();
        var otherResumeId = Guid.NewGuid();
        
        var queryVector = new float[768];
        queryVector[0] = 1.0f;

        var otherCloseVector = new float[768];
        otherCloseVector[0] = 1.0f; // Perfect match but WRONG resume

        var targetFarVector = new float[768];
        targetFarVector[1] = 1.0f; // Bad match but CORRECT resume

        await SeedResumeAndEmbeddingsAsync(targetResumeId, (1, "Target Content", targetFarVector));
        await SeedResumeAndEmbeddingsAsync(otherResumeId, (2, "Other Content", otherCloseVector));

        // Act
        var result = await _query.FindBestMatchAsync(targetResumeId, queryVector, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result!.ChunkIndex.Should().Be(1);
        result.Content.Should().Be("Target Content");
        // Ensure the distance is the one from the bad match, proving it didn't pick the perfect match from the other resume
        result.CosineDistance.Should().BeApproximately(1, 0.0001);
    }

    [Fact]
    public async Task FindBestMatchAsync_ZeroRows_ReturnsNull()
    {
        // Arrange
        var resumeId = Guid.NewGuid();
        var vector = new float[768];

        // Act
        var result = await _query.FindBestMatchAsync(resumeId, vector, CancellationToken.None);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task FindBestMatchAsync_InvalidDimension_FailsClosed()
    {
        // Arrange
        var resumeId = Guid.NewGuid();
        var v1 = new float[768];
        await SeedResumeAndEmbeddingsAsync(resumeId, (1, "Content", v1));
        
        var invalidQueryVector = new float[767]; // Missing 1 dimension

        // Act
        Func<Task> act = async () => await _query.FindBestMatchAsync(resumeId, invalidQueryVector, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<Exception>(); // Npgsql will throw because vector dimension mismatch
    }
}

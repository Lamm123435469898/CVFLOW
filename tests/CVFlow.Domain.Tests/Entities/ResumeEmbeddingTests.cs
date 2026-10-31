using CVFlow.Domain.Entities;
using FluentAssertions;
using System;
using Xunit;

namespace CVFlow.Domain.Tests.Entities;

public class ResumeEmbeddingTests
{
    [Fact]
    public void Constructor_WithValid768Dimensions_Succeeds()
    {
        var validVector = new float[768];
        validVector[0] = 1.0f;

        var embedding = new ResumeEmbedding(Guid.NewGuid(), Guid.NewGuid(), 0, "Test", validVector);

        embedding.Embedding.Should().HaveCount(768);
        embedding.Embedding[0].Should().Be(1.0f);
    }

    [Fact]
    public void Constructor_WithInvalidDimension_ThrowsArgumentException()
    {
        var invalidVector = new float[767];

        Action act = () => new ResumeEmbedding(Guid.NewGuid(), Guid.NewGuid(), 0, "Test", invalidVector);

        act.Should().Throw<ArgumentException>().WithMessage("*768*");
    }
    
    [Fact]
    public void Constructor_WithInvalidDimension769_ThrowsArgumentException()
    {
        var invalidVector = new float[769];

        Action act = () => new ResumeEmbedding(Guid.NewGuid(), Guid.NewGuid(), 0, "Test", invalidVector);

        act.Should().Throw<ArgumentException>().WithMessage("*768*");
    }

    [Fact]
    public void Constructor_DefensivelyCopiesInputVector()
    {
        var sourceVector = new float[768];
        sourceVector[0] = 1.0f;

        var embedding = new ResumeEmbedding(Guid.NewGuid(), Guid.NewGuid(), 0, "Test", sourceVector);

        // Mutate source array
        sourceVector[0] = 99.0f;

        // Internal state must not change
        embedding.Embedding[0].Should().Be(1.0f);
    }

    [Fact]
    public void Constructor_WithNullVector_ThrowsArgumentNullException()
    {
        Action act = () => new ResumeEmbedding(Guid.NewGuid(), Guid.NewGuid(), 0, "Test", null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Constructor_WithNullOrEmptyContent_ThrowsArgumentException()
    {
        var validVector = new float[768];

        Action act1 = () => new ResumeEmbedding(Guid.NewGuid(), Guid.NewGuid(), 0, null!, validVector);
        Action act2 = () => new ResumeEmbedding(Guid.NewGuid(), Guid.NewGuid(), 0, "", validVector);
        Action act3 = () => new ResumeEmbedding(Guid.NewGuid(), Guid.NewGuid(), 0, "   ", validVector);

        act1.Should().Throw<ArgumentException>();
        act2.Should().Throw<ArgumentException>();
        act3.Should().Throw<ArgumentException>();
    }
}

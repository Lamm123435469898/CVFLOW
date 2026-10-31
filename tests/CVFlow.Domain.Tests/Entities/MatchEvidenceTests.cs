using System;
using Xunit;
using CVFlow.Domain.Entities;

namespace CVFlow.Domain.Tests.Entities;

public class MatchEvidenceTests
{
    [Theory]
    [InlineData(-1.0)]
    [InlineData(0.0)]
    [InlineData(1.0)]
    [InlineData(1.00009)] // Within 1e-4 tolerance
    [InlineData(-1.00009)] // Within 1e-4 tolerance
    public void Constructor_ValidSimilarity_Succeeds(double similarity)
    {
        var evidence = new MatchEvidence(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), similarity, "text", "ref");
        
        Assert.Equal(similarity, evidence.SemanticSimilarity);
        Assert.Null(evidence.Score);
        Assert.Equal("text", evidence.EvidenceText);
        Assert.Equal("ref", evidence.SourceReference);
    }

    [Theory]
    [InlineData(-1.001)] // Outside 1e-4 tolerance
    [InlineData(1.001)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Constructor_InvalidSimilarity_ThrowsArgumentOutOfRangeException(double similarity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => 
            new MatchEvidence(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), similarity, null, null));
    }

    [Fact]
    public void Constructor_EmptyResultId_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => 
            new MatchEvidence(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), 0.5, null, null));
    }

    [Fact]
    public void Constructor_EmptyJobRequirementId_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => 
            new MatchEvidence(Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, 0.5, null, null));
    }

    [Theory]
    [InlineData(50.5)]
    [InlineData(0.0)]
    [InlineData(100.0)]
    [InlineData(null)]
    public void SetScore_ValidScore_Succeeds(double? scoreVal)
    {
        decimal? validScore = scoreVal.HasValue ? (decimal)scoreVal.Value : null;
        var evidence = new MatchEvidence(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0.5, null, null);
        
        evidence.SetScore(validScore);
        
        Assert.Equal(validScore, evidence.Score);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(100.1)]
    public void SetScore_InvalidScore_ThrowsArgumentOutOfRangeException(double invalidScore)
    {
        var evidence = new MatchEvidence(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0.5, null, null);
        Assert.Throws<ArgumentOutOfRangeException>(() => evidence.SetScore((decimal)invalidScore));
    }
}

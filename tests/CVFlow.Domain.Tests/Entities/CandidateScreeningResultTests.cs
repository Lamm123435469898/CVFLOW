using System;
using Xunit;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Tests.Entities;

public class CandidateScreeningResultTests
{
    [Fact]
    public void Constructor_InitializesWithPassedScoreAndNullScore()
    {
        var result = new CandidateScreeningResult(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), HardFilterStatus.Pass);
        
        Assert.Equal(HardFilterStatus.Pass, result.HardRequirementResult);
        Assert.Null(result.OverallScore);
    }

    [Theory]
    [InlineData(HardFilterStatus.Pass)]
    [InlineData(HardFilterStatus.Fail)]
    [InlineData(HardFilterStatus.Unknown)]
    public void Property_HardRequirementResult_CanBeSetToAllStates(HardFilterStatus status)
    {
        var result = new CandidateScreeningResult(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), HardFilterStatus.Unknown);
        result.HardRequirementResult = status;
        Assert.Equal(status, result.HardRequirementResult);
    }

    [Theory]
    [InlineData(50.5)]
    [InlineData(0.0)]
    [InlineData(100.0)]
    public void Property_OverallScore_ValidScore_Succeeds(decimal validScore)
    {
        var result = new CandidateScreeningResult(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), HardFilterStatus.Unknown);
        result.OverallScore = validScore;
        
        Assert.Equal(validScore, result.OverallScore);
    }

    [Fact]
    public void Property_OverallScore_MayBeNull()
    {
        var result = new CandidateScreeningResult(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), HardFilterStatus.Unknown);
        result.OverallScore = 50m;
        result.OverallScore = null;
        
        Assert.Null(result.OverallScore);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(100.1)]
    public void Property_OverallScore_InvalidScore_ThrowsArgumentOutOfRangeException(decimal invalidScore)
    {
        var result = new CandidateScreeningResult(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), HardFilterStatus.Unknown);
        Assert.Throws<ArgumentOutOfRangeException>(() => result.OverallScore = invalidScore);
    }
}

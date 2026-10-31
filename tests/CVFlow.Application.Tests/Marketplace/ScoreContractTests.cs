using CVFlow.Application.Screening;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Xunit;

namespace CVFlow.Application.Tests.Marketplace;

public class ScoreContractTests
{
    private readonly CandidateScoringEngine scoring = new();

    [Theory]
    [InlineData(-0.5, 0)]
    [InlineData(0, 0)]
    [InlineData(0.8, 80)]
    [InlineData(1, 100)]
    public void Evidence_IsClampedSimilarity_NotProbability(double similarity, int expected)
        => Assert.Equal((decimal)expected, scoring.CalculateEvidenceScore(similarity));

    [Theory]
    [InlineData(HardFilterStatus.Pass)]
    [InlineData(HardFilterStatus.Unknown)]
    public void Overall_UsesEqualMean_UnknownIsNotFailure(HardFilterStatus status)
    {
        var evidence = new[] { Evidence(1), Evidence(0.4) };
        Assert.Equal(70m, scoring.CalculateOverallScore(status, evidence, 2));
    }

    [Fact]
    public void HardFailure_IsUnscored_AndMissingEvidenceIsNotFabricated()
    {
        Assert.Null(scoring.CalculateOverallScore(HardFilterStatus.Fail, Array.Empty<MatchEvidence>(), 2));
        Assert.Throws<InvalidOperationException>(() => scoring.CalculateOverallScore(HardFilterStatus.Pass, Array.Empty<MatchEvidence>(), 2));
    }

    private MatchEvidence Evidence(double similarity)
    {
        var item = new MatchEvidence(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), similarity, "Synthetic quote", "synthetic");
        item.SetScore(scoring.CalculateEvidenceScore(similarity));
        return item;
    }
}

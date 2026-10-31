using System;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Xunit;

namespace CVFlow.Domain.Tests.Entities;

public class CandidateRequirementEvaluationTests
{
    [Fact]
    public void Constructor_SetsPropertiesCorrectly()
    {
        // Arrange
        var id = Guid.NewGuid();
        var resultId = Guid.NewGuid();
        var reqId = Guid.NewGuid();
        var status = HardFilterStatus.Pass;

        // Act
        var eval = new CandidateRequirementEvaluation(id, resultId, reqId, status);

        // Assert
        Assert.Equal(id, eval.Id);
        Assert.Equal(resultId, eval.CandidateScreeningResultId);
        Assert.Equal(reqId, eval.JobRequirementId);
        Assert.Equal(status, eval.Status);
        Assert.True(eval.CreatedAt <= DateTimeOffset.UtcNow);
        Assert.True(eval.UpdatedAt <= DateTimeOffset.UtcNow);
    }
}

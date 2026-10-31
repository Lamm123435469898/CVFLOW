using System;
using Xunit;
using CVFlow.Domain.ValueObjects;
using CVFlow.Domain.Entities;

namespace CVFlow.Domain.Tests.Entities;

public class EvaluationRuleTests
{
    [Fact]
    public void Constructor_ValidInputs_CreatesRule()
    {
        var rule = new EvaluationRule("required_skill", "equals_normalized", "C#");
        Assert.Equal("required_skill", rule.Type);
        Assert.Equal("equals_normalized", rule.Operator);
        Assert.Equal("C#", rule.Value);
    }

    [Fact]
    public void Constructor_InvalidType_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new EvaluationRule("optional_skill", "equals_normalized", "C#"));
    }

    [Fact]
    public void Constructor_InvalidOperator_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new EvaluationRule("required_skill", "contains", "C#"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Constructor_EmptyValue_ThrowsArgumentException(string invalidValue)
    {
        Assert.Throws<ArgumentException>(() => new EvaluationRule("required_skill", "equals_normalized", invalidValue));
    }
}

public class JobRequirementTests
{
    [Fact]
    public void SetConfiguration_ValidHardRequirement_WithRule_Succeeds()
    {
        var req = new JobRequirement(Guid.NewGuid(), Guid.NewGuid(), "Skills", "C#");
        var rule = new EvaluationRule("required_skill", "equals_normalized", "C#");
        req.SetConfiguration(true, rule);
        
        Assert.True(req.IsHardRequirement);
        Assert.NotNull(req.EvaluationRule);
    }

    [Fact]
    public void SetConfiguration_ValidHardRequirement_NullRule_Succeeds()
    {
        var req = new JobRequirement(Guid.NewGuid(), Guid.NewGuid(), "Skills", "C#");
        req.SetConfiguration(true, null);
        
        Assert.True(req.IsHardRequirement);
        Assert.Null(req.EvaluationRule);
    }

    [Fact]
    public void SetConfiguration_OptionalRequirement_NullRule_Succeeds()
    {
        var req = new JobRequirement(Guid.NewGuid(), Guid.NewGuid(), "Skills", "C#");
        req.SetConfiguration(false, null);
        
        Assert.False(req.IsHardRequirement);
        Assert.Null(req.EvaluationRule);
    }

    [Fact]
    public void SetConfiguration_OptionalRequirement_WithRule_ThrowsInvalidOperationException()
    {
        var req = new JobRequirement(Guid.NewGuid(), Guid.NewGuid(), "Skills", "C#");
        var rule = new EvaluationRule("required_skill", "equals_normalized", "C#");
        
        Assert.Throws<InvalidOperationException>(() => req.SetConfiguration(false, rule));
    }
}

using System;

namespace CVFlow.Domain.ValueObjects;

public record EvaluationRule
{
    public string Type { get; init; }
    public string Operator { get; init; }
    public string Value { get; init; }

    public EvaluationRule(string type, string @operator, string value)
    {
        if (type != "required_skill")
        {
            throw new ArgumentException("EvaluationRule Type must be 'required_skill'.", nameof(type));
        }

        if (@operator != "equals_normalized")
        {
            throw new ArgumentException("EvaluationRule Operator must be 'equals_normalized'.", nameof(@operator));
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("EvaluationRule Value cannot be empty or whitespace.", nameof(value));
        }

        Type = type;
        Operator = @operator;
        Value = value.Trim();
    }
}

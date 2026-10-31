namespace CVFlow.Application.Exceptions;

// Messages contain fixed validation guidance, never input/provider content.
public sealed class RecruitmentInputException : ArgumentException
{
    public RecruitmentInputException(string message) : base(message) { }
}

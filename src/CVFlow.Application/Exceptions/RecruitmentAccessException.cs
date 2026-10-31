namespace CVFlow.Application.Exceptions;

public enum RecruitmentAccessFailure
{
    Unauthenticated,
    UnsupportedRole,
    ResourceNotFound
}

// No caller-supplied message or protected resource metadata belongs in this failure.
public sealed class RecruitmentAccessException : Exception
{
    public RecruitmentAccessFailure Failure { get; }

    public RecruitmentAccessException(RecruitmentAccessFailure failure)
        : base("Recruitment access denied.")
    {
        if (!Enum.IsDefined(failure)) throw new ArgumentOutOfRangeException(nameof(failure));
        Failure = failure;
    }
}

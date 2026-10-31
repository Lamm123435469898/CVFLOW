namespace CVFlow.Application.Interviews;

// Attempts count actual claims, including a claim interrupted by a crash.
public class InterviewDispatchOptions
{
    public const string SectionName = "InterviewDispatch";
    public int MaxAttempts { get; set; } = 5;
    public TimeSpan LeaseDuration { get; set; } = TimeSpan.FromMinutes(5);
    public TimeSpan PollingInterval { get; set; } = TimeSpan.FromSeconds(5);
    public TimeSpan RecoveryInterval { get; set; } = TimeSpan.FromMinutes(2);
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(10);

    public void Validate()
    {
        if (MaxAttempts is < 1 or > 30 || LeaseDuration <= TimeSpan.Zero ||
            PollingInterval <= TimeSpan.Zero || RecoveryInterval <= TimeSpan.Zero || RetryBaseDelay <= TimeSpan.Zero)
            throw new InvalidOperationException("Invalid InterviewDispatch configuration.");
    }
}

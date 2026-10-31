namespace CVFlow.Infrastructure.Automation;

public class N8nOptions
{
    public const string SectionName = "N8n";

    public bool IsEnabled { get; set; } = false;
    public string? WebhookUrl { get; set; }
    public string? WebhookSecret { get; set; }
    public string? PublicBaseUrl { get; set; }
    public int ReplayWindowSeconds { get; set; } = 300;
    public TimeSpan CleanupInterval { get; set; } = TimeSpan.FromHours(1);
}

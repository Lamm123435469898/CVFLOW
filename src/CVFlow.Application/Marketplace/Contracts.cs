using CVFlow.Domain.Entities;

namespace CVFlow.Application.Marketplace;

public sealed class MarketplaceOptions
{
    public bool Enabled { get; set; }
    public bool EnableSelfChecks { get; set; }
}
public record PublicRequirement(Guid Id, string Category, string Requirement, bool IsHardRequirement,
    string? RuleType, string? RuleOperator, string? RuleValue);
public record PublicJob(Guid Id, string Title, string? Department, string Description, int RequirementVersion,
    int Revision, DateTimeOffset PublishedAt, IReadOnlyList<PublicRequirement> Requirements);
public record PublicJobPage(IReadOnlyList<PublicJob> Items, int Page, bool HasMore);
public record RequirementFeedback(Guid RequirementId, string Requirement, string HardFilter,
    decimal? SimilarityScore, string? Evidence);
public record CvCheckResult(string HardFilter, decimal? OverallScore, IReadOnlyList<RequirementFeedback> Requirements);
public record CvCheckView(Guid Id, Guid JobId, int PublicationRevision, string FileName,
    DateTimeOffset CreatedAt, CvCheckResult Result);
public record CvCheckPage(IReadOnlyList<CvCheckView> Items, int Page, bool HasMore);
public record PrivateCheckRecordsPage(IReadOnlyList<PrivateCvCheck> Items, int Page, bool HasMore);
public record ApplicationView(Guid Id, Guid JobId, Guid ResumeId, DateTimeOffset ConsentedAt);
public record ApplicationPage(IReadOnlyList<ApplicationView> Items, int Page, bool HasMore);
public record RecruiterApplicationView(Guid Id, Guid ResumeId, string ParsingStatus, DateTimeOffset ConsentedAt);
public sealed class MarketplaceException : Exception
{
    public int Status { get; }
    public MarketplaceException(int status, string message) : base(message) => Status = status;
}
public static class ApplicationPolicy
{
    public static void RequireCurrentPublication(PrivateCvCheck check, PublicJob? current)
    {
        if (current == null || current.Id != check.JobId)
            throw new MarketplaceException(409, "Tin tuyển dụng đã đóng hoặc ngừng công khai.");
        if (current.Revision != check.PublicationRevision)
            throw new MarketplaceException(409, "JD đã thay đổi. Hãy kiểm tra CV theo phiên bản mới.");
    }
}
public interface IMarketplaceStore
{
    Task<PublicJobPage> ListAsync(string? query, int page, CancellationToken ct);
    Task<PublicJob?> PublicJobAsync(Guid jobId, CancellationToken ct);
    Task<PublicJob> PublishAsync(Guid jobId, CancellationToken ct);
    Task UnpublishAsync(Guid jobId, CancellationToken ct);
    Task<Guid> CloneAsync(Guid jobId, Guid actorId, CancellationToken ct);
    Task SaveCheckAsync(PrivateCvCheck check, CancellationToken ct);
    Task<PrivateCvCheck?> CheckAsync(Guid id, Guid userId, CancellationToken ct);
    Task<IReadOnlyList<PrivateCvCheck>> ChecksAsync(Guid userId, CancellationToken ct);
    Task<PrivateCheckRecordsPage> ChecksPageAsync(Guid userId, int page, CancellationToken ct);
    Task<ApplicationView> ApplyAsync(PrivateCvCheck check, CancellationToken ct);
    Task<IReadOnlyList<ApplicationView>> ApplicationsAsync(Guid userId, CancellationToken ct);
    Task<ApplicationPage> ApplicationsPageAsync(Guid userId, int page, CancellationToken ct);
    Task<IReadOnlyList<RecruiterApplicationView>> RecruiterApplicationsAsync(Guid jobId, CancellationToken ct);
    Task<bool> RegisterCandidateAsync(User user, CancellationToken ct);
}
public interface IPrivateCvEvaluator
{
    Task<CvCheckResult> EvaluateAsync(string text, PublicJob job, CancellationToken ct);
}

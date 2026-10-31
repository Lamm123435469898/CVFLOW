using System.Net.Mail;
using System.Text.Json;
using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Resumes;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;

namespace CVFlow.Application.Marketplace;

public sealed class MarketplaceService
{
    private readonly IMarketplaceStore store;
    private readonly ICurrentUser actor;
    private readonly IJobAccessAuthorizer access;
    private readonly IFileStorage files;
    private readonly IEnumerable<IResumeTextExtractor> extractors;
    private readonly IPrivateCvEvaluator evaluator;
    private readonly MarketplaceOptions options;
    private readonly AccountActionOptions accountOptions;
    private readonly AccountActionService? accountActions;
    private readonly IAccountActionMail? accountMail;
    public MarketplaceService(IMarketplaceStore store, ICurrentUser actor, IJobAccessAuthorizer access,
        IFileStorage files, IEnumerable<IResumeTextExtractor> extractors, IPrivateCvEvaluator evaluator, MarketplaceOptions options,
        AccountActionOptions? accountOptions = null, AccountActionService? accountActions = null, IAccountActionMail? accountMail = null)
    { this.store = store; this.actor = actor; this.access = access; this.files = files; this.extractors = extractors; this.evaluator = evaluator; this.options = options;
      this.accountOptions = accountOptions ?? new(); this.accountActions = accountActions; this.accountMail = accountMail; }
    public void EnsureEnabled()
    { if (!options.Enabled) throw new MarketplaceException(503, "Marketplace chưa được bật."); }
    public bool EmailVerificationRequired => accountOptions.Enabled;
    private Guid Candidate()
    {
        EnsureEnabled();
        if (!actor.IsAuthenticated) throw new MarketplaceException(401, "Cần đăng nhập.");
        if (!actor.IsInRole("Candidate")) throw new MarketplaceException(403, "Chỉ tài khoản ứng viên được thực hiện.");
        if (actor.UserId == Guid.Empty) throw new MarketplaceException(401, "Danh tính không hợp lệ.");
        return actor.UserId;
    }
    public Task<PublicJobPage> ListAsync(string? query, int page, CancellationToken ct)
    { EnsureEnabled(); var search = query?.Trim(); if (search?.Length > 120) search = search[..120]; return store.ListAsync(search, Math.Clamp(page, 1, 10000), ct); }
    public async Task<PublicJob> GetAsync(Guid id, CancellationToken ct)
    { EnsureEnabled(); return await store.PublicJobAsync(id, ct) ?? throw new MarketplaceException(404, "Không tìm thấy tin tuyển dụng."); }
    public async Task<PublicJob> PublishAsync(Guid id, CancellationToken ct)
    { EnsureEnabled(); await access.RequireJobAccessAsync(id, ct); return await store.PublishAsync(id, ct); }
    public async Task UnpublishAsync(Guid id, CancellationToken ct)
    { EnsureEnabled(); await access.RequireJobAccessAsync(id, ct); await store.UnpublishAsync(id, ct); }
    public async Task<Guid> CloneAsync(Guid id, CancellationToken ct)
    { EnsureEnabled(); var actorId = access.RequireRecruitmentActor(); return await store.CloneAsync(id, actorId, ct); }
    public async Task<IReadOnlyList<RecruiterApplicationView>> RecruiterApplicationsAsync(Guid id, CancellationToken ct)
    { EnsureEnabled(); await access.RequireJobAccessAsync(id, ct); return await store.RecruiterApplicationsAsync(id, ct); }
    public async Task<bool> RegisterAsync(string email, string password, IPasswordHasher hasher, CancellationToken ct)
    {
        EnsureEnabled();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            throw new MarketplaceException(400, "Email và mật khẩu là bắt buộc.");
        if (accountOptions.Enabled)
        {
            accountOptions.TrustedOrigin();
            if (accountActions == null || accountMail?.IsAvailable != true)
                throw new MarketplaceException(503, "Đăng ký đang tạm ngưng; chưa có kênh xác minh email.");
        }
        email = email.Trim().ToLowerInvariant();
        if (email.Length > 255 || !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email ||
            password.Length is < 12 or > 128)
            throw new MarketplaceException(400, "Email hợp lệ và mật khẩu 12–128 ký tự là bắt buộc.");
        var registered = await store.RegisterCandidateAsync(new User { Id = Guid.NewGuid(), Email = email,
            PasswordHash = hasher.HashPassword(password), Role = UserRole.Candidate, IsActive = true,
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow }, ct);
        if (accountOptions.Enabled) await accountActions!.RequestAsync(email, AccountActionPurpose.VerifyEmail, ct);
        return registered;
    }
    public async Task<CvCheckView> CheckAsync(Guid jobId, Stream stream, string fileName, bool providerConsent, CancellationToken ct)
    {
        var userId = Candidate();
        if (!providerConsent) throw new MarketplaceException(400, "Cần đồng ý gửi nội dung CV tới nhà cung cấp AI để phân tích.");
        if (!options.EnableSelfChecks) throw new MarketplaceException(503, "Phân tích CV chưa được bật.");
        var job = await GetAsync(jobId, ct);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromSeconds(60));
        var token = budget.Token;
        using var content = await CvUploadGuard.ReadAsync(stream, fileName, token);
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var extractor = extractors.FirstOrDefault(e => e.Supports(extension))
            ?? throw new MarketplaceException(503, "Chưa cấu hình bộ đọc CV.");
        var text = await extractor.ExtractTextAsync(content, token);
        if (string.IsNullOrWhiteSpace(text) || text.Length > 60000)
            throw new MarketplaceException(400, "CV không có văn bản hoặc vượt 60.000 ký tự.");
        var result = await evaluator.EvaluateAsync(text, job, token);
        content.Position = 0;
        var stored = await files.SaveFileAsync(content, extension, token);
        var check = new PrivateCvCheck { Id = Guid.NewGuid(), UserId = userId, JobId = jobId,
            PublicationRevision = job.Revision, FileName = ResumeFileName.Sanitize(fileName),
            StorageKey = stored.StorageKey, FileHash = stored.FileHash,
            ResultJson = JsonSerializer.Serialize(result), CreatedAt = DateTimeOffset.UtcNow };
        // Do not delete on uncertain persistence outcome: a commit may have succeeded.
        // Retention/reconciliation must compare storage keys against committed records.
        await store.SaveCheckAsync(check, token);
        return View(check);
    }
    public async Task<IReadOnlyList<CvCheckView>> ChecksAsync(CancellationToken ct)
    { var userId = Candidate(); return (await store.ChecksAsync(userId, ct)).Select(View).ToList(); }
    public async Task<CvCheckPage> ChecksPageAsync(int page, CancellationToken ct)
    {
        var userId = Candidate();
        var result = await store.ChecksPageAsync(userId, Math.Clamp(page, 1, 10000), ct);
        return new(result.Items.Select(View).ToList(), result.Page, result.HasMore);
    }
    public async Task<ApplicationView> ApplyAsync(Guid checkId, bool consentToShare, CancellationToken ct)
    {
        var userId = Candidate();
        if (!consentToShare) throw new MarketplaceException(400, "Cần xác nhận chia sẻ CV với nhà tuyển dụng.");
        var check = await store.CheckAsync(checkId, userId, ct)
            ?? throw new MarketplaceException(404, "Không tìm thấy kết quả.");
        return await store.ApplyAsync(check, ct);
    }
    public Task<IReadOnlyList<ApplicationView>> ApplicationsAsync(CancellationToken ct)
    { var userId = Candidate(); return store.ApplicationsAsync(userId, ct); }
    public Task<ApplicationPage> ApplicationsPageAsync(int page, CancellationToken ct)
    { var userId = Candidate(); return store.ApplicationsPageAsync(userId, Math.Clamp(page, 1, 10000), ct); }
    private static CvCheckView View(PrivateCvCheck c) => new(c.Id, c.JobId, c.PublicationRevision, c.FileName,
        c.CreatedAt, JsonSerializer.Deserialize<CvCheckResult>(c.ResultJson)!);
}

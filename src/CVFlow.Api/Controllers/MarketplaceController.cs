using System.ComponentModel.DataAnnotations;
using CVFlow.Application.Auth;
using CVFlow.Application.Marketplace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;

namespace CVFlow.Api.Controllers;

public sealed class MarketplaceErrorFilter : IExceptionFilter
{
    public void OnException(ExceptionContext c)
    {
        if (c.Exception is MarketplaceException e)
        { c.Result = new ObjectResult(new { error = e.Message }) { StatusCode = e.Status }; c.ExceptionHandled = true; }
        else if (c.Exception is CVFlow.Application.AI.Exceptions.AIConfigurationException)
        { c.Result = new ObjectResult(new { error = "Chưa cấu hình dịch vụ phân tích CV." }) { StatusCode = 503 }; c.ExceptionHandled = true; }
        else if (c.Exception is CVFlow.Application.AI.Exceptions.AIRequestBudgetException)
        { c.Result = new ObjectResult(new { error = "Lượt gọi AI tiếp theo bị chặn bởi ngân sách; xử lý chưa hoàn tất. Không tự thử lại." }) { StatusCode = 503 }; c.ExceptionHandled = true; }
        else if (c.Exception is CVFlow.Application.AI.Exceptions.AIEngineException)
        { c.Result = new ObjectResult(new { error = "Nhà cung cấp AI chưa trả về kết quả hợp lệ. Hãy thử lại sau." }) { StatusCode = 502 }; c.ExceptionHandled = true; }
        else if (c.Exception is OperationCanceledException && !c.HttpContext.RequestAborted.IsCancellationRequested)
        { c.Result = new ObjectResult(new { error = "Phân tích vượt thời hạn cho phép." }) { StatusCode = 504 }; c.ExceptionHandled = true; }
        else if (c.Exception is FormatException or System.IO.InvalidDataException)
        { c.Result = new ObjectResult(new { error = "Không đọc được nội dung CV hoặc phản hồi phân tích." }) { StatusCode = 422 }; c.ExceptionHandled = true; }
    }
}
[ApiController]
[Route("api")]
[ServiceFilter(typeof(MarketplaceErrorFilter))]
[EnableRateLimiting("marketplace")]
public sealed class MarketplaceController : ControllerBase
{
    private readonly MarketplaceService service;
    public MarketplaceController(MarketplaceService service) => this.service = service;
    [AllowAnonymous, HttpGet("public/jobs")]
    public Task<PublicJobPage> Jobs([FromQuery] string? q, [FromQuery] int page = 1, CancellationToken ct = default) =>
        service.ListAsync(q, page, ct);
    [AllowAnonymous, HttpGet("public/jobs/{id:guid}")]
    public Task<PublicJob> Job(Guid id, CancellationToken ct) => service.GetAsync(id, ct);
    [AllowAnonymous, HttpPost("auth/register-candidate")]
    [RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> Register(CandidateRegistration request, [FromServices] IPasswordHasher hasher, CancellationToken ct)
    {
        await service.RegisterAsync(request.Email, request.Password, hasher, ct);
        // Uniform response avoids exposing whether an address already exists; never mint a token on registration.
        return Accepted(new { message = service.EmailVerificationRequired
            ? "Yêu cầu đã được tiếp nhận. Tài khoản mới cần xác minh email trước khi đăng nhập. Phản hồi không xác nhận email đã được giao."
            : "Nếu email đủ điều kiện, tài khoản đã được tạo. Hãy đăng nhập." });
    }
    [Authorize(Roles = "Recruiter,Admin"), HttpPost("marketplace/jobs/{id:guid}/publish")]
    public Task<PublicJob> Publish(Guid id, CancellationToken ct) => service.PublishAsync(id, ct);
    [Authorize(Roles = "Recruiter,Admin"), HttpDelete("marketplace/jobs/{id:guid}/publish")]
    public async Task<IActionResult> Unpublish(Guid id, CancellationToken ct)
    { await service.UnpublishAsync(id, ct); return NoContent(); }
    [Authorize(Roles = "Recruiter,Admin"), HttpPost("public/jobs/{id:guid}/clone")]
    public async Task<IActionResult> Clone(Guid id, CancellationToken ct) =>
        Created("/api/jobs", new { id = await service.CloneAsync(id, ct) });
    [Authorize(Roles = "Recruiter,Admin"), HttpGet("marketplace/jobs/{id:guid}/applications")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IReadOnlyList<RecruiterApplicationView>> RecruiterApplications(Guid id, CancellationToken ct) =>
        service.RecruiterApplicationsAsync(id, ct);
    [Authorize(Roles = "Candidate"), HttpPost("candidate/checks")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EnableRateLimiting("cv-check")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<CvCheckView> Check([FromForm] Guid jobId, [FromForm] IFormFile file,
        [FromForm] bool providerConsent, CancellationToken ct)
    {
        using var content = file.OpenReadStream();
        return await service.CheckAsync(jobId, content, file.FileName, providerConsent, ct);
    }
    [Authorize(Roles = "Candidate"), HttpGet("candidate/checks")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IReadOnlyList<CvCheckView>> Checks(CancellationToken ct) => service.ChecksAsync(ct);
    [Authorize(Roles = "Candidate"), HttpGet("candidate/checks/page")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<CvCheckPage> ChecksPage([FromQuery] int page = 1, CancellationToken ct = default) => service.ChecksPageAsync(page, ct);
    [Authorize(Roles = "Candidate"), HttpGet("candidate/applications")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IReadOnlyList<ApplicationView>> Applications(CancellationToken ct) => service.ApplicationsAsync(ct);
    [Authorize(Roles = "Candidate"), HttpGet("candidate/applications/page")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ApplicationPage> ApplicationsPage([FromQuery] int page = 1, CancellationToken ct = default) => service.ApplicationsPageAsync(page, ct);
    [Authorize(Roles = "Candidate"), HttpPost("candidate/checks/{id:guid}/apply")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ApplicationView> Apply(Guid id, ApplicationConsent request, CancellationToken ct) =>
        service.ApplyAsync(id, request.ConsentToShare, ct);
}
public sealed record CandidateRegistration(
    [Required, EmailAddress, MaxLength(255)] string Email,
    [Required, StringLength(128, MinimumLength = 12)] string Password);
public sealed record ApplicationConsent(bool ConsentToShare);

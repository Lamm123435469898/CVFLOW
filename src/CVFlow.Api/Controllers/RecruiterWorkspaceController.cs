using CVFlow.Application.Jobs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CVFlow.Api.Controllers;

[ApiController]
[Authorize(Roles = "Recruiter,Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RecruiterWorkspaceController(RecruiterWorkspaceService workspace) : ControllerBase
{
    [HttpGet("api/jobs")]
    public async Task<IActionResult> Jobs([FromQuery] int page = 1, CancellationToken ct = default) =>
        Ok(await workspace.ListJobsAsync(page, ct));

    [HttpGet("api/jobs/{jobId:guid}/resumes")]
    public async Task<IActionResult> Resumes(Guid jobId, CancellationToken ct) =>
        Ok(await workspace.ResumesAsync(jobId, ct));

    [HttpGet("api/jobs/{jobId:guid}/processing")]
    public async Task<IActionResult> Processing(Guid jobId, CancellationToken ct) =>
        Ok(await workspace.ProcessingAsync(jobId, ct));

    [HttpGet("api/jobs/{jobId:guid}/resumes/page")]
    public async Task<IActionResult> ResumePage(Guid jobId, [FromQuery] int page = 1, CancellationToken ct = default) =>
        Ok(await workspace.ResumePageAsync(jobId, page, ct));

    [HttpGet("api/jobs/{jobId:guid}/screening-runs")]
    public async Task<IActionResult> RunPage(Guid jobId, [FromQuery] int page = 1, CancellationToken ct = default) =>
        Ok(await workspace.RunPageAsync(jobId, page, ct));

    [HttpGet("api/jobs/{jobId:guid}/resumes/{resumeId:guid}/file")]
    public async Task<IActionResult> Download(Guid jobId, Guid resumeId, CancellationToken ct)
    {
        var file = await workspace.DownloadAsync(jobId, resumeId, ct);
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        // Attachment only, no raw storage URLs, token in URL, or public static file mount.
        return File(file.Content, file.ContentType, file.FileName, enableRangeProcessing: false);
    }
}

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Resumes;
using CVFlow.Application.Resumes.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CVFlow.Api.Controllers;

[ApiController]
[Authorize(Roles = "Recruiter,Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ResumesController : ControllerBase
{
    private readonly IUploadResumeService _uploadResumeService;

    public ResumesController(IUploadResumeService uploadResumeService)
    {
        _uploadResumeService = uploadResumeService;
    }

    [HttpPost("api/jobs/{jobId:guid}/resumes")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(55 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 55 * 1024 * 1024)]
    public async Task<IActionResult> Upload(Guid jobId, List<IFormFile> files, CancellationToken cancellationToken)
    {
        if (files == null || files.Count == 0)
        {
            return BadRequest(new { error = "No files uploaded." });
        }

        if (files.Count > UploadResumeService.MaxFiles)
            return BadRequest(new { error = "Upload at most 10 CVs per request." });
        if (files.Any(f => f.Length > CVFlow.Application.Marketplace.CvUploadGuard.MaxBytes))
            return StatusCode(413, new { error = "Each CV must be at most 5 MB." });
        var requests = new List<UploadResumeRequest>();
        List<UploadResumeResult>? results;
        try
        {
            foreach (var file in files)
                requests.Add(new UploadResumeRequest { Content = file.OpenReadStream(), OriginalFileName = file.FileName });
            results = await _uploadResumeService.UploadAsync(jobId, requests, cancellationToken);
        }
        finally
        {
            foreach (var request in requests) request.Content?.Dispose();
        }

        if (results == null)
        {
            return NotFound();
        }

        if (results.All(r => !r.Accepted))
        {
            if (results.Any(r => r.OutcomeUnconfirmed)) return StatusCode(503, results);
            return BadRequest(results);
        }

        return Accepted(results);
    }
}

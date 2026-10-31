using System;
using System.IO;

namespace CVFlow.Application.Resumes.Models;

public class UploadResumeRequest
{
    public Stream Content { get; init; } = default!;
    public string OriginalFileName { get; init; } = default!;
}

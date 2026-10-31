using System;

namespace CVFlow.Application.Resumes.Models;

public class UploadResumeResult
{
    public string OriginalFileName { get; init; } = default!;
    public bool Accepted { get; init; }
    public bool OutcomeUnconfirmed { get; init; }
    public Guid? ResumeId { get; init; }
    public Guid? ProcessingJobId { get; init; }
    public string? ParsingStatus { get; init; }
    public string? Error { get; init; }
}

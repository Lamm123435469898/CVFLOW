using System;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Entities;

public class Resume
{
    public Guid Id { get; init; }
    public Guid JobId { get; private set; }
    public Guid? CandidateId { get; set; }
    public string FileName { get; init; }
    public string StorageKey { get; init; }
    public string FileHash { get; init; }
    public ResumeParsingStatus ParsingStatus { get; set; }
    public string? ParsedText { get; set; }

    public Resume(Guid id, Guid jobId, Guid? candidateId, string fileName, string storageKey, string fileHash)
    {
        if (jobId == Guid.Empty)
            throw new ArgumentException("JobId is required.", nameof(jobId));

        Id = id;
        JobId = jobId;
        CandidateId = candidateId;
        FileName = fileName;
        StorageKey = storageKey;
        FileHash = fileHash;
        ParsingStatus = ResumeParsingStatus.Pending;
    }
}

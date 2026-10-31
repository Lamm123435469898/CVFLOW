namespace CVFlow.Domain.Entities;

// Explicit public projection: internal Job data never becomes public implicitly.
public sealed class JobPublication
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public int Revision { get; set; }
    public bool IsPublic { get; set; }
    public string SnapshotJson { get; set; } = "";
    public DateTimeOffset PublishedAt { get; set; }
}
public sealed class PrivateCvCheck
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid JobId { get; set; }
    public int PublicationRevision { get; set; }
    public string FileName { get; set; } = "";
    public string StorageKey { get; set; } = "";
    public string FileHash { get; set; } = "";
    public string ResultJson { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
public sealed class JobApplication
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid JobId { get; set; }
    public Guid CheckId { get; set; }
    public Guid ResumeId { get; set; }
    public int PublicationRevision { get; set; }
    public DateTimeOffset ConsentedAt { get; set; }
}


namespace CVFlow.Application.Resumes.Models;

public class StoredFileResult
{
    public string StorageKey { get; init; } = default!;
    public string FileHash { get; init; } = default!;
}

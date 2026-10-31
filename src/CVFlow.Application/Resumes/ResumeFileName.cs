using System.Text;

namespace CVFlow.Application.Resumes;

public static class ResumeFileName
{
    public const int MaxLength = 200;

    // A display name only; never a storage key. Preserve a supported suffix so the
    // queued parser and authenticated download still recognize a shortened name.
    public static string Sanitize(string fileName)
    {
        var name = Path.GetFileName(fileName.Replace('\\', '/'));
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (extension is not (".pdf" or ".docx")) extension = "";
        var source = extension.Length == 0 ? name : name[..^extension.Length];
        var stem = new StringBuilder();
        foreach (var rune in source.EnumerateRunes())
        {
            if (Rune.IsControl(rune)) continue;
            if (stem.Length + rune.Utf16SequenceLength > MaxLength - extension.Length) break;
            stem.Append(rune);
        }
        return (string.IsNullOrWhiteSpace(stem.ToString()) ? "resume" : stem.ToString()) + extension;
    }
}

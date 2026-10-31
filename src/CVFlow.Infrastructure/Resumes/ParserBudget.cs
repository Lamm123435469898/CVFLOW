using System.Text;
using CVFlow.Application.Marketplace;

namespace CVFlow.Infrastructure.Resumes;

// Defense in depth after library decoding. NOT an OS/process sandbox.
internal sealed class ParserBudget
{
    internal const int MaxText = 60000, MaxNodes = 50000, MaxDepth = 128, MaxWordsPerPage = 20000;
    private int nodes;
    internal static async Task<MemoryStream> ReadInputAsync(Stream input, string extension, CancellationToken ct)
    {
        try { return await CvUploadGuard.ReadAsync(input, "resume" + extension, ct); }
        catch (MarketplaceException)
        { throw new InvalidDataException("Resume container is invalid or exceeds the supported input budget."); }
    }
    public void Visit(int depth)
    {
        if (depth > MaxDepth || ++nodes > MaxNodes) throw new InvalidDataException("Document traversal budget exceeded.");
    }
    public static void Append(StringBuilder text, string value)
    {
        if (value.Length > MaxText || text.Length > MaxText + 4 - value.Length)
            throw new InvalidDataException("Document text budget exceeded.");
        text.Append(value);
    }
    public static string Finish(StringBuilder text)
    {
        var result = text.ToString().Trim();
        if (result.Length > MaxText) throw new InvalidDataException("Document text budget exceeded.");
        return result;
    }
}

using System.Buffers;
using System.Text;
using System.Text.Json;
using CVFlow.Application.AI.Exceptions;

namespace CVFlow.Infrastructure.AI;

// Byte and observation bounds apply before JSON parsing; no provider body/inner exception
// is placed in an error. These are process-local safeguards, not network/process isolation.
internal static class GeminiResponseReader
{
    internal const int GenerationLimit = 1024 * 1024;
    internal const int EmbeddingLimit = 128 * 1024;
    internal static async Task<string> ReadAsync(HttpContent content, int limit, CancellationToken ct)
    {
        if (content.Headers.ContentLength > limit) throw TooLarge();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromSeconds(30));
        var buffer = ArrayPool<byte>.Shared.Rent(8192);
        try
        {
            using var output = new MemoryStream();
            await using var stream = await content.ReadAsStreamAsync(budget.Token);
            while (true)
            {
                var remaining = limit - (int)output.Length;
                var count = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, remaining + 1)), budget.Token);
                if (count == 0) break;
                if (count > remaining) throw TooLarge();
                output.Write(buffer, 0, count);
            }
            return Encoding.UTF8.GetString(output.GetBuffer(), 0, (int)output.Length);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new AIEngineException("Gemini response body timed out.", isTransient: true); }
        catch (HttpRequestException)
        { throw new AIEngineException("Failed to read Gemini response.", isTransient: true); }
        catch (IOException)
        { throw new AIEngineException("Failed to read Gemini response.", isTransient: true); }
        finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
    }

    internal static JsonDocument Parse(string text)
    {
        try { return JsonDocument.Parse(text); }
        catch (JsonException) { throw new FormatException("Gemini returned malformed JSON."); }
    }
    internal static T? Deserialize<T>(string text, JsonSerializerOptions options)
    {
        try { return JsonSerializer.Deserialize<T>(text, options); }
        catch (JsonException) { throw new FormatException("Gemini returned malformed structured output."); }
    }
    private static AIEngineException TooLarge() => new("Gemini response exceeded the local byte limit.", isTransient: false);
}

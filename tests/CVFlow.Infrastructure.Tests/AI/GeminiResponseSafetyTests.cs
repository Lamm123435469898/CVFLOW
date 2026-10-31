using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using CVFlow.Application.AI.Exceptions;
using CVFlow.Application.Copilot.Models;
using CVFlow.Infrastructure.AI;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace CVFlow.Infrastructure.Tests.AI;

public class GeminiResponseSafetyTests
{
    private const string Marker = "SYNTHETIC_PRIVATE_PROVIDER_CONTENT";
    private static IConfiguration Config(string model = "synthetic-model") => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["Gemini:ApiKey"] = "synthetic-key", ["Gemini:Model"] = model }).Build();
    private static async Task Invoke(int operation, HttpClient client, CancellationToken ct, string model = "synthetic-model")
    {
        if (operation == 3) { await new GeminiEmbeddingService(client, Config()).GenerateEmbeddingAsync("synthetic text", ct); return; }
        var ai = new GeminiAIService(client, Config(model));
        if (operation == 0) await ai.ExtractJobRequirementsAsync("synthetic JD", ct);
        else if (operation == 1) await ai.ExtractCandidateProfileAsync("synthetic CV", ct);
        else await ai.GenerateCopilotResponseAsync(new CopilotPromptContext(Guid.NewGuid(), Guid.NewGuid(), 1,
            new CopilotCandidateContext(Guid.NewGuid(), "Synthetic", "Synthetic CV"), new List<CopilotRequirementContext>()), "synthetic question", ct);
    }
    private static void Sanitized(Exception error)
    { Assert.Null(error.InnerException); Assert.DoesNotContain(Marker, error.ToString()); Assert.DoesNotContain("synthetic-key", error.ToString()); }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    public async Task RateLimit_DoesNotReadErrorBody_AndDisposesResponse(int operation)
    {
        var stream = new ProbeStream(2 * 1024 * 1024); var content = new ProbeContent(stream);
        using var client = new HttpClient(new Handler(() => new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Content = content }));
        var error = await Assert.ThrowsAsync<AIEngineException>(() => Invoke(operation, client, CancellationToken.None));
        Assert.True(error.IsTransient); Sanitized(error); Assert.Equal(0, stream.ReadBytes); Assert.True(content.Disposed);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    public async Task ChunkedOversize_StopsAtByteLimitPlusOne_AndDisposes(int operation)
    {
        var limit = operation == 3 ? 128 * 1024 : 1024 * 1024;
        var stream = new ProbeStream(limit + 8192); var content = new ProbeContent(stream);
        using var client = new HttpClient(new Handler(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = content }));
        var error = await Assert.ThrowsAsync<AIEngineException>(() => Invoke(operation, client, CancellationToken.None));
        Assert.False(error.IsTransient); Sanitized(error); Assert.Equal(limit + 1, stream.ReadBytes);
        Assert.True(content.Disposed); Assert.True(stream.Disposed);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    public async Task BodyIoFailure_IsSanitizedAndRetryable(int operation)
    {
        var content = new ProbeContent(new ProbeStream(100, failRead: true));
        using var client = new HttpClient(new Handler(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = content }));
        var error = await Assert.ThrowsAsync<AIEngineException>(() => Invoke(operation, client, CancellationToken.None));
        Assert.True(error.IsTransient); Sanitized(error); Assert.True(content.Disposed);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    public async Task CallerCancellationDuringBodyRead_IsNotConvertedToProviderFailure(int operation)
    {
        using var cancellation = new CancellationTokenSource();
        var stream = new ProbeStream(100, blockRead: true); var content = new ProbeContent(stream);
        using var client = new HttpClient(new Handler(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = content }));
        var operationTask = Invoke(operation, client, cancellation.Token);
        await stream.ReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(2)); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operationTask);
        Assert.True(content.Disposed); Assert.True(stream.Disposed);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public async Task ModelPathOrQuery_IsRejectedBeforeHttp(int operation)
    {
        var handler = new Handler(() => throw new InvalidOperationException("HTTP must not start"));
        using var client = new HttpClient(handler);
        var error = await Assert.ThrowsAsync<AIConfigurationException>(() => Invoke(operation, client, CancellationToken.None, "synthetic-model?key=" + Marker));
        Sanitized(error); Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData("zero")]
    [InlineData("overflow")]
    [InlineData("string")]
    public async Task Embedding_InvalidComponentsAreRejected(string kind)
    {
        var values = Enumerable.Repeat("0", 768).ToArray();
        if (kind == "overflow") values[0] = "1e100";
        if (kind == "string") values[0] = JsonSerializer.Serialize(Marker);
        using var client = new HttpClient(new Handler(() => new HttpResponseMessage(HttpStatusCode.OK)
        { Content = new StringContent("{\"embedding\":{\"values\":[" + string.Join(',', values) + "]}}") }));
        Sanitized(await Assert.ThrowsAsync<FormatException>(() => Invoke(3, client, CancellationToken.None)));
    }

    [Fact]
    public async Task EmbeddingTransportException_DropsSensitiveInnerDetails()
    {
        using var client = new HttpClient(new Handler(() => throw new HttpRequestException(Marker)));
        var error = await Assert.ThrowsAsync<AIEngineException>(() => Invoke(3, client, CancellationToken.None));
        Assert.True(error.IsTransient); Sanitized(error);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    public async Task MalformedEnvelope_DoesNotExposeArbitraryJsonPropertyPaths(int operation)
    {
        using var client = new HttpClient(new Handler(() => new HttpResponseMessage(HttpStatusCode.OK)
        { Content = new StringContent("{\"" + Marker + "\":[}") }));
        Sanitized(await Assert.ThrowsAsync<FormatException>(() => Invoke(operation, client, CancellationToken.None)));
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public async Task MalformedStructuredText_DoesNotExposeArbitraryJsonPropertyPaths(int operation)
    {
        var envelope = JsonSerializer.Serialize(new { candidates = new[] { new { content = new { parts = new[] { new { text = "{\"" + Marker + "\":[}" } } } } } });
        using var client = new HttpClient(new Handler(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(envelope) }));
        Sanitized(await Assert.ThrowsAsync<FormatException>(() => Invoke(operation, client, CancellationToken.None)));
    }

    [Fact]
    public async Task RealBodyReadDeadline_CancelsUnresponsiveStreamWithoutCallerCancellation()
    {
        var stream = new ProbeStream(100, blockRead: true); var content = new ProbeContent(stream);
        using var client = new HttpClient(new Handler(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = content }));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var error = await Assert.ThrowsAsync<AIEngineException>(() => Invoke(3, client, CancellationToken.None));
        Assert.True(error.IsTransient); Assert.InRange(watch.Elapsed.TotalSeconds, 25, 40); Sanitized(error);
        Assert.True(content.Disposed); Assert.True(stream.Disposed);
    }

    private sealed class Handler(Func<HttpResponseMessage> response) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        { Calls++; return Task.FromResult(response()); }
    }
    private sealed class ProbeContent(ProbeStream stream) : HttpContent
    {
        public bool Disposed;
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
        protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(stream);
        protected override Task SerializeToStreamAsync(Stream destination, TransportContext? context) =>
            throw new InvalidOperationException("Response was buffered before the bounded reader");
        protected override void Dispose(bool disposing) { Disposed = true; stream.Dispose(); base.Dispose(disposing); }
    }
    private sealed class ProbeStream(int length, bool failRead = false, bool blockRead = false) : Stream
    {
        public int ReadBytes; public bool Disposed;
        public TaskCompletionSource ReadStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => ReadBytes; set => throw new NotSupportedException(); }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            ReadStarted.TrySetResult();
            if (failRead) throw new IOException(Marker);
            if (blockRead) await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            var count = Math.Min(buffer.Length, length - ReadBytes); buffer.Span[..count].Fill((byte)'x'); ReadBytes += count; return count;
        }
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
        public override int Read(byte[] buffer, int offset, int count) => throw new InvalidOperationException("Synchronous unbounded read");
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

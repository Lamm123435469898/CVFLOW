using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Infrastructure.Storage;
using Microsoft.Extensions.Options;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Storage;

public class LocalFileStorageTests : IDisposable
{
    private readonly string _tempDirectory;
    private readonly LocalFileStorage _storage;

    public LocalFileStorageTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var options = Options.Create(new StorageSettings { RootPath = _tempDirectory });
        _storage = new LocalFileStorage(options);
    }

    [Fact]
    public async Task SaveFileAsync_GeneratesOpaqueKeyAndCalculatesHash()
    {
        // Arrange
        var content = "This is a test CV.";
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
        
        using var sha256 = SHA256.Create();
        var expectedHash = Convert.ToHexString(sha256.ComputeHash(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();

        // Act
        var result = await _storage.SaveFileAsync(stream, ".pdf", CancellationToken.None);

        // Assert
        Assert.NotNull(result);
        Assert.EndsWith(".pdf", result.StorageKey);
        Assert.DoesNotContain("test", result.StorageKey);
        Assert.Equal(expectedHash, result.FileHash);
        
        Assert.True(File.Exists(Path.Combine(_tempDirectory, result.StorageKey)));
    }

    [Fact]
    public async Task DeleteFileAsync_DeletesExistingFile()
    {
        // Arrange
        var stream = new MemoryStream(Encoding.UTF8.GetBytes("test"));
        var result = await _storage.SaveFileAsync(stream, ".pdf", CancellationToken.None);
        var path = Path.Combine(_tempDirectory, result.StorageKey);

        // Act
        await _storage.DeleteFileAsync(result.StorageKey, CancellationToken.None);

        // Assert
        Assert.False(File.Exists(path));
    }

    private sealed class InterruptedCvStream : MemoryStream
    {
        public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            await destination.WriteAsync(new byte[] { 1, 2, 3 }, cancellationToken);
            throw new IOException("Synthetic interrupted upload.");
        }
    }

    [Fact]
    public async Task SaveFileAsync_InterruptedCopy_DeletesOnlyItsPartialFile()
    {
        var untouched = Path.Combine(_tempDirectory, "unrelated.txt");
        await File.WriteAllTextAsync(untouched, "synthetic sentinel");
        using var source = new InterruptedCvStream();
        await Assert.ThrowsAsync<IOException>(() => _storage.SaveFileAsync(source, ".pdf", CancellationToken.None));
        Assert.Equal(new[] { untouched }, Directory.GetFiles(_tempDirectory));
        Assert.Equal("synthetic sentinel", await File.ReadAllTextAsync(untouched));
    }

    [Fact]
    public async Task SaveFileAsync_CanceledBeforeCopy_LeavesNoPartialFile()
    {
        using var source = new MemoryStream(new byte[1024]);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _storage.SaveFileAsync(source, ".pdf", canceled.Token));
        Assert.Empty(Directory.GetFiles(_tempDirectory));
    }

    private sealed class CancelAfterCompletedCopy(Action cancel) : MemoryStream
    {
        public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken ct)
        {
            await destination.WriteAsync("SYNTHETIC_COMPLETED_COPY"u8.ToArray(), CancellationToken.None);
            cancel(); // Models cancellation racing a successfully completed final write.
        }
    }
    [Fact]
    public async Task SaveFileAsync_CanceledAfterCompletedCopy_DoesNotReturnSuccessOrRetainOwnedFile()
    {
        var untouched = Path.Combine(_tempDirectory, "unrelated.txt");
        await File.WriteAllTextAsync(untouched, "SYNTHETIC_UNRELATED");
        using var canceled = new CancellationTokenSource();
        using var source = new CancelAfterCompletedCopy(canceled.Cancel);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _storage.SaveFileAsync(source, ".pdf", canceled.Token));
        Assert.Equal(new[] { untouched }, Directory.GetFiles(_tempDirectory));
        Assert.Equal("SYNTHETIC_UNRELATED", await File.ReadAllTextAsync(untouched));
    }

    [Fact]
    public async Task OpenReadAsync_PreCanceled_DoesNotReturnAnOpenStream()
    {
        using var source = new MemoryStream(Encoding.UTF8.GetBytes("synthetic sentinel"));
        var saved = await _storage.SaveFileAsync(source, ".pdf", CancellationToken.None);
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        Stream? opened = null;
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                opened = await _storage.OpenReadAsync(saved.StorageKey, cancellation.Token));
        }
        finally { if (opened != null) await opened.DisposeAsync(); }
        Assert.True(File.Exists(Path.Combine(_tempDirectory, saved.StorageKey)));
    }

    [Fact]
    public async Task DeleteFileAsync_PreCanceled_PreservesOwnedFile()
    {
        using var source = new MemoryStream(Encoding.UTF8.GetBytes("synthetic sentinel"));
        var saved = await _storage.SaveFileAsync(source, ".pdf", CancellationToken.None);
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _storage.DeleteFileAsync(saved.StorageKey, cancellation.Token));
        Assert.Equal("synthetic sentinel", await File.ReadAllTextAsync(Path.Combine(_tempDirectory, saved.StorageKey)));
    }

    private class NonSeekableStream : MemoryStream
    {
        public NonSeekableStream(byte[] buffer) : base(buffer) {}
        public override bool CanSeek => false;
        public override long Position
        {
            get => base.Position;
            set => throw new NotSupportedException("Stream is not seekable");
        }
    }

    [Fact]
    public async Task SaveFileAsync_NonSeekableStream_ComputesHashCorrectlyAndSavesAllBytes()
    {
        var contentBytes = Encoding.UTF8.GetBytes("NonSeekable Stream Data");
        var stream = new NonSeekableStream(contentBytes);
        
        using var sha256 = SHA256.Create();
        var expectedHash = Convert.ToHexString(sha256.ComputeHash(contentBytes)).ToLowerInvariant();

        var result = await _storage.SaveFileAsync(stream, ".docx", CancellationToken.None);

        Assert.Equal(expectedHash, result.FileHash);
        
        var savedBytes = await File.ReadAllBytesAsync(Path.Combine(_tempDirectory, result.StorageKey));
        Assert.Equal(contentBytes, savedBytes);
    }

    [Fact]
    public async Task DeleteFileAsync_TraversalAttempt_ThrowsException()
    {
        var traversalKey = "../../../../Windows/System32/cmd.exe";
        
        Func<Task> act = async () => await _storage.DeleteFileAsync(traversalKey, CancellationToken.None);
        
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(act);
        Assert.Contains("traversal", ex.Message.ToLowerInvariant());
    }

    [Theory]
    [InlineData("synthetic.pdf:alternate")]
    [InlineData("nested/synthetic.pdf")]
    [InlineData("nested\\synthetic.pdf")]
    [InlineData("synthetic.pdf.")]
    [InlineData("CON")]
    [InlineData("LPT1.pdf")]
    public async Task NonOpaquePathLikeKeys_AreRejectedBeforeReadOrDelete(string key)
    {
        var sentinel = Path.Combine(_tempDirectory, "synthetic-sentinel.txt");
        await File.WriteAllTextAsync(sentinel, "SYNTHETIC_STORAGE_SENTINEL");
        await Assert.ThrowsAsync<InvalidOperationException>(() => _storage.OpenReadAsync(key, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _storage.DeleteFileAsync(key, default));
        Assert.Equal("SYNTHETIC_STORAGE_SENTINEL", await File.ReadAllTextAsync(sentinel));
    }

    [Theory]
    [InlineData(".pdf:alternate")]
    [InlineData("../pdf")]
    [InlineData(".docx/other")]
    [InlineData("..\\pdf")]
    [InlineData(".pdf ")]
    public async Task PathLikeExtensions_AreRejectedWithoutCreatingFiles(string extension)
    {
        using var source = new MemoryStream("SYNTHETIC_STORAGE_SENTINEL"u8.ToArray());
        await Assert.ThrowsAsync<InvalidOperationException>(() => _storage.SaveFileAsync(source, extension, default));
        Assert.Empty(Directory.GetFiles(_tempDirectory));
    }

    [Theory]
    [InlineData("PDF")]
    [InlineData(".DOCX")]
    public async Task OrdinaryExtensionNormalization_RoundTripsOwnedFile(string extension)
    {
        using var source = new MemoryStream("SYNTHETIC_STORAGE_SENTINEL"u8.ToArray());
        var result = await _storage.SaveFileAsync(source, extension, default);
        await using (var opened = await _storage.OpenReadAsync(result.StorageKey, default))
        using (var reader = new StreamReader(opened))
            Assert.Equal("SYNTHETIC_STORAGE_SENTINEL", await reader.ReadToEndAsync());
        await _storage.DeleteFileAsync(result.StorageKey, default);
        Assert.Empty(Directory.GetFiles(_tempDirectory));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
        {
            try
            {
                Directory.Delete(_tempDirectory, true);
            }
            catch (UnauthorizedAccessException)
            {
                // Ignore if locked by external processes (e.g., Windows Defender)
            }
            catch (IOException)
            {
                // Ignore if locked
            }
        }
    }
}

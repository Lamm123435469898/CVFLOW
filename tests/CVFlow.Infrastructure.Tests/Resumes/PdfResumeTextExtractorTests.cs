using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Infrastructure.Resumes;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Resumes;

public class PdfResumeTextExtractorTests
{
    private readonly PdfResumeTextExtractor _extractor;

    public PdfResumeTextExtractorTests()
    {
        _extractor = new PdfResumeTextExtractor();
    }

    [Fact]
    public async Task ExtractTextAsync_CorruptPdf_ThrowsException()
    {
        // Arrange
        using var stream = new MemoryStream();
        var writer = new StreamWriter(stream);
        await writer.WriteAsync("Not a PDF file");
        await writer.FlushAsync();
        stream.Position = 0;

        // Act & Assert
        await Assert.ThrowsAnyAsync<Exception>(() => _extractor.ExtractTextAsync(stream, CancellationToken.None));
    }
}

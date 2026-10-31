using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Infrastructure.Resumes;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Resumes;

public class DocxResumeTextExtractorTests
{
    private readonly DocxResumeTextExtractor _extractor;

    public DocxResumeTextExtractorTests()
    {
        _extractor = new DocxResumeTextExtractor();
    }

    [Fact]
    public async Task ExtractTextAsync_ValidDocx_ExtractsText()
    {
        // Arrange
        using var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var mainPart = doc.AddMainDocumentPart();
            mainPart.Document = new Document();
            var body = mainPart.Document.AppendChild(new Body());
            
            var paragraph = body.AppendChild(new Paragraph());
            var run = paragraph.AppendChild(new Run());
            run.AppendChild(new Text("John Doe Resume"));
            
            var table = body.AppendChild(new Table());
            var tr = table.AppendChild(new TableRow());
            var tc = tr.AppendChild(new TableCell());
            tc.AppendChild(new Paragraph(new Run(new Text("Software Engineer"))));
            
            doc.Save();
        }

        stream.Position = 0;

        // Act
        var text = await _extractor.ExtractTextAsync(stream, CancellationToken.None);

        // Assert
        Assert.Contains("John Doe Resume", text);
        Assert.Contains("Software Engineer", text); // table cell extraction supported
    }

    [Fact]
    public async Task ExtractTextAsync_CorruptDocx_ThrowsException()
    {
        // Arrange
        using var stream = new MemoryStream();
        var writer = new StreamWriter(stream);
        await writer.WriteAsync("This is not a zip file");
        await writer.FlushAsync();
        stream.Position = 0;

        // Act & Assert
        await Assert.ThrowsAnyAsync<Exception>(() => _extractor.ExtractTextAsync(stream, CancellationToken.None));
    }

    [Fact]
    public async Task ExtractTextAsync_EmptyDocx_ReturnsEmptyOrThrows()
    {
        // Arrange
        using var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var mainPart = doc.AddMainDocumentPart();
            mainPart.Document = new Document(new Body());
            doc.Save();
        }

        stream.Position = 0;

        // Act
        var text = await _extractor.ExtractTextAsync(stream, CancellationToken.None);

        // Assert
        Assert.True(string.IsNullOrWhiteSpace(text));
    }
}

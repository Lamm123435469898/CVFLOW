using CVFlow.Infrastructure.Resumes;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Resumes;

public sealed class ParserBudgetTests
{
    private static MemoryStream Docx(Body body)
    {
        var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document, true))
        { doc.AddMainDocumentPart().Document = new Document(body); }
        stream.Position = 0; return stream;
    }
    [Fact]
    public async Task ExactTextBoundary_IsPreservedWithoutTruncation()
    {
        var text = new string('x', 60000);
        using var file = Docx(new Body(new Paragraph(new Run(new Text(text)))));
        Assert.Equal(text, await new DocxResumeTextExtractor().ExtractTextAsync(file, default));
    }
    [Fact]
    public async Task OversizedSingleText_IsRejected_NotTruncated()
    {
        using var file = Docx(new Body(new Paragraph(new Run(new Text(new string('x', 60001))))));
        await Assert.ThrowsAsync<InvalidDataException>(() => new DocxResumeTextExtractor().ExtractTextAsync(file, default));
    }
    [Fact]
    public async Task AggregateOverflowAcrossRuns_IsRejected()
    {
        var paragraph = new Paragraph();
        for (var i = 0; i < 7; i++) paragraph.Append(new Run(new Text(new string('x', 10000))));
        using var file = Docx(new Body(paragraph));
        await Assert.ThrowsAsync<InvalidDataException>(() => new DocxResumeTextExtractor().ExtractTextAsync(file, default));
    }
    [Fact]
    public async Task DeepNesting_DeniesBeforeUnboundedTraversal()
    {
        var body = new Body(); OpenXmlCompositeElement node = body;
        for (var i = 0; i < 140; i++) { var child = new CustomXmlBlock(); node.Append(child); node = child; }
        node.Append(new Paragraph(new Run(new Text("synthetic"))));
        using var file = Docx(body);
        await Assert.ThrowsAsync<InvalidDataException>(() => new DocxResumeTextExtractor().ExtractTextAsync(file, default));
    }
    [Fact]
    public async Task ManyEmptyNodes_AreBoundedEvenWithoutText()
    {
        var body = new Body(); for (var i = 0; i < 50001; i++) body.Append(new Paragraph());
        using var file = Docx(body);
        await Assert.ThrowsAsync<InvalidDataException>(() => new DocxResumeTextExtractor().ExtractTextAsync(file, default));
    }
    [Fact]
    public async Task SparseTable_ColumnOrderIsPreserved()
    {
        var table = new Table(
            new TableRow(new TableCell(new Paragraph(new Run(new Text("A")))), new TableCell(new Paragraph(new Run(new Text("B"))))),
            new TableRow(new TableCell(new Paragraph(new Run(new Text("C"))))));
        using var file = Docx(new Body(table));
        var text = await new DocxResumeTextExtractor().ExtractTextAsync(file, default);
        Assert.True(text.IndexOf('A') < text.IndexOf('C') && text.IndexOf('C') < text.IndexOf('B'));
    }
    [Fact]
    public async Task PdfAggregateTextAcrossPages_IsRejectedWithoutTruncation()
    {
        var builder = new UglyToad.PdfPig.Writer.PdfDocumentBuilder();
        var font = builder.AddStandard14Font(UglyToad.PdfPig.Fonts.Standard14Fonts.Standard14Font.Helvetica);
        for (var i = 0; i < 2; i++)
            builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4).AddText(new string('x', 31000), 12,
                new UglyToad.PdfPig.Core.PdfPoint(50, 700), font);
        using var file = new MemoryStream(builder.Build());
        await Assert.ThrowsAsync<InvalidDataException>(() => new PdfResumeTextExtractor().ExtractTextAsync(file, default));
    }
}

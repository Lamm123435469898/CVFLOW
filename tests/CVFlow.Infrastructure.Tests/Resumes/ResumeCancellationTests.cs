using CVFlow.Application.Resumes;
using CVFlow.Infrastructure.Resumes;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Resumes;

public class ResumeCancellationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreCancelled_DoesNotTouchStream(bool pdf)
    {
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        using var stream = new ReadProbeStream(Array.Empty<byte>(), () => throw new InvalidOperationException("Stream must not be read"));
        IResumeTextExtractor extractor = pdf ? new PdfResumeTextExtractor() : new DocxResumeTextExtractor();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => extractor.ExtractTextAsync(stream, cancellation.Token));
        Assert.Equal(0, stream.Reads);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationDuringDocumentOpen_DoesNotReturnSuccessfulText(bool pdf)
    {
        using var cancellation = new CancellationTokenSource();
        using var stream = new ReadProbeStream(pdf ? Pdf() : Docx(), cancellation.Cancel);
        IResumeTextExtractor extractor = pdf ? new PdfResumeTextExtractor() : new DocxResumeTextExtractor();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => extractor.ExtractTextAsync(stream, cancellation.Token));
        Assert.True(stream.Reads > 0); Assert.True(cancellation.IsCancellationRequested);
    }

    private static byte[] Pdf()
    {
        var builder = new PdfDocumentBuilder(); var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4).AddText("Synthetic cancellation fixture", 12, new PdfPoint(50, 700), font);
        return builder.Build();
    }
    private static byte[] Docx()
    {
        using var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document, true))
        { var part = doc.AddMainDocumentPart(); part.Document = new Document(new Body(new Paragraph(new Run(new Text("Synthetic cancellation fixture"))))); }
        return stream.ToArray();
    }
    private sealed class ReadProbeStream(byte[] bytes, Action onRead) : MemoryStream(bytes)
    {
        public int Reads;
        private void Probe() { Reads++; onRead(); }
        public override int Read(byte[] buffer, int offset, int count) { Probe(); return base.Read(buffer, offset, count); }
        public override int Read(Span<byte> buffer) { Probe(); return base.Read(buffer); }
        public override int ReadByte() { Probe(); return base.ReadByte(); }
    }
}

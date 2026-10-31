using System.IO.Compression;
using CVFlow.Application.Marketplace;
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

public sealed class ResumeInputBoundaryTests
{
    private static byte[] Docx()
    {
        using var file = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(file, WordprocessingDocumentType.Document, true))
            doc.AddMainDocumentPart().Document = new Document(new Body(new Paragraph(new Run(new Text("SYNTHETIC_BOUNDARY")))));
        return file.ToArray();
    }
    private static byte[] Pdf()
    {
        var doc = new PdfDocumentBuilder(); var font = doc.AddStandard14Font(Standard14Font.Helvetica);
        doc.AddPage(UglyToad.PdfPig.Content.PageSize.A4).AddText("SYNTHETIC_BOUNDARY", 12, new PdfPoint(50, 700), font);
        return doc.Build();
    }
    [Fact]
    public async Task DirectDocxEntryPoint_RejectsOversizedLegacyContainerBeforeDecode()
    {
        using var input = new MemoryStream(); input.Write(Docx());
        using (var zip = new ZipArchive(input, ZipArchiveMode.Update, leaveOpen: true))
        {
            using var payload = zip.CreateEntry("word/media/synthetic.bin", CompressionLevel.NoCompression).Open();
            var block = new byte[8192];
            for (var written = 0; written <= CvUploadGuard.MaxBytes; written += block.Length) payload.Write(block);
        }
        Assert.True(input.Length > CvUploadGuard.MaxBytes); input.Position = 0;
        await Assert.ThrowsAsync<InvalidDataException>(() => new DocxResumeTextExtractor().ExtractTextAsync(input, default));
        Assert.True(input.CanRead);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NonSeekableValidInput_IsSupportedWithoutTakingStreamOwnership(bool pdf)
    {
        using var input = new NonSeekable(pdf ? Pdf() : Docx());
        IResumeTextExtractor extractor = pdf ? new PdfResumeTextExtractor() : new DocxResumeTextExtractor();
        var text = await extractor.ExtractTextAsync(input, default);
        Assert.Contains("SYNTHETIC_BOUNDARY", text); Assert.True(input.CanRead);
    }
    [Fact]
    public async Task DirectPdfEntryPoint_RejectsWrongSignatureWithSanitizedFailure()
    {
        using var input = new MemoryStream(Docx());
        var error = await Assert.ThrowsAsync<InvalidDataException>(() => new PdfResumeTextExtractor().ExtractTextAsync(input, default));
        Assert.DoesNotContain("SYNTHETIC_BOUNDARY", error.Message); Assert.True(input.CanRead);
    }
    [Theory]
    [InlineData("dtd")]
    [InlineData("depth")]
    [InlineData("nodes")]
    [InlineData("malformed")]
    public async Task XmlParts_AreBoundedBeforeOpenXmlDomEvenOutsideMainDocument(string kind)
    {
        var xml = kind switch
        {
            "dtd" => "<!DOCTYPE x [<!ENTITY fixture 'SYNTHETIC_ONLY'>]><x>&fixture;</x>",
            "depth" => string.Concat(Enumerable.Repeat("<x>", 140)) + string.Concat(Enumerable.Repeat("</x>", 140)),
            "nodes" => "<x>" + string.Concat(Enumerable.Repeat("<n/>", 50001)) + "</x>",
            _ => "<x>SYNTHETIC_ONLY"
        };
        using var input = new MemoryStream(); input.Write(Docx());
        using (var zip = new ZipArchive(input, ZipArchiveMode.Update, leaveOpen: true))
        {
            using var part = zip.CreateEntry("custom/synthetic.xml").Open();
            part.Write(System.Text.Encoding.UTF8.GetBytes(xml));
        }
        input.Position = 0;
        var error = await Assert.ThrowsAsync<InvalidDataException>(() => new DocxResumeTextExtractor().ExtractTextAsync(input, default));
        Assert.DoesNotContain("SYNTHETIC_ONLY", error.Message); Assert.True(input.CanRead);
    }
    private sealed class NonSeekable(byte[] bytes) : Stream
    {
        private readonly MemoryStream inner = new(bytes);
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) => inner.ReadAsync(buffer, ct);
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
    }
}

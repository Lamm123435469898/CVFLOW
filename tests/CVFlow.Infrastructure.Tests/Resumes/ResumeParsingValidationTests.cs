using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Infrastructure.Resumes;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Writer;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using Xunit;
using Xunit.Abstractions;

namespace CVFlow.Infrastructure.Tests.Resumes;

public class ResumeParsingValidationTests
{
    private readonly ITestOutputHelper _output;
    private readonly PdfResumeTextExtractor _pdfExtractor;
    private readonly DocxResumeTextExtractor _docxExtractor;

    public ResumeParsingValidationTests(ITestOutputHelper output)
    {
        _output = output;
        _pdfExtractor = new PdfResumeTextExtractor();
        _docxExtractor = new DocxResumeTextExtractor();
    }

    [Fact]
    public async Task FixtureA_OneColumnPdf_Validation()
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);

        page.AddText("ONECOL_1", 12, new PdfPoint(50, 750), font);
        page.AddText("ONECOL_2", 12, new PdfPoint(50, 700), font);
        page.AddText("ONECOL_3", 12, new PdfPoint(50, 650), font);
        page.AddText("ONECOL_4", 12, new PdfPoint(50, 600), font);

        var bytes = builder.Build();
        using var stream = new MemoryStream(bytes);

        var parsedText = await _pdfExtractor.ExtractTextAsync(stream, CancellationToken.None);

        _output.WriteLine("=== FIXTURE A: ONE COLUMN PDF ===");
        _output.WriteLine(parsedText);

        Assert.Contains("ONECOL_1", parsedText);
        Assert.Contains("ONECOL_2", parsedText);
        Assert.Contains("ONECOL_3", parsedText);
        Assert.Contains("ONECOL_4", parsedText);
    }

    [Fact]
    public async Task FixtureB_TwoColumnPdf_Validation()
    {
        // Case B1: Stream written column by column
        var builder1 = new PdfDocumentBuilder();
        var page1 = builder1.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
        var font1 = builder1.AddStandard14Font(Standard14Font.Helvetica);

        // Left Column (Experience)
        page1.AddText("LEFT_EXP_1", 12, new PdfPoint(50, 750), font1);
        page1.AddText("LEFT_EXP_2", 12, new PdfPoint(50, 700), font1);
        page1.AddText("LEFT_EXP_3", 12, new PdfPoint(50, 650), font1);
        page1.AddText("LEFT_EXP_4", 12, new PdfPoint(50, 600), font1);

        // Right Column (Skills)
        page1.AddText("RIGHT_SKILL_1", 12, new PdfPoint(300, 750), font1);
        page1.AddText("RIGHT_SKILL_2", 12, new PdfPoint(300, 700), font1);
        page1.AddText("RIGHT_SKILL_3", 12, new PdfPoint(300, 650), font1);
        page1.AddText("RIGHT_SKILL_4", 12, new PdfPoint(300, 600), font1);

        var bytes1 = builder1.Build();
        using var stream1 = new MemoryStream(bytes1);
        var parsedText1 = await _pdfExtractor.ExtractTextAsync(stream1, CancellationToken.None);

        _output.WriteLine("=== FIXTURE B1: TWO COLUMN PDF (Column-by-column stream) ===");
        _output.WriteLine(parsedText1);

        // Case B2: Stream written row by row (visual raster order)
        var builder2 = new PdfDocumentBuilder();
        var page2 = builder2.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
        var font2 = builder2.AddStandard14Font(Standard14Font.Helvetica);

        page2.AddText("LEFT_EXP_1", 12, new PdfPoint(50, 750), font2);
        page2.AddText("RIGHT_SKILL_1", 12, new PdfPoint(300, 750), font2);
        page2.AddText("LEFT_EXP_2", 12, new PdfPoint(50, 700), font2);
        page2.AddText("RIGHT_SKILL_2", 12, new PdfPoint(300, 700), font2);
        page2.AddText("LEFT_EXP_3", 12, new PdfPoint(50, 650), font2);
        page2.AddText("RIGHT_SKILL_3", 12, new PdfPoint(300, 650), font2);
        page2.AddText("LEFT_EXP_4", 12, new PdfPoint(50, 600), font2);
        page2.AddText("RIGHT_SKILL_4", 12, new PdfPoint(300, 600), font2);

        var bytes2 = builder2.Build();
        using var stream2 = new MemoryStream(bytes2);
        var parsedText2 = await _pdfExtractor.ExtractTextAsync(stream2, CancellationToken.None);

        _output.WriteLine("=== FIXTURE B2: TWO COLUMN PDF (Row-by-row stream) ===");
        _output.WriteLine(parsedText2);
    }

    [Fact]
    public async Task FixtureC_SidebarPdf_Validation()
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);

        // Main body (x=200)
        page.AddText("MAIN_EXP_1", 12, new PdfPoint(200, 750), font);
        page.AddText("MAIN_EXP_2", 12, new PdfPoint(200, 700), font);
        page.AddText("MAIN_EXP_3", 12, new PdfPoint(200, 650), font);

        // Sidebar (x=50)
        page.AddText("SIDEBAR_SKILL_1", 12, new PdfPoint(50, 750), font);
        page.AddText("SIDEBAR_SKILL_2", 12, new PdfPoint(50, 700), font);
        page.AddText("SIDEBAR_SKILL_3", 12, new PdfPoint(50, 650), font);

        var bytes = builder.Build();
        using var stream = new MemoryStream(bytes);
        var parsedText = await _pdfExtractor.ExtractTextAsync(stream, CancellationToken.None);

        _output.WriteLine("=== FIXTURE C: SIDEBAR PDF ===");
        _output.WriteLine(parsedText);
    }

    [Fact]
    public async Task FixtureD_DocxTwoColumn_Validation()
    {
        using var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var mainPart = doc.AddMainDocumentPart();
            mainPart.Document = new Document();
            var body = mainPart.Document.AppendChild(new Body());

            // Section with 2 columns
            var sectionProps = new SectionProperties();
            var columns = new Columns() { ColumnCount = 2, Space = "720" };
            sectionProps.AppendChild(columns);

            // Left column paragraphs
            body.AppendChild(new Paragraph(new Run(new Text("DOCX_LEFT_1"))));
            body.AppendChild(new Paragraph(new Run(new Text("DOCX_LEFT_2"))));
            body.AppendChild(new Paragraph(new Run(new Text("DOCX_LEFT_3"))));

            // Column break
            body.AppendChild(new Paragraph(new Run(new Break() { Type = BreakValues.Column })));

            // Right column paragraphs
            body.AppendChild(new Paragraph(new Run(new Text("DOCX_RIGHT_1"))));
            body.AppendChild(new Paragraph(new Run(new Text("DOCX_RIGHT_2"))));
            body.AppendChild(new Paragraph(new Run(new Text("DOCX_RIGHT_3"))));

            body.AppendChild(sectionProps);
            doc.Save();
        }

        stream.Position = 0;
        var parsedText = await _docxExtractor.ExtractTextAsync(stream, CancellationToken.None);

        _output.WriteLine("=== FIXTURE D: DOCX TWO COLUMN ===");
        _output.WriteLine(parsedText);
    }

    [Fact]
    public async Task FixtureE_DocxTableResume_Validation()
    {
        using var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var mainPart = doc.AddMainDocumentPart();
            mainPart.Document = new Document();
            var body = mainPart.Document.AppendChild(new Body());

            var table = body.AppendChild(new Table());

            // Row 1
            var tr1 = table.AppendChild(new TableRow());
            var tc1_left = tr1.AppendChild(new TableCell());
            tc1_left.AppendChild(new Paragraph(new Run(new Text("TABLE_LEFT_1"))));
            var tc1_right = tr1.AppendChild(new TableCell());
            tc1_right.AppendChild(new Paragraph(new Run(new Text("TABLE_RIGHT_1"))));

            // Row 2
            var tr2 = table.AppendChild(new TableRow());
            var tc2_left = tr2.AppendChild(new TableCell());
            tc2_left.AppendChild(new Paragraph(new Run(new Text("TABLE_LEFT_2"))));
            var tc2_right = tr2.AppendChild(new TableCell());
            tc2_right.AppendChild(new Paragraph(new Run(new Text("TABLE_RIGHT_2"))));

            // Row 3
            var tr3 = table.AppendChild(new TableRow());
            var tc3_left = tr3.AppendChild(new TableCell());
            tc3_left.AppendChild(new Paragraph(new Run(new Text("TABLE_LEFT_3"))));
            var tc3_right = tr3.AppendChild(new TableCell());
            tc3_right.AppendChild(new Paragraph(new Run(new Text("TABLE_RIGHT_3"))));

            doc.Save();
        }

        stream.Position = 0;
        var parsedText = await _docxExtractor.ExtractTextAsync(stream, CancellationToken.None);

        _output.WriteLine("=== FIXTURE E: DOCX TABLE RESUME ===");
        _output.WriteLine(parsedText);
    }

    [Fact]
    public async Task FixtureF_ScannedPdf_Validation()
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);

        // A valid 1x1 PNG image representing a scanned document with visible text "IMAGE_ONLY_MARKER" in image pixels
        byte[] pngBytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
        page.AddPng(pngBytes, new PdfRectangle(50, 500, 200, 700));

        var bytes = builder.Build();
        using var stream = new MemoryStream(bytes);
        var parsedText = await _pdfExtractor.ExtractTextAsync(stream, CancellationToken.None);

        _output.WriteLine("=== FIXTURE F: SCANNED / IMAGE PDF ===");
        _output.WriteLine($"Length: {parsedText.Length}, Content: '{parsedText}'");
    }
}

using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Infrastructure.Resumes;
using FluentAssertions;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Xunit;
using Xunit.Abstractions;

namespace CVFlow.Infrastructure.Tests.Resumes;

public class PdfFalseColumnSafetyTests
{
    private readonly ITestOutputHelper _output;
    private readonly PdfResumeTextExtractor _extractor;

    public PdfFalseColumnSafetyTests(ITestOutputHelper output)
    {
        _output = output;
        _extractor = new PdfResumeTextExtractor();
    }

    private async Task<string> ExtractAsync(byte[] pdfBytes)
    {
        using var stream = new MemoryStream(pdfBytes);
        return await _extractor.ExtractTextAsync(stream, CancellationToken.None);
    }

    [Fact]
    public async Task FixtureA_SingleColumn_RightAlignedDate_ShouldNotSplit()
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);

        // Software Engineer at X=50, 2024-2026 at X=450 (far right)
        page.AddText("Software Engineer", 12, new PdfPoint(50, 750), font);
        page.AddText("2024-2026", 12, new PdfPoint(450, 750), font);
        page.AddText("Built backend systems", 12, new PdfPoint(50, 735), font);
        page.AddText("Maintained APIs", 12, new PdfPoint(50, 720), font);

        var result = await ExtractAsync(builder.Build());
        _output.WriteLine("=== FIXTURE A: RIGHT-ALIGNED DATE ===");
        _output.WriteLine(result);

        result.Should().Contain("Software Engineer");
        result.Should().Contain("2024-2026");
        result.Should().Contain("Built backend systems");
        result.Should().Contain("Maintained APIs");
    }

    [Fact]
    public async Task FixtureB_CenteredHeading_ShouldNotSplit()
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);

        // Centered header at X=250
        page.AddText("EXPERIENCE", 14, new PdfPoint(250, 750), font);
        page.AddText("Software Engineer", 12, new PdfPoint(50, 730), font);
        page.AddText("Company A", 12, new PdfPoint(50, 715), font);

        var result = await ExtractAsync(builder.Build());
        _output.WriteLine("=== FIXTURE B: CENTERED HEADING ===");
        _output.WriteLine(result);

        result.Should().Contain("EXPERIENCE");
        result.Should().Contain("Software Engineer");
        result.Should().Contain("Company A");
    }

    [Fact]
    public async Task FixtureC_BulletIndentation_ShouldNotSplit()
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);

        page.AddText("Experience", 14, new PdfPoint(50, 750), font);
        // Indented bullets at X=70
        page.AddText("• Built API", 12, new PdfPoint(70, 730), font);
        page.AddText("• Added PostgreSQL", 12, new PdfPoint(70, 715), font);
        page.AddText("• Improved tests", 12, new PdfPoint(70, 700), font);

        var result = await ExtractAsync(builder.Build());
        _output.WriteLine("=== FIXTURE C: BULLET INDENTATION ===");
        _output.WriteLine(result);

        result.Should().Contain("Experience");
        result.Should().Contain("• Built API");
        result.Should().Contain("• Added PostgreSQL");
        result.Should().Contain("• Improved tests");
    }

    [Fact]
    public async Task FixtureD_ContactHeader_ShouldNotSplit()
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);

        // Contact info spanning the page
        page.AddText("John Doe", 16, new PdfPoint(250, 780), font);
        page.AddText("john@example.com", 10, new PdfPoint(150, 765), font);
        page.AddText("+84xxxxxxxxx", 10, new PdfPoint(300, 765), font);
        page.AddText("Ho Chi Minh City", 10, new PdfPoint(450, 765), font);
        
        // Body text
        page.AddText("Experience", 14, new PdfPoint(50, 740), font);
        page.AddText("Software Engineer", 12, new PdfPoint(50, 720), font);

        var result = await ExtractAsync(builder.Build());
        _output.WriteLine("=== FIXTURE D: CONTACT HEADER ===");
        _output.WriteLine(result);

        result.Should().Contain("John Doe");
        result.Should().Contain("john@example.com");
        result.Should().Contain("+84xxxxxxxxx");
        result.Should().Contain("Ho Chi Minh City");
        result.Should().Contain("Experience");
        result.Should().Contain("Software Engineer");
    }

    [Fact]
    public async Task FixtureE_TitleDatePairs_ShouldNotSplit()
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);

        page.AddText("Company A", 12, new PdfPoint(50, 750), font);
        page.AddText("2025-2026", 12, new PdfPoint(450, 750), font);
        page.AddText("Backend Developer", 12, new PdfPoint(50, 735), font);
        page.AddText("Built APIs", 12, new PdfPoint(50, 720), font);

        page.AddText("Company B", 12, new PdfPoint(50, 690), font);
        page.AddText("2024-2025", 12, new PdfPoint(450, 690), font);
        page.AddText("Software Intern", 12, new PdfPoint(50, 675), font);
        page.AddText("Worked with SQL", 12, new PdfPoint(50, 660), font);

        var result = await ExtractAsync(builder.Build());
        _output.WriteLine("=== FIXTURE E: TITLE DATE PAIRS ===");
        _output.WriteLine(result);

        result.Should().Contain("Company A");
        result.Should().Contain("2025-2026");
        result.Should().Contain("Backend Developer");
        result.Should().Contain("Built APIs");
        
        result.Should().Contain("Company B");
        result.Should().Contain("2024-2025");
        result.Should().Contain("Software Intern");
        result.Should().Contain("Worked with SQL");
    }
}

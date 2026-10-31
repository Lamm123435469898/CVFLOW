using CVFlow.Application.Resumes;
using Xunit;

namespace CVFlow.Application.Tests.Marketplace;

public sealed class ResumeFileNameTests
{
    [Theory]
    [InlineData("C:\\fakepath\\private\\profile.PDF", "profile.pdf")]
    [InlineData("/synthetic/private/profile.docx", "profile.docx")]
    [InlineData("line\r\nbreak\t.pdf", "linebreak.pdf")]
    [InlineData(".pdf", "resume.pdf")]
    [InlineData("   .DOCX", "resume.docx")]
    [InlineData("CV Nguyễn Văn An.docx", "CV Nguyễn Văn An.docx")]
    public void DisplayName_StripsPathsAndControlsAndPreservesSupportedSuffix(string input, string expected) =>
        Assert.Equal(expected, ResumeFileName.Sanitize(input));

    [Theory]
    [InlineData(".pdf")]
    [InlineData(".docx")]
    public void Shortening_PreservesSuffixAndDoesNotSplitUnicode(string extension)
    {
        var name = new string('a', ResumeFileName.MaxLength - extension.Length - 1) + "\U0001F600" + extension;
        var result = ResumeFileName.Sanitize(name);
        Assert.InRange(result.Length, 1, ResumeFileName.MaxLength);
        Assert.EndsWith(extension, result);
        Assert.DoesNotContain('\uD83D', result);
        Assert.DoesNotContain('\uDE00', result);
    }

    [Fact]
    public void RejectedUnsupportedName_IsStillBoundedAndHasNoControlCharacters()
    {
        var result = ResumeFileName.Sanitize("folder/" + new string('x', 400) + ".exe\r\n");
        Assert.Equal(ResumeFileName.MaxLength, result.Length);
        Assert.DoesNotContain('/', result);
        Assert.DoesNotContain('\r', result);
        Assert.DoesNotContain('\n', result);
    }
}

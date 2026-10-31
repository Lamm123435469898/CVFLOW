using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using CVFlow.Api.Tests.Helpers;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Marketplace;
using CVFlow.Application.Resumes;
using CVFlow.Infrastructure.Resumes;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Marketplace;

// Real container guard and parsers through HTTP; fake identity metadata, job,
// storage and provider. No DB, network provider or real CV.
public sealed class CvParserHttpSafetyTests : IClassFixture<SafeWebApplicationFactory>
{
    private readonly SafeWebApplicationFactory factory;
    public CvParserHttpSafetyTests(SafeWebApplicationFactory factory) => this.factory = factory;

    [Theory]
    [InlineData("pdf-corrupt", 422)]
    [InlineData("docx-dtd", 422)]
    [InlineData("docx-xml", 422)]
    [InlineData("docx-crc", 400)]
    public async Task RejectedDocument_NeverReachesProviderOrStorage_AndDoesNotEchoContent(string kind, int status)
    {
        var job = Guid.NewGuid();
        var store = new Mock<IMarketplaceStore>(MockBehavior.Strict);
        store.Setup(s => s.PublicJobAsync(job, It.IsAny<CancellationToken>())).ReturnsAsync(
            new PublicJob(job, "Synthetic", null, "Synthetic C#", 1, 1, DateTimeOffset.UtcNow, Array.Empty<PublicRequirement>()));
        var evaluator = new Mock<IPrivateCvEvaluator>(MockBehavior.Strict);
        var files = new Mock<IFileStorage>(MockBehavior.Strict);
        using var app = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=dummy");
            b.UseSetting("JwtSettings:Secret", JwtTestHelper.TestSecret); b.UseSetting("JwtSettings:Issuer", JwtTestHelper.TestIssuer);
            b.UseSetting("JwtSettings:Audience", JwtTestHelper.TestAudience);
            b.ConfigureServices(s =>
            {
                s.AddSingleton(new MarketplaceOptions { Enabled = true, EnableSelfChecks = true });
                s.AddSingleton(store.Object); s.AddSingleton(evaluator.Object); s.AddSingleton(files.Object);
                foreach (var d in s.Where(d => d.ServiceType == typeof(IResumeTextExtractor)).ToArray()) s.Remove(d);
                s.AddSingleton<IResumeTextExtractor, PdfResumeTextExtractor>();
                s.AddSingleton<IResumeTextExtractor, DocxResumeTextExtractor>();
            });
        });
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", JwtTestHelper.GenerateToken(Guid.NewGuid(), "Candidate"));
        using var body = new MultipartFormDataContent(); body.Add(new StringContent(job.ToString()), "jobId");
        body.Add(new StringContent("true"), "providerConsent");
        body.Add(new ByteArrayContent(Fixture(kind)), "file", "synthetic-private." + (kind.StartsWith("pdf") ? "pdf" : "docx"));
        using var response = await client.PostAsync("/api/candidate/checks", body);
        Assert.Equal((HttpStatusCode)status, response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("SYNTHETIC_PRIVATE_MARKER", json); Assert.DoesNotContain("StackTrace", json);
        Assert.DoesNotContain("overallScore", json);
        evaluator.VerifyNoOtherCalls(); files.VerifyNoOtherCalls();
        store.Verify(s => s.PublicJobAsync(job, It.IsAny<CancellationToken>()), Times.Once);
        store.VerifyNoOtherCalls();
    }

    private static byte[] Fixture(string kind)
    {
        if (kind.StartsWith("pdf")) return "%PDF-1.4\nSYNTHETIC_PRIVATE_MARKER\n%%EOF"u8.ToArray();
        using var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document, true))
            doc.AddMainDocumentPart().Document = new Document(new Body(new Paragraph(new Run(new Text("SYNTHETIC_PRIVATE_MARKER")))));
        if (kind is "docx-dtd" or "docx-xml")
        {
            using var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true);
            using var part = zip.CreateEntry("custom/synthetic.xml").Open();
            part.Write(Encoding.UTF8.GetBytes(kind == "docx-dtd"
                ? "<!DOCTYPE x [<!ENTITY fixture 'SYNTHETIC_PRIVATE_MARKER'>]><x>&fixture;</x>" : "<x>SYNTHETIC_PRIVATE_MARKER"));
        }
        var bytes = stream.ToArray();
        if (kind == "docx-crc")
            for (var i = 0; i <= bytes.Length - 46; i++)
                if (BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i)) == 0x02014b50) { bytes[i + 16] ^= 1; return bytes; }
        return bytes;
    }
}

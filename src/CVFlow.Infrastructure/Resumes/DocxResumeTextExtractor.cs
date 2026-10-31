using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Resumes;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using System.Linq;
using System.IO.Compression;
using System.Xml;

namespace CVFlow.Infrastructure.Resumes;

public class DocxResumeTextExtractor : IResumeTextExtractor
{
    public bool Supports(string extension)
    {
        return extension?.ToLowerInvariant() == ".docx";
    }

    public async Task<string> ExtractTextAsync(Stream fileStream, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var input = await ParserBudget.ReadInputAsync(fileStream, ".docx", cancellationToken);
        ValidateXmlParts(input, cancellationToken);
        using var wordDocument = WordprocessingDocument.Open(input, false, new OpenSettings
        { MaxCharactersInPart = CVFlow.Application.Marketplace.CvUploadGuard.MaxExpandedBytes });
        cancellationToken.ThrowIfCancellationRequested();
        var body = wordDocument.MainDocumentPart?.Document.Body;
        if (body == null) return string.Empty;
        
        var sb = new StringBuilder();
        ExtractTextRecursive(body, sb, cancellationToken, new ParserBudget(), 0);

        cancellationToken.ThrowIfCancellationRequested();
        return ParserBudget.Finish(sb);
    }

    private static void ValidateXmlParts(MemoryStream input, CancellationToken ct)
    {
        // Scan before OpenXML materializes a DOM. This is bounded input validation,
        // not isolation from parser/library faults or a hard CPU/memory deadline.
        var budget = new ParserBudget();
        try
        {
            using var zip = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true);
            foreach (var entry in zip.Entries)
            {
                ct.ThrowIfCancellationRequested();
                if (!entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) &&
                    !entry.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)) continue;
                using var part = entry.Open();
                using var reader = XmlReader.Create(part, new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
                    MaxCharactersInDocument = CVFlow.Application.Marketplace.CvUploadGuard.MaxExpandedBytes
                });
                while (reader.Read()) { ct.ThrowIfCancellationRequested(); budget.Visit(reader.Depth); }
            }
        }
        catch (XmlException) { throw new InvalidDataException("DOCX XML is invalid or exceeds the supported input budget."); }
        input.Position = 0;
    }

    private void ExtractTextRecursive(OpenXmlElement element, StringBuilder sb, CancellationToken ct, ParserBudget budget, int depth)
    {
        ct.ThrowIfCancellationRequested();
        budget.Visit(depth);
        if (element is Text t)
        {
            ParserBudget.Append(sb, t.Text); ParserBudget.Append(sb, " ");
        }
        else if (element is Paragraph p)
        {
            bool hasText = false;
            foreach (var child in p.ChildElements)
            {
                var before = sb.Length;
                ExtractTextRecursive(child, sb, ct, budget, depth + 1);
                hasText |= sb.Length > before;
            }
            if (hasText)
            {
                ParserBudget.Append(sb, Environment.NewLine);
            }
        }
        else if (element is Table tbl)
        {
            ExtractTableText(tbl, sb, ct, budget, depth);
        }
        else
        {
            foreach (var child in element.ChildElements)
            {
                ExtractTextRecursive(child, sb, ct, budget, depth + 1);
            }
        }
    }

    private void ExtractTableText(Table tbl, StringBuilder sb, CancellationToken ct, ParserBudget budget, int depth)
    {
        ct.ThrowIfCancellationRequested();
        // Bound scans and retain column-major order without traversing a sparse R x C grid.
        var columns = new List<List<TableCell>>();
        foreach (var row in tbl.Elements<TableRow>())
        {
            ct.ThrowIfCancellationRequested(); budget.Visit(depth + 1); var col = 0;
            foreach (var cell in row.Elements<TableCell>())
            {
                ct.ThrowIfCancellationRequested(); budget.Visit(depth + 2);
                if (columns.Count == col) columns.Add(new());
                columns[col++].Add(cell);
            }
        }
        foreach (var column in columns)
            foreach (var cell in column) ExtractTextRecursive(cell, sb, ct, budget, depth + 2);
    }
}

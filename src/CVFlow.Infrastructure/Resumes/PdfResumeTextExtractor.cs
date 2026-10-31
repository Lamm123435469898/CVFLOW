using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Resumes;
using UglyToad.PdfPig;

namespace CVFlow.Infrastructure.Resumes;

public class PdfResumeTextExtractor : IResumeTextExtractor
{
    public bool Supports(string extension)
    {
        return extension?.ToLowerInvariant() == ".pdf";
    }

    private readonly UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter.DefaultPageSegmenter _segmenter = 
        UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter.DefaultPageSegmenter.Instance;

    public async Task<string> ExtractTextAsync(Stream fileStream, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var input = await ParserBudget.ReadInputAsync(fileStream, ".pdf", cancellationToken);
        try { return ExtractValidated(input, cancellationToken); }
        catch (UglyToad.PdfPig.Core.PdfDocumentFormatException)
        { throw new InvalidDataException("PDF content is invalid or unsupported."); }
    }

    private string ExtractValidated(Stream input, CancellationToken cancellationToken)
    {
        using var document = PdfDocument.Open(input);
        cancellationToken.ThrowIfCancellationRequested();
        var sb = new StringBuilder();
        
        foreach (var page in document.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var words = page.GetWords().Take(ParserBudget.MaxWordsPerPage + 1).ToList();
            if (words.Count > ParserBudget.MaxWordsPerPage) throw new InvalidDataException("PDF word budget exceeded.");
            if (!words.Any()) continue;

            var orderedWords = XYCut(words, cancellationToken, new ParserBudget(), 0).ToList();

            double? currentY = null;
            var lineBuilder = new StringBuilder();

            foreach (var word in orderedWords)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (currentY == null || System.Math.Abs(currentY.Value - word.BoundingBox.Bottom) > 5.0)
                {
                    if (lineBuilder.Length > 0)
                    {
                        ParserBudget.Append(sb, lineBuilder.ToString().TrimEnd()); ParserBudget.Append(sb, Environment.NewLine);
                        lineBuilder.Clear();
                    }
                    currentY = word.BoundingBox.Bottom;
                }

                if (lineBuilder.Length > 0 && lineBuilder[lineBuilder.Length - 1] != ' ')
                {
                    ParserBudget.Append(lineBuilder, " ");
                }
                ParserBudget.Append(lineBuilder, word.Text);
            }

            if (lineBuilder.Length > 0)
            {
                ParserBudget.Append(sb, lineBuilder.ToString().TrimEnd()); ParserBudget.Append(sb, Environment.NewLine);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return ParserBudget.Finish(sb);
    }

    private IEnumerable<UglyToad.PdfPig.Content.Word> XYCut(List<UglyToad.PdfPig.Content.Word> words, CancellationToken ct, ParserBudget budget, int depth)
    {
        ct.ThrowIfCancellationRequested();
        budget.Visit(depth);
        if (words.Count <= 1) return words;

        // 1. Try Vertical Cut First (Favors Column-Major Order)
        var byLeft = words.OrderBy(w => System.Math.Round(w.BoundingBox.Left)).ToList();
        var xCols = new List<List<UglyToad.PdfPig.Content.Word>>();
        var currentCol = new List<UglyToad.PdfPig.Content.Word> { byLeft[0] };
        double currentRight = byLeft[0].BoundingBox.Right;

        for (int i = 1; i < byLeft.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var w = byLeft[i];
            if (w.BoundingBox.Left > currentRight + 15.0)
            {
                // Clean vertical gap found (gutter)
                xCols.Add(currentCol);
                currentCol = new List<UglyToad.PdfPig.Content.Word> { w };
                currentRight = w.BoundingBox.Right;
            }
            else
            {
                currentCol.Add(w);
                currentRight = System.Math.Max(currentRight, w.BoundingBox.Right);
            }
        }
        xCols.Add(currentCol);

        // A valid vertical cut must produce at least two columns, and ALL columns must have substantial height (>15 points).
        // It must also NOT be a sparse false column (e.g. widely separated right-aligned dates).
        bool validVerticalCut = xCols.Count > 1;
        if (validVerticalCut)
        {
            foreach (var col in xCols)
            {
                ct.ThrowIfCancellationRequested();
                double colTop = col.Max(w => w.BoundingBox.Top);
                double colBottom = col.Min(w => w.BoundingBox.Bottom);
                double height = colTop - colBottom;
                
                if (height < 15.0)
                {
                    validVerticalCut = false;
                    break;
                }

                // If column has very few words (<= 2) spanning a large vertical gap, it's likely disconnected dates/labels.
                // e.g. Title Date has 2 dates spanning 72 points. Two-Column test has 4 skills spanning 150 points.
                if (col.Count <= 2 && height > 40.0)
                {
                    validVerticalCut = false;
                    break;
                }
            }
        }

        if (validVerticalCut)
        {
            var result = new List<UglyToad.PdfPig.Content.Word>();
            foreach (var col in xCols)
            {
                result.AddRange(XYCut(col, ct, budget, depth + 1));
            }
            return result;
        }

        // 2. Try Horizontal Cut (Splits into rows/paragraphs)
        // Sort strictly by Top descending to find bands
        var byTop = words.OrderByDescending(w => w.BoundingBox.Top).ToList();
        var yBands = new List<List<UglyToad.PdfPig.Content.Word>>();
        var currentBand = new List<UglyToad.PdfPig.Content.Word> { byTop[0] };
        double currentBottom = byTop[0].BoundingBox.Bottom;

        for (int i = 1; i < byTop.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var w = byTop[i];
            if (w.BoundingBox.Top < currentBottom - 2.0)
            {
                // Clean horizontal gap found
                yBands.Add(currentBand);
                currentBand = new List<UglyToad.PdfPig.Content.Word> { w };
                currentBottom = w.BoundingBox.Bottom;
            }
            else
            {
                currentBand.Add(w);
                currentBottom = System.Math.Min(currentBottom, w.BoundingBox.Bottom);
            }
        }
        yBands.Add(currentBand);

        if (yBands.Count > 1)
        {
            var result = new List<UglyToad.PdfPig.Content.Word>();
            foreach (var band in yBands)
            {
                result.AddRange(XYCut(band, ct, budget, depth + 1));
            }
            return result;
        }

        // 3. No cuts possible. Group into lines based on vertical overlap, then sort horizontally.
        var lines = new List<List<UglyToad.PdfPig.Content.Word>>();
        var byBottom = words.OrderByDescending(w => w.BoundingBox.Bottom).ToList();
        var currentLine = new List<UglyToad.PdfPig.Content.Word> { byBottom[0] };
        double lineBottom = byBottom[0].BoundingBox.Bottom;

        for (int i = 1; i < byBottom.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var w = byBottom[i];
            if (System.Math.Abs(lineBottom - w.BoundingBox.Bottom) > 5.0)
            {
                lines.Add(currentLine);
                currentLine = new List<UglyToad.PdfPig.Content.Word> { w };
                lineBottom = w.BoundingBox.Bottom;
            }
            else
            {
                currentLine.Add(w);
            }
        }
        lines.Add(currentLine);

        var finalResult = new List<UglyToad.PdfPig.Content.Word>();
        foreach (var line in lines)
        {
            ct.ThrowIfCancellationRequested();
            finalResult.AddRange(line.OrderBy(w => w.BoundingBox.Left));
        }
        
        return finalResult;
    }
}

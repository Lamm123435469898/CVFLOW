using System;
using System.Collections.Generic;

namespace CVFlow.Application.AI;

public class ResumeTextChunker : IResumeTextChunker
{
    public const int MaxChunks = 16;
    private const int MaxChunkSize = 1200;
    private const int OversizedOverlap = 200;

    public IReadOnlyList<string> ChunkText(string parsedText)
    {
        if (string.IsNullOrWhiteSpace(parsedText))
        {
            throw new InvalidOperationException("Parsed text is null, empty, or whitespace-only.");
        }

        var normalized = parsedText.Replace("\r\n", "\n").Replace("\r", "\n").Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new InvalidOperationException("Parsed text contains only whitespace.");
        }

        var paragraphs = normalized.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
        var chunks = new List<string>();
        var currentChunk = "";

        foreach (var p in paragraphs)
        {
            var paragraph = p.Trim();
            if (string.IsNullOrEmpty(paragraph)) continue;

            if (paragraph.Length > MaxChunkSize)
            {
                if (currentChunk.Length > 0)
                {
                    chunks.Add(currentChunk);
                    currentChunk = "";
                }

                ProcessOversizedParagraph(paragraph, chunks);
            }
            else
            {
                var candidateLength = currentChunk.Length == 0 ? paragraph.Length : currentChunk.Length + 2 + paragraph.Length;
                
                if (candidateLength <= MaxChunkSize)
                {
                    if (currentChunk.Length > 0)
                    {
                        currentChunk += "\n\n" + paragraph;
                    }
                    else
                    {
                        currentChunk = paragraph;
                    }
                }
                else
                {
                    chunks.Add(currentChunk);
                    currentChunk = paragraph;
                }
            }
        }

        if (currentChunk.Length > 0)
        {
            chunks.Add(currentChunk);
        }

        return chunks;
    }

    private void ProcessOversizedParagraph(string paragraph, List<string> chunks)
    {
        int currentIndex = 0;
        
        while (currentIndex < paragraph.Length)
        {
            int remaining = paragraph.Length - currentIndex;
            if (remaining <= MaxChunkSize)
            {
                chunks.Add(paragraph.Substring(currentIndex));
                break;
            }

            int proposedEnd = currentIndex + MaxChunkSize;
            int minCut = currentIndex + OversizedOverlap + 1;
            int cutIndex = proposedEnd;

            for (int i = proposedEnd - 1; i >= minCut; i--)
            {
                if (char.IsWhiteSpace(paragraph[i]))
                {
                    cutIndex = i;
                    break;
                }
            }

            chunks.Add(paragraph.Substring(currentIndex, cutIndex - currentIndex));
            currentIndex = cutIndex - OversizedOverlap;
        }
    }
}

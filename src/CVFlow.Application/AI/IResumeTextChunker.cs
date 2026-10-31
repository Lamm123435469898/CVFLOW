using System.Collections.Generic;

namespace CVFlow.Application.AI;

public interface IResumeTextChunker
{
    IReadOnlyList<string> ChunkText(string parsedText);
}

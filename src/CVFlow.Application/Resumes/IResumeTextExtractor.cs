using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace CVFlow.Application.Resumes;

public interface IResumeTextExtractor
{
    bool Supports(string extension);
    Task<string> ExtractTextAsync(Stream fileStream, CancellationToken cancellationToken);
}

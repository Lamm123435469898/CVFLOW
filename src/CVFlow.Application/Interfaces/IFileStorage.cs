using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Resumes.Models;

namespace CVFlow.Application.Interfaces;

public interface IFileStorage
{
    Task<StoredFileResult> SaveFileAsync(Stream content, string extension, CancellationToken cancellationToken);
    Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken);
    Task DeleteFileAsync(string storageKey, CancellationToken cancellationToken);
}

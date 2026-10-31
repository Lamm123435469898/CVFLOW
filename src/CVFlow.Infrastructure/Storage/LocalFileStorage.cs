using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Resumes.Models;
using Microsoft.Extensions.Options;

namespace CVFlow.Infrastructure.Storage;

public class LocalFileStorage : IFileStorage
{
    private readonly StorageSettings _settings;

    public LocalFileStorage(IOptions<StorageSettings> settings)
    {
        _settings = settings.Value;
        
        if (string.IsNullOrWhiteSpace(_settings.RootPath))
        {
            throw new InvalidOperationException("Storage root path is not configured.");
        }

        if (!Directory.Exists(_settings.RootPath))
        {
            Directory.CreateDirectory(_settings.RootPath);
        }
    }

    public async Task<StoredFileResult> SaveFileAsync(Stream content, string extension, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Reject path syntax before normalization; do not transform an unsafe
        // extension into an apparently safe one. Preserve bare/case variants.
        var safeExtension = string.IsNullOrEmpty(extension) ? "" :
            (extension.StartsWith('.') ? extension : "." + extension).ToLowerInvariant();
        if (safeExtension.Length == 1 || safeExtension.Skip(1).Any(c => !char.IsAsciiLetterOrDigit(c)))
            throw new InvalidOperationException("Invalid storage extension or path traversal attempt.");

        var storageKey = $"{Guid.NewGuid():N}{safeExtension}";
        var destinationPath = Path.Combine(_settings.RootPath, storageKey);
        
        // Final sanity check for path traversal (already mitigated by Guid but safe)
        var fullPath = Path.GetFullPath(destinationPath);
        var rootFullPath = Path.GetFullPath(_settings.RootPath);
        if (!rootFullPath.EndsWith(Path.DirectorySeparatorChar.ToString()))
        {
            rootFullPath += Path.DirectorySeparatorChar;
        }

        if (!fullPath.StartsWith(rootFullPath, PathComparison))
        {
            throw new InvalidOperationException("Path traversal attempt detected.");
        }

        string fileHash;

        var created = false;
        try
        {
        using (var destinationStream = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        using (var hashAlgorithm = SHA256.Create())
        using (var cryptoStream = new CryptoStream(destinationStream, hashAlgorithm, CryptoStreamMode.Write))
        {
            created = true;
            await content.CopyToAsync(cryptoStream, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            
            // Ensure cryptoStream flushes the final block to the hash algorithm
            if (!cryptoStream.HasFlushedFinalBlock)
            {
                cryptoStream.FlushFinalBlock();
            }

            var hashBytes = hashAlgorithm.Hash;
            fileHash = Convert.ToHexString(hashBytes!).ToLowerInvariant();
        }
        // Cleanup is safe here: the awaited copy and owned stream disposals have
        // completed, and no database persistence has received this generated key.
        cancellationToken.ThrowIfCancellationRequested();
        }
        catch
        {
            // This generated key belongs to this save attempt. Never retain a partial CV.
            // A cleanup error cannot turn the interrupted upload into a successful result.
            if (created)
                try { File.Delete(destinationPath); } catch { /* reconciliation must handle filesystem failures */ }
            throw;
        }

        return new StoredFileResult
        {
            StorageKey = storageKey,
            FileHash = fileHash
        };
    }

    public Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(storageKey))
        {
            throw new ArgumentException("Storage key cannot be empty.", nameof(storageKey));
        }
        ValidateStorageKey(storageKey);

        var targetPath = Path.Combine(_settings.RootPath, storageKey);
        
        var fullPath = Path.GetFullPath(targetPath);
        var rootFullPath = Path.GetFullPath(_settings.RootPath);
        if (!rootFullPath.EndsWith(Path.DirectorySeparatorChar.ToString()))
        {
            rootFullPath += Path.DirectorySeparatorChar;
        }

        if (!fullPath.StartsWith(rootFullPath, PathComparison))
        {
            throw new InvalidOperationException("Path traversal attempt detected during read.");
        }

        if (!File.Exists(targetPath))
        {
            throw new FileNotFoundException($"File not found for storage key {storageKey}.");
        }

        Stream stream = new FileStream(targetPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
        return Task.FromResult(stream);
    }

    public Task DeleteFileAsync(string storageKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateStorageKey(storageKey);
        var targetPath = Path.Combine(_settings.RootPath, storageKey);
        
        var fullPath = Path.GetFullPath(targetPath);
        var rootFullPath = Path.GetFullPath(_settings.RootPath);
        if (!rootFullPath.EndsWith(Path.DirectorySeparatorChar.ToString()))
        {
            rootFullPath += Path.DirectorySeparatorChar;
        }

        if (!fullPath.StartsWith(rootFullPath, PathComparison))
        {
            throw new InvalidOperationException("Path traversal attempt detected during delete.");
        }

        if (File.Exists(targetPath))
        {
            File.Delete(targetPath);
        }

        return Task.CompletedTask;
    }

    private static StringComparison PathComparison => OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static void ValidateStorageKey(string key)
    {
        // Storage keys are flat, opaque names generated by this adapter, never
        // caller-selected paths, NTFS alternate streams or Windows device names.
        if (string.IsNullOrWhiteSpace(key) || key is "." or ".." ||
            key.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 ||
            key.Any(char.IsControl) || key.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            key.EndsWith('.') || key.EndsWith(' '))
            throw new InvalidOperationException("Invalid storage key or path traversal attempt.");
        var stem = key.Split('.')[0];
        if (stem.Equals("CON", StringComparison.OrdinalIgnoreCase) || stem.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("AUX", StringComparison.OrdinalIgnoreCase) || stem.Equals("NUL", StringComparison.OrdinalIgnoreCase) ||
            (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) &&
                (stem[3] is >= '1' and <= '9' or '\u00b9' or '\u00b2' or '\u00b3')))
            throw new InvalidOperationException("Invalid storage key or path traversal attempt.");
    }
}

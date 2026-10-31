using System.IO.Compression;

namespace CVFlow.Application.Marketplace;

public static class CvUploadGuard
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public const int MaxExpandedBytes = 20 * 1024 * 1024;
    public static async Task<MemoryStream> ReadAsync(Stream source, string fileName, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (extension is not (".pdf" or ".docx"))
            throw new MarketplaceException(400, "Chỉ chấp nhận PDF hoặc DOCX.");
        var buffer = new byte[81920];
        var result = new MemoryStream();
        try
        {
            int read;
            while ((read = await source.ReadAsync(buffer, ct)) > 0)
            {
                if (result.Length + read > MaxBytes) throw new MarketplaceException(413, "CV tối đa 5 MB.");
                await result.WriteAsync(buffer.AsMemory(0, read), ct);
            }
            if (result.Length == 0) throw new MarketplaceException(400, "CV rỗng.");
            result.Position = 0;
            if (extension == ".pdf")
            {
                var prefix = new byte[5];
                if (result.Read(prefix) != 5 || !prefix.AsSpan().SequenceEqual("%PDF-"u8))
                    throw new MarketplaceException(400, "Nội dung không phải PDF.");
            }
            else
            {
                try
                {
                    using var zip = new ZipArchive(result, ZipArchiveMode.Read, leaveOpen: true);
                    if (zip.Entries.Count > 1000 || zip.GetEntry("[Content_Types].xml") == null ||
                        zip.GetEntry("word/document.xml") == null ||
                        zip.Entries.Any(e => e.Length > MaxExpandedBytes || e.FullName.Contains("..") || e.FullName.Contains('\\')) ||
                        zip.Entries.GroupBy(e => e.FullName, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1) ||
                        zip.Entries.Sum(e => e.Length) > MaxExpandedBytes ||
                        zip.Entries.Any(e => e.FullName.Equals("word/vbaProject.bin", StringComparison.OrdinalIgnoreCase)))
                        throw new MarketplaceException(400, "DOCX không hợp lệ hoặc vượt giới hạn giải nén.");
                    // Inspect decoded bytes without materializing entries or extracting
                    // paths. Some runtimes bound the stream by the declared length;
                    // length alone therefore cannot establish even ZIP integrity.
                    long total = 0;
                    foreach (var entry in zip.Entries)
                    {
                        ct.ThrowIfCancellationRequested();
                        await using var expanded = entry.Open();
                        long entryBytes = 0;
                        uint crc = uint.MaxValue;
                        while (true)
                        {
                            ct.ThrowIfCancellationRequested();
                            // At most one byte beyond the smaller remaining bound is
                            // needed to prove a forged length or expanded-budget breach.
                            var count = (int)Math.Min(buffer.Length,
                                Math.Min(entry.Length - entryBytes, MaxExpandedBytes - total) + 1);
                            var actual = await expanded.ReadAsync(buffer.AsMemory(0, count), ct);
                            if (actual == 0) break;
                            crc = UpdateCrc(crc, buffer.AsSpan(0, actual));
                            entryBytes += actual; total += actual;
                            if (entryBytes > entry.Length || total > MaxExpandedBytes)
                                throw new MarketplaceException(400, "DOCX không hợp lệ hoặc vượt giới hạn giải nén.");
                        }
                        if (entryBytes != entry.Length || ~crc != entry.Crc32)
                            throw new MarketplaceException(400, "DOCX không hợp lệ.");
                    }
                }
                catch (InvalidDataException) { throw new MarketplaceException(400, "DOCX không hợp lệ."); }
            }
            ct.ThrowIfCancellationRequested();
            result.Position = 0;
            return result;
        }
        catch { result.Dispose(); throw; }
    }

    // ZIP's IEEE CRC-32 checks corruption, not authenticity or malware safety.
    private static readonly uint[] CrcTable = BuildCrcTable();
    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < table.Length; i++)
        {
            var value = i;
            for (var bit = 0; bit < 8; bit++) value = (value & 1) != 0 ? 0xedb88320U ^ (value >> 1) : value >> 1;
            table[i] = value;
        }
        return table;
    }
    private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach (var value in bytes) crc = CrcTable[(crc ^ value) & 255] ^ (crc >> 8);
        return crc;
    }
}

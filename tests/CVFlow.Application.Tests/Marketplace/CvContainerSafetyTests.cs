using System;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Threading;
using CVFlow.Application.Marketplace;
using Xunit;

namespace CVFlow.Application.Tests.Marketplace;

public class CvContainerSafetyTests
{
    [Theory]
    [InlineData("word/../outside.xml")]
    [InlineData("word/document.xml")]
    [InlineData("word/vbaProject.bin")]
    [InlineData("word\\outside.xml")]
    public async Task AmbiguousOrUnsafeDocx_Denied(string extra)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var name in new[] { "[Content_Types].xml", "word/document.xml", extra })
                using (var writer = new StreamWriter(zip.CreateEntry(name).Open(), Encoding.UTF8)) writer.Write("synthetic-only");
        stream.Position = 0;
        await Assert.ThrowsAsync<MarketplaceException>(() => CvUploadGuard.ReadAsync(stream, "synthetic.docx", default));
    }

    [Fact]
    public async Task HighlyCompressedDocxEntry_OverExpandedLimit_IsDeniedBeforeStorage()
    {
        using var archiveStream = new MemoryStream();
        using (var zip = new ZipArchive(archiveStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddSmallEntry(zip, "[Content_Types].xml");
            AddSmallEntry(zip, "word/document.xml");
            var payload = zip.CreateEntry("word/media/synthetic-payload.bin", CompressionLevel.Optimal);
            await using var entryStream = payload.Open();
            var block = new byte[8192];
            Array.Fill(block, (byte)'A');
            for (var written = 0; written <= 20 * 1024 * 1024; written += block.Length)
                await entryStream.WriteAsync(block);
        }

        Assert.True(archiveStream.Length < CvUploadGuard.MaxBytes, "The synthetic archive should be small on disk.");
        archiveStream.Position = 0;

        var error = await Assert.ThrowsAsync<MarketplaceException>(() =>
            CvUploadGuard.ReadAsync(archiveStream, "synthetic-bomb.docx", CancellationToken.None));

        Assert.Equal(400, error.Status);
    }

    private static void AddSmallEntry(ZipArchive zip, string name)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), Encoding.UTF8);
        writer.Write("synthetic-only");
    }

    [Theory]
    [InlineData(32768)]
    [InlineData(20 * 1024 * 1024 + 8192)]
    public async Task ForgedExpandedLength_IsRejectedEvenWhenDirectoryClaimsTinyPayload(int actualBytes)
    {
        using var stream = new MemoryStream();
        const string payloadName = "word/media/synthetic.bin";
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddSmallEntry(zip, "[Content_Types].xml"); AddSmallEntry(zip, "word/document.xml");
            using var payload = zip.CreateEntry(payloadName, CompressionLevel.Optimal).Open();
            var block = new byte[8192];
            for (var written = 0; written < actualBytes; written += block.Length)
                payload.Write(block, 0, Math.Min(block.Length, actualBytes - written));
        }
        var bytes = stream.ToArray();
        var patched = 0;
        for (var i = 0; i <= bytes.Length - 46; i++)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i)) != 0x02014b50) continue;
            var nameLength = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i + 28));
            if (i + 46 + nameLength > bytes.Length || Encoding.UTF8.GetString(bytes, i + 46, nameLength) != payloadName) continue;
            var local = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i + 42)));
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i + 24), 1);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(local + 22), 1);
            patched++;
        }
        Assert.Equal(1, patched); Assert.True(bytes.Length < CvUploadGuard.MaxBytes);
        using var forged = new MemoryStream(bytes);
        using (var metadata = new ZipArchive(forged, ZipArchiveMode.Read, leaveOpen: true))
            Assert.Equal(1, metadata.GetEntry(payloadName)!.Length);
        forged.Position = 0;
        var error = await Assert.ThrowsAsync<MarketplaceException>(() => CvUploadGuard.ReadAsync(forged, "synthetic.docx", default));
        Assert.Equal(400, error.Status);
        Assert.True(forged.CanRead); // Caller-owned input remains owned by the caller.
    }

    [Fact]
    public async Task CrcMismatchWithUnchangedLength_IsRejected()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        { AddSmallEntry(zip, "[Content_Types].xml"); AddSmallEntry(zip, "word/document.xml"); }
        var bytes = stream.ToArray(); var changed = false;
        for (var i = 0; i <= bytes.Length - 46; i++)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i)) != 0x02014b50) continue;
            bytes[i + 16] ^= 1; changed = true; break;
        }
        Assert.True(changed); using var corrupt = new MemoryStream(bytes);
        Assert.Equal(400, (await Assert.ThrowsAsync<MarketplaceException>(() => CvUploadGuard.ReadAsync(corrupt, "synthetic.docx", default))).Status);
    }

    [Fact]
    public async Task KnownCrcVectorAndEmptyEntry_AreAcceptedWithoutModifyingArchive()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddSmallEntry(zip, "[Content_Types].xml"); AddSmallEntry(zip, "word/document.xml");
            using (var payload = zip.CreateEntry("word/media/vector.bin").Open()) payload.Write("123456789"u8);
            zip.CreateEntry("word/media/empty.bin");
        }
        stream.Position = 0;
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
            Assert.Equal(0xcbf43926U, zip.GetEntry("word/media/vector.bin")!.Crc32);
        stream.Position = 0;
        using var accepted = await CvUploadGuard.ReadAsync(stream, "synthetic.docx", default);
        Assert.Equal(stream.ToArray(), accepted.ToArray()); Assert.Equal(0, accepted.Position);
    }
}

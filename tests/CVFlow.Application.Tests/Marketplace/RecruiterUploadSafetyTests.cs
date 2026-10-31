using System.Text;
using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Jobs;
using CVFlow.Application.Resumes;
using CVFlow.Application.Resumes.Models;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace CVFlow.Application.Tests.Marketplace;

public class RecruiterUploadSafetyTests
{
    private readonly Guid id = Guid.NewGuid();
    private readonly Mock<IJobRepository> jobs = new();
    private readonly Mock<IFileStorage> files = new();
    private readonly Mock<IResumePersistence> persistence = new();
    private readonly Mock<IJobAccessAuthorizer> access = new();
    private UploadResumeService Service() => new(jobs.Object, files.Object, persistence.Object, access.Object,
        NullLogger<UploadResumeService>.Instance);
    private UploadResumeRequest Request(string text = "%PDF-synthetic", string name = "synthetic.pdf") =>
        new() { Content = new NonSeekable(Encoding.UTF8.GetBytes(text)), OriginalFileName = name };

    private void Ready(JobStatus status = JobStatus.Published)
    {
        jobs.Setup(x => x.GetByIdAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(new Job(id, "Synthetic") { Status = status });
        files.Setup(x => x.SaveFileAsync(It.IsAny<Stream>(), ".pdf", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoredFileResult { StorageKey = "synthetic-owned.pdf", FileHash = "synthetic-hash" });
    }

    [Fact] public async Task ClosedJob_DeniesBeforeReadingOrStoring()
    {
        Ready(JobStatus.Closed);
        var result = await Service().UploadAsync(id, new[] { Request() }, default);
        Assert.False(Assert.Single(result!).Accepted);
        files.VerifyNoOtherCalls(); persistence.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("not-pdf", "bad.pdf")]
    [InlineData("%PDF-synthetic", "bad.exe")]
    [InlineData("", "empty.pdf")]
    public async Task MalformedUpload_DoesNotStoreOrQueue(string bytes, string name)
    {
        Ready();
        Assert.False(Assert.Single((await Service().UploadAsync(id, new[] { Request(bytes, name) }, default))!).Accepted);
        files.Verify(x => x.SaveFileAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        persistence.VerifyNoOtherCalls();
    }

    [Fact] public async Task NonSeekableValidPdf_IsBoundedAndQueued()
    {
        Ready();
        var result = Assert.Single((await Service().UploadAsync(id, new[] { Request() }, default))!);
        Assert.True(result.Accepted); Assert.NotNull(result.ResumeId);
        persistence.Verify(x => x.CreateResumeAndJobAsync(It.Is<Resume>(r => r.JobId == id && r.CandidateId == null),
            It.Is<AIProcessingJob>(j => j.JobType == "ProcessResume" && j.EntityType == AIProcessingEntityType.Resume), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact] public async Task LongFilename_PreservesExtensionInQueuedResumeAndReceipt()
    {
        Ready();
        var name = new string('a', 240) + ".pdf";
        var result = Assert.Single((await Service().UploadAsync(id, new[] { Request(name: name) }, default))!);
        Assert.True(result.Accepted);
        Assert.Equal(200, result.OriginalFileName.Length);
        Assert.EndsWith(".pdf", result.OriginalFileName);
        persistence.Verify(x => x.CreateResumeAndJobAsync(
            It.Is<Resume>(r => r.FileName.Length == 200 && r.FileName.EndsWith(".pdf")),
            It.IsAny<AIProcessingJob>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact] public async Task UnknownCommitFailure_RetainsFile_AndDoesNotLeakProviderMessage()
    {
        Ready();
        persistence.Setup(x => x.CreateResumeAndJobAsync(It.IsAny<Resume>(), It.IsAny<AIProcessingJob>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("synthetic-sensitive-provider-detail"));
        var result = Assert.Single((await Service().UploadAsync(id, new[] { Request() }, default))!);
        Assert.False(result.Accepted); Assert.Contains("uncertain", result.Error);
        Assert.True(result.OutcomeUnconfirmed);
        Assert.DoesNotContain("synthetic-sensitive", result.Error);
        files.Verify(x => x.DeleteFileAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact] public async Task KnownPrewriteRejection_DeletesOnlyOwnedFile()
    {
        Ready();
        persistence.Setup(x => x.CreateResumeAndJobAsync(It.IsAny<Resume>(), It.IsAny<AIProcessingJob>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ResumeUploadRejectedException());
        Assert.False(Assert.Single((await Service().UploadAsync(id, new[] { Request() }, default))!).Accepted);
        files.Verify(x => x.DeleteFileAsync("synthetic-owned.pdf", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact] public async Task CancelDuringPersistence_RetainsFile()
    {
        Ready();
        persistence.Setup(x => x.CreateResumeAndJobAsync(It.IsAny<Resume>(), It.IsAny<AIProcessingJob>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());
        await Assert.ThrowsAsync<OperationCanceledException>(() => Service().UploadAsync(id, new[] { Request() }, default));
        files.Verify(x => x.DeleteFileAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact] public async Task OversizedNonSeekableFile_DeniedBeforeStorage()
    {
        Ready();
        var request = new UploadResumeRequest { OriginalFileName = "large.pdf", Content = new NonSeekable(new byte[5 * 1024 * 1024 + 1]) };
        Assert.False(Assert.Single((await Service().UploadAsync(id, new[] { request }, default))!).Accepted);
        files.Verify(x => x.SaveFileAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact] public async Task LateStorageAcknowledgementAfterCancel_DoesNotStartPersistence_DeletesOnlyItsFile()
    {
        Ready(); using var cancel = new CancellationTokenSource();
        files.Setup(x => x.SaveFileAsync(It.IsAny<Stream>(), ".pdf", It.IsAny<CancellationToken>())).Returns(() =>
        { cancel.Cancel(); return Task.FromResult(new StoredFileResult { StorageKey = "synthetic-owned.pdf", FileHash = "synthetic-hash" }); });
        files.Setup(x => x.DeleteFileAsync("synthetic-owned.pdf", It.Is<CancellationToken>(t => !t.IsCancellationRequested)))
            .Returns(Task.CompletedTask);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service().UploadAsync(id, new[] { Request() }, cancel.Token));
        persistence.VerifyNoOtherCalls();
        files.Verify(x => x.DeleteFileAsync("synthetic-owned.pdf", It.Is<CancellationToken>(t => !t.IsCancellationRequested)), Times.Once);
    }

    [Fact] public async Task LatePersistenceAcknowledgementAfterCancel_RetainsPossiblyCommittedFile()
    {
        Ready(); using var cancel = new CancellationTokenSource();
        persistence.Setup(x => x.CreateResumeAndJobAsync(It.IsAny<Resume>(), It.IsAny<AIProcessingJob>(), It.IsAny<CancellationToken>()))
            .Returns(() => { cancel.Cancel(); return Task.CompletedTask; });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service().UploadAsync(id, new[] { Request() }, cancel.Token));
        persistence.Verify(x => x.CreateResumeAndJobAsync(It.IsAny<Resume>(), It.IsAny<AIProcessingJob>(), It.IsAny<CancellationToken>()), Times.Once);
        files.Verify(x => x.DeleteFileAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact] public async Task MultiFileCancelAfterSecondStorage_PreservesFirstCommittedFileAndNeverRetries()
    {
        Ready(); using var cancel = new CancellationTokenSource(); var saves = 0;
        files.Setup(x => x.SaveFileAsync(It.IsAny<Stream>(), ".pdf", It.IsAny<CancellationToken>())).Returns(() =>
        {
            saves++; if (saves == 2) cancel.Cancel();
            return Task.FromResult(new StoredFileResult { StorageKey = saves == 1 ? "synthetic-first.pdf" : "synthetic-second.pdf", FileHash = "synthetic-hash" });
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service().UploadAsync(id, new[] { Request(), Request() }, cancel.Token));
        Assert.Equal(2, saves);
        persistence.Verify(x => x.CreateResumeAndJobAsync(It.Is<Resume>(r => r.StorageKey == "synthetic-first.pdf"), It.IsAny<AIProcessingJob>(), It.IsAny<CancellationToken>()), Times.Once);
        persistence.Verify(x => x.CreateResumeAndJobAsync(It.Is<Resume>(r => r.StorageKey == "synthetic-second.pdf"), It.IsAny<AIProcessingJob>(), It.IsAny<CancellationToken>()), Times.Never);
        files.Verify(x => x.DeleteFileAsync("synthetic-second.pdf", It.IsAny<CancellationToken>()), Times.Once);
        files.Verify(x => x.DeleteFileAsync("synthetic-first.pdf", It.IsAny<CancellationToken>()), Times.Never);
    }

    private sealed class NonSeekable(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
    }
}

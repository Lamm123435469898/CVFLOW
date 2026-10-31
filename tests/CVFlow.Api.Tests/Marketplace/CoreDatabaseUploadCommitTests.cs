using System.Data.Common;
using System.Text;
using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Jobs;
using CVFlow.Application.Resumes;
using CVFlow.Application.Resumes.Models;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using CVFlow.Infrastructure.Storage;
using CVFlow.Infrastructure.Tests.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.PostgresAcceptance;

public partial class CoreDatabaseAcceptanceTests
{
    private sealed class UploadCommitBoundary(CancellationTokenSource? cancel, bool loseAcknowledgement) : DbTransactionInterceptor
    {
        internal int ActualCommits;
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData data, CancellationToken ct = default)
        {
            ActualCommits++; cancel?.Cancel();
            if (loseAcknowledgement) throw new SyntheticUploadAcknowledgementLost();
            return Task.CompletedTask;
        }
    }
    private sealed class SyntheticUploadAcknowledgementLost : Exception { }
    private sealed class ObservedUploadStorage(string root) : IFileStorage
    {
        private readonly LocalFileStorage inner = new(Options.Create(new StorageSettings { RootPath = root }));
        internal int Deletes;
        internal Func<Task>? AfterSave;
        public async Task<StoredFileResult> SaveFileAsync(Stream input, string extension, CancellationToken ct)
        { var stored = await inner.SaveFileAsync(input, extension, ct); if (AfterSave != null) await AfterSave(); return stored; }
        public Task<Stream> OpenReadAsync(string key, CancellationToken ct) => inner.OpenReadAsync(key, ct);
        public Task DeleteFileAsync(string key, CancellationToken ct) { Deletes++; return inner.DeleteFileAsync(key, ct); }
    }
    private static UploadResumeService UploadService(Guid job, IFileStorage files, IResumePersistence persistence)
    {
        var jobs = new Mock<IJobRepository>(); jobs.Setup(x => x.GetByIdAsync(job, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Job(job, "Synthetic upload commit"));
        return new(jobs.Object, files, persistence, Mock.Of<IJobAccessAuthorizer>(), NullLogger<UploadResumeService>.Instance);
    }
    private static string UploadRoot() => Path.Combine("D:\\CVFlow\\scratch\\core-db-acceptance-evidence", "upload-commit-" + Guid.NewGuid().ToString("N"));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UploadActualCommit_LostOrCanceledAcknowledgement_RetainsCommittedResumeQueueAndFile(bool canceled)
    {
        var job = await SeedJob(); using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token);
        var fault = new UploadCommitBoundary(canceled ? operation : null, loseAcknowledgement: !canceled);
        var options = new DbContextOptionsBuilder<CVFlowDbContext>().UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .AddInterceptors(fault).Options;
        var root = UploadRoot(); var files = new ObservedUploadStorage(root);
        const string content = "%PDF-1.4 SYNTHETIC COMMIT FIXTURE ONLY";
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(content));
        await using (var db = new CVFlowDbContext(options))
        {
            db.Database.SetCommandTimeout(5);
            var work = UploadService(job, files, new ResumePersistence(db)).UploadAsync(job,
                new[] { new UploadResumeRequest { Content = input, OriginalFileName = "synthetic-commit.pdf" } }, operation.Token);
            if (canceled) await Assert.ThrowsAnyAsync<OperationCanceledException>(() => work);
            else
            {
                var receipt = Assert.Single((await work)!);
                Assert.False(receipt.Accepted); Assert.True(receipt.OutcomeUnconfirmed);
                Assert.Null(receipt.ResumeId); Assert.Null(receipt.ProcessingJobId);
            }
        }
        Assert.Equal(1, fault.ActualCommits); Assert.Equal(0, files.Deletes);
        await using var verify = TestConnectionHelper.CreateContext(); verify.Database.SetCommandTimeout(5);
        var resume = Assert.Single(await verify.Resumes.AsNoTracking().Where(x => x.JobId == job).ToListAsync(deadline.Token));
        var queue = Assert.Single(await verify.AIProcessingJobs.AsNoTracking().Where(x => x.EntityId == resume.Id).ToListAsync(deadline.Token));
        Assert.Equal("ProcessResume", queue.JobType); Assert.Equal(AIProcessingJobStatus.Pending, queue.Status);
        Assert.Equal(ResumeParsingStatus.Pending, resume.ParsingStatus); Assert.Single(Directory.GetFiles(root));
        await using var opened = await files.OpenReadAsync(resume.StorageKey, deadline.Token);
        using var reader = new StreamReader(opened); Assert.Equal(content, await reader.ReadToEndAsync(deadline.Token));
        // Synthetic rows and referenced files are retained. This is a provider-boundary
        // acknowledgement fault, not a real lost TCP COMMIT packet or process crash.
    }

    [Fact]
    public async Task UploadJobClosesAfterActualFileSave_KnownPrewriteRejectionRemovesOnlyUnreferencedFile()
    {
        var job = await SeedJob(); var root = UploadRoot(); var files = new ObservedUploadStorage(root);
        var sentinel = Path.Combine(root, "synthetic-unrelated.txt"); await File.WriteAllTextAsync(sentinel, "SYNTHETIC_SENTINEL");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        files.AfterSave = async () =>
        {
            await using var close = TestConnectionHelper.CreateContext(); close.Database.SetCommandTimeout(5);
            Assert.Equal(1, await close.Jobs.Where(x => x.Id == job).ExecuteUpdateAsync(x => x.SetProperty(j => j.Status, JobStatus.Closed), deadline.Token));
        };
        var attemptedResume = Guid.Empty;
        await using (var db = TestConnectionHelper.CreateContext())
        {
            var persistence = new Mock<IResumePersistence>(MockBehavior.Strict);
            persistence.Setup(x => x.CreateResumeAndJobAsync(It.IsAny<Resume>(), It.IsAny<AIProcessingJob>(), It.IsAny<CancellationToken>()))
                .Returns((Resume resume, AIProcessingJob queue, CancellationToken ct) =>
                { attemptedResume = resume.Id; return new ResumePersistence(db).CreateResumeAndJobAsync(resume, queue, ct); });
            using var input = new MemoryStream("%PDF-1.4 SYNTHETIC PREWRITE FIXTURE"u8.ToArray());
            var receipt = Assert.Single((await UploadService(job, files, persistence.Object).UploadAsync(job,
                new[] { new UploadResumeRequest { Content = input, OriginalFileName = "synthetic-prewrite.pdf" } }, deadline.Token))!);
            Assert.False(receipt.Accepted); Assert.False(receipt.OutcomeUnconfirmed);
        }
        Assert.Equal(1, files.Deletes); Assert.Equal(new[] { sentinel }, Directory.GetFiles(root));
        Assert.Equal("SYNTHETIC_SENTINEL", await File.ReadAllTextAsync(sentinel, deadline.Token));
        Assert.NotEqual(Guid.Empty, attemptedResume);
        await using var verify = TestConnectionHelper.CreateContext(); verify.Database.SetCommandTimeout(5);
        Assert.Equal(0, await verify.Resumes.CountAsync(x => x.JobId == job, deadline.Token));
        Assert.Equal(0, await verify.AIProcessingJobs.CountAsync(x => x.EntityId == attemptedResume, deadline.Token));
    }
}

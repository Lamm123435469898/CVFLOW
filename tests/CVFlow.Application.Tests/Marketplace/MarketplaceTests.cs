using System.IO.Compression;
using System.Text;
using System.Text.Json;
using CVFlow.Application.AI;
using CVFlow.Application.AI.Models;
using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Marketplace;
using CVFlow.Application.Resumes;
using CVFlow.Application.Resumes.Models;
using CVFlow.Application.Screening;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Moq;
using Xunit;

namespace CVFlow.Application.Tests.Marketplace;

public sealed class MarketplaceTests
{
    private readonly Guid actorId = Guid.NewGuid();
    private readonly Mock<IMarketplaceStore> store = new(MockBehavior.Strict);
    private readonly Mock<ICurrentUser> actor = new();
    private readonly Mock<IJobAccessAuthorizer> access = new(MockBehavior.Strict);
    private readonly Mock<IFileStorage> files = new(MockBehavior.Strict);
    private readonly Mock<IPrivateCvEvaluator> evaluator = new(MockBehavior.Strict);
    private readonly Mock<IResumeTextExtractor> extractor = new(MockBehavior.Strict);
    private readonly MarketplaceOptions options = new() { Enabled = true, EnableSelfChecks = true };
    private MarketplaceService Service() => new(store.Object, actor.Object, access.Object, files.Object,
        new[] { extractor.Object }, evaluator.Object, options);
    private void Candidate()
    {
        actor.SetupGet(x => x.IsAuthenticated).Returns(true);
        actor.SetupGet(x => x.UserId).Returns(actorId);
        actor.Setup(x => x.IsInRole("Candidate")).Returns(true);
    }
    private static PublicJob Job() => new(Guid.NewGuid(), "Public .NET Job", "Engineering", "Public description", 2, 3,
        DateTimeOffset.UtcNow, new[] { new PublicRequirement(Guid.NewGuid(), "Skills", "C#", true, "required_skill", "equals_normalized", "C#") });
    private PrivateCvCheck Check() => new() { Id = Guid.NewGuid(), UserId = actorId, JobId = Guid.NewGuid(),
        PublicationRevision = 3, FileName = "cv.pdf", StorageKey = "PRIVATE_STORAGE", FileHash = "PRIVATE_HASH",
        ResultJson = JsonSerializer.Serialize(new CvCheckResult("Pass", 80, Array.Empty<RequirementFeedback>())),
        CreatedAt = DateTimeOffset.UtcNow };
    [Fact] public async Task Disabled_FailsBeforeAnyStoreAccess()
    {
        options.Enabled = false;
        var e = await Assert.ThrowsAsync<MarketplaceException>(() => Service().ListAsync(null, 1, default));
        Assert.Equal(503, e.Status); store.VerifyNoOtherCalls();
    }
    [Fact] public async Task RealAuthorizer_CandidateCannotAccessRecruiterJobEvenBeforeMetadata()
    {
        Candidate();
        var metadata = new Mock<IJobAccessMetadataReader>(MockBehavior.Strict);
        var real = new JobAccessAuthorizer(actor.Object, metadata.Object);
        var e = await Assert.ThrowsAsync<CVFlow.Application.Exceptions.RecruitmentAccessException>(() =>
            real.RequireJobAccessAsync(Guid.NewGuid()));
        Assert.Equal(CVFlow.Application.Exceptions.RecruitmentAccessFailure.UnsupportedRole, e.Failure);
        metadata.VerifyNoOtherCalls();
    }
    [Theory]
    [InlineData("closed")]
    [InlineData("stale")]
    [InlineData("different-job")]
    public void ApplicationPolicy_RejectsClosedChangedOrSubstitutedPublication(string scenario)
    {
        var job = Job(); var check = Check();
        check.JobId = job.Id; check.PublicationRevision = job.Revision;
        PublicJob? current = scenario switch
        {
            "closed" => null,
            "stale" => job with { Revision = job.Revision + 1 },
            _ => job with { Id = Guid.NewGuid() }
        };
        Assert.Equal(409, Assert.Throws<MarketplaceException>(() =>
            ApplicationPolicy.RequireCurrentPublication(check, current)).Status);
    }
    [Fact] public void ApplicationPolicy_AcceptsExactCheckedRevision()
    {
        var job = Job(); var check = Check();
        check.JobId = job.Id; check.PublicationRevision = job.Revision;
        ApplicationPolicy.RequireCurrentPublication(check, job);
    }
    [Theory]
    [InlineData(false, false, 401)]
    [InlineData(true, false, 403)]
    public async Task CandidateHistory_DeniesAnonymousAndRecruiter(bool authenticated, bool candidate, int status)
    {
        actor.SetupGet(x => x.IsAuthenticated).Returns(authenticated);
        actor.Setup(x => x.IsInRole("Candidate")).Returns(candidate);
        var e = await Assert.ThrowsAsync<MarketplaceException>(() => Service().ChecksAsync(default));
        Assert.Equal(status, e.Status); store.VerifyNoOtherCalls();
    }
    [Fact] public async Task PrivateHistory_AlwaysUsesTrustedActor_ExcludesStorageAndHash()
    {
        Candidate(); var check = Check();
        store.Setup(x => x.ChecksAsync(actorId, It.IsAny<CancellationToken>())).ReturnsAsync(new[] { check });
        var result = Assert.Single(await Service().ChecksAsync(default));
        var json = JsonSerializer.Serialize(result);
        Assert.DoesNotContain("PRIVATE_STORAGE", json); Assert.DoesNotContain("PRIVATE_HASH", json);
        Assert.DoesNotContain(actorId.ToString(), json);
        store.VerifyAll();
    }
    [Fact] public async Task Apply_WithoutConsent_NeverLoadsCheckOrWrites()
    {
        Candidate();
        var e = await Assert.ThrowsAsync<MarketplaceException>(() => Service().ApplyAsync(Guid.NewGuid(), false, default));
        Assert.Equal(400, e.Status); store.VerifyNoOtherCalls();
    }
    [Fact] public async Task Apply_ForeignCheck_UsesOwnerPredicateAndReturns404()
    {
        Candidate(); var id = Guid.NewGuid();
        store.Setup(x => x.CheckAsync(id, actorId, It.IsAny<CancellationToken>())).ReturnsAsync((PrivateCvCheck?)null);
        var e = await Assert.ThrowsAsync<MarketplaceException>(() => Service().ApplyAsync(id, true, default));
        Assert.Equal(404, e.Status);
        store.Verify(x => x.ApplyAsync(It.IsAny<PrivateCvCheck>(), It.IsAny<CancellationToken>()), Times.Never);
    }
    [Fact] public async Task Apply_OwnedCheckWithConsent_DelegatesExactOwnedRecord()
    {
        Candidate(); var check = Check();
        store.Setup(x => x.CheckAsync(check.Id, actorId, It.IsAny<CancellationToken>())).ReturnsAsync(check);
        store.Setup(x => x.ApplyAsync(check, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApplicationView(Guid.NewGuid(), check.JobId, Guid.NewGuid(), DateTimeOffset.UtcNow));
        Assert.Equal(check.JobId, (await Service().ApplyAsync(check.Id, true, default)).JobId);
        store.VerifyAll();
    }
    [Fact] public async Task CandidateApplications_FilterByTrustedActor()
    {
        Candidate();
        store.Setup(x => x.ApplicationsAsync(actorId, It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<ApplicationView>());
        Assert.Empty(await Service().ApplicationsAsync(default)); store.VerifyAll();
    }
    [Theory]
    [InlineData("publish")]
    [InlineData("unpublish")]
    [InlineData("applications")]
    public async Task RecruiterForeignJob_DeniesBeforeStore(string action)
    {
        var id = Guid.NewGuid();
        access.Setup(x => x.RequireJobAccessAsync(id, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CVFlow.Application.Exceptions.RecruitmentAccessException(CVFlow.Application.Exceptions.RecruitmentAccessFailure.ResourceNotFound));
        var service = Service();
        await Assert.ThrowsAsync<CVFlow.Application.Exceptions.RecruitmentAccessException>(async () =>
        {
            if (action == "publish") await service.PublishAsync(id, default);
            else if (action == "unpublish") await service.UnpublishAsync(id, default);
            else await service.RecruiterApplicationsAsync(id, default);
        });
        store.VerifyNoOtherCalls();
    }
    [Fact] public async Task Clone_UsesTrustedRecruiterActor()
    {
        var id = Guid.NewGuid();
        access.Setup(x => x.RequireRecruitmentActor()).Returns(actorId);
        store.Setup(x => x.CloneAsync(id, actorId, It.IsAny<CancellationToken>())).ReturnsAsync(Guid.NewGuid());
        Assert.NotEqual(Guid.Empty, await Service().CloneAsync(id, default)); store.VerifyAll();
    }
    [Fact] public async Task List_BoundsPageAndSearch()
    {
        store.Setup(x => x.ListAsync(It.Is<string>(s => s.Length == 120), 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PublicJobPage(Array.Empty<PublicJob>(), 1, false));
        await Service().ListAsync(new string('q', 500), -10, default); store.VerifyAll();
    }
    [Fact] public async Task PublicDetail_NotVisible_ReturnsGeneric404()
    {
        var id = Guid.NewGuid();
        store.Setup(x => x.PublicJobAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync((PublicJob?)null);
        Assert.Equal(404, (await Assert.ThrowsAsync<MarketplaceException>(() => Service().GetAsync(id, default))).Status);
    }
    [Fact] public void PublicDto_HasNoPrivateResourceFields()
    {
        var names = typeof(PublicJob).GetProperties().Select(p => p.Name).ToArray();
        Assert.DoesNotContain("CreatedBy", names); Assert.DoesNotContain("UserId", names);
        Assert.DoesNotContain("StorageKey", names); Assert.DoesNotContain("Candidates", names);
        Assert.DoesNotContain("PasswordHash", names);
    }
    [Fact] public async Task Registration_ServerAssignsCandidateAndNormalizesEmail()
    {
        var hasher = new Mock<IPasswordHasher>(MockBehavior.Strict);
        hasher.Setup(x => x.HashPassword("synthetic-password-123")).Returns("SYNTHETIC_HASH");
        store.Setup(x => x.RegisterCandidateAsync(It.Is<User>(u => u.Role == UserRole.Candidate &&
            u.Email == "candidate@example.invalid" && u.PasswordHash == "SYNTHETIC_HASH"), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        Assert.True(await Service().RegisterAsync(" Candidate@Example.Invalid ", "synthetic-password-123", hasher.Object, default));
        store.VerifyAll();
    }
    [Theory]
    [InlineData("bad-email", "long-enough-password")]
    [InlineData("candidate@example.invalid", "short")]
    public async Task Registration_InvalidInput_DoesNotHashOrPersist(string email, string password)
    {
        var hasher = new Mock<IPasswordHasher>(MockBehavior.Strict);
        Assert.Equal(400, (await Assert.ThrowsAsync<MarketplaceException>(() => Service().RegisterAsync(email, password, hasher.Object, default))).Status);
        store.VerifyNoOtherCalls(); hasher.VerifyNoOtherCalls();
    }
    [Fact] public async Task Check_RequiresProviderConsentBeforeAnyDataRead()
    {
        Candidate(); using var content = new MemoryStream();
        Assert.Equal(400, (await Assert.ThrowsAsync<MarketplaceException>(() =>
            Service().CheckAsync(Guid.NewGuid(), content, "cv.pdf", false, default))).Status);
        store.VerifyNoOtherCalls(); evaluator.VerifyNoOtherCalls(); files.VerifyNoOtherCalls();
    }
    [Fact] public async Task Check_DisabledProvider_DoesNotCallProviderOrStorage()
    {
        Candidate(); options.EnableSelfChecks = false; using var content = new MemoryStream();
        Assert.Equal(503, (await Assert.ThrowsAsync<MarketplaceException>(() =>
            Service().CheckAsync(Guid.NewGuid(), content, "cv.pdf", true, default))).Status);
        store.VerifyNoOtherCalls(); evaluator.VerifyNoOtherCalls(); files.VerifyNoOtherCalls();
    }
    [Theory]
    [InlineData(2)]
    [InlineData(240)]
    public async Task Check_Success_PersistsOnlyPrivateRecordWithoutRecruiterSubmission(int stemLength)
    {
        Candidate(); var job = Job();
        store.Setup(x => x.PublicJobAsync(job.Id, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        extractor.Setup(x => x.Supports(".pdf")).Returns(true);
        extractor.Setup(x => x.ExtractTextAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())).ReturnsAsync("C# CV text");
        evaluator.Setup(x => x.EvaluateAsync("C# CV text", job, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CvCheckResult("Pass", 80, Array.Empty<RequirementFeedback>()));
        files.Setup(x => x.SaveFileAsync(It.IsAny<Stream>(), ".pdf", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoredFileResult { StorageKey = "private-key", FileHash = "private-hash" });
        store.Setup(x => x.SaveCheckAsync(It.Is<PrivateCvCheck>(c => c.UserId == actorId && c.JobId == job.Id &&
            c.PublicationRevision == job.Revision && c.StorageKey == "private-key" &&
            c.FileName.Length == Math.Min(stemLength + 4, 200) && c.FileName.EndsWith(".pdf")), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        using var input = new MemoryStream("%PDF-synthetic-content"u8.ToArray());
        var result = await Service().CheckAsync(job.Id, input, new string('c', stemLength) + ".pdf", true, default);
        Assert.Equal(job.Revision, result.PublicationRevision);
        store.Verify(x => x.ApplyAsync(It.IsAny<PrivateCvCheck>(), It.IsAny<CancellationToken>()), Times.Never);
        store.VerifyAll();
    }
    [Theory]
    [InlineData("cv.exe", "%PDF-content")]
    [InlineData("cv.pdf", "not-a-pdf")]
    [InlineData("cv.docx", "not-a-zip")]
    [InlineData("cv.pdf", "")]
    public async Task Upload_RejectsExtensionMismatchMalformedAndEmpty(string name, string bytes)
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(bytes));
        Assert.Equal(400, (await Assert.ThrowsAsync<MarketplaceException>(() => CvUploadGuard.ReadAsync(input, name, default))).Status);
    }
    [Fact] public async Task Upload_RejectsOverLimitBeforeParsing()
    {
        using var input = new MemoryStream(new byte[CvUploadGuard.MaxBytes + 1]);
        Assert.Equal(413, (await Assert.ThrowsAsync<MarketplaceException>(() => CvUploadGuard.ReadAsync(input, "cv.pdf", default))).Status);
    }
    [Fact] public async Task Upload_ValidDocxContainerAndPdf_RewindToZero()
    {
        using var pdf = new MemoryStream("%PDF-synthetic"u8.ToArray());
        using var acceptedPdf = await CvUploadGuard.ReadAsync(pdf, "cv.pdf", default);
        Assert.Equal(0, acceptedPdf.Position);
        using var doc = new MemoryStream();
        using (var zip = new ZipArchive(doc, ZipArchiveMode.Create, true))
        {
            zip.CreateEntry("[Content_Types].xml"); zip.CreateEntry("word/document.xml");
        }
        doc.Position = 0;
        using var acceptedDoc = await CvUploadGuard.ReadAsync(doc, "cv.docx", default);
        Assert.Equal(0, acceptedDoc.Position);
    }
    [Fact] public async Task Upload_CancellationPropagates()
    {
        using var input = new MemoryStream("%PDF-content"u8.ToArray());
        using var canceled = new CancellationTokenSource(); canceled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CvUploadGuard.ReadAsync(input, "cv.pdf", canceled.Token));
    }
    [Fact] public async Task Evaluator_UsesExistingHardFilterAndSemanticScore_WithRealQuote()
    {
        var ai = new Mock<IAIService>();
        ai.Setup(x => x.ExtractCandidateProfileAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(
            new ExtractedCandidateProfileResult("Synthetic", "synthetic@example.invalid", null,
                Array.Empty<CandidateEducation>(), Array.Empty<CandidateExperience>(), new[] { "C#" }));
        var embedding = new Mock<IEmbeddingService>();
        var vector = new float[768]; vector[0] = 1;
        embedding.Setup(x => x.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReadOnlyMemory<float>(vector));
        var engine = new PrivateCvEvaluator(ai.Object, embedding.Object, new ResumeTextChunker(), new HardFilterEngine(), new CandidateScoringEngine());
        var result = await engine.EvaluateAsync("C# developer with API experience.", Job(), default);
        Assert.Equal("Pass", result.HardFilter); Assert.Equal(100m, result.OverallScore);
        Assert.Equal("C# developer with API experience.", Assert.Single(result.Requirements).Evidence);
    }
    [Fact] public async Task Evaluator_HardFailDoesNotCallEmbeddingOrInventScore()
    {
        var ai = new Mock<IAIService>();
        ai.Setup(x => x.ExtractCandidateProfileAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(
            new ExtractedCandidateProfileResult("Synthetic", "synthetic@example.invalid", null,
                Array.Empty<CandidateEducation>(), Array.Empty<CandidateExperience>(), new[] { "Python" }));
        var embedding = new Mock<IEmbeddingService>(MockBehavior.Strict);
        var engine = new PrivateCvEvaluator(ai.Object, embedding.Object, new ResumeTextChunker(), new HardFilterEngine(), new CandidateScoringEngine());
        var result = await engine.EvaluateAsync("Python CV", Job(), default);
        Assert.Equal("Fail", result.HardFilter); Assert.Null(result.OverallScore);
        Assert.Null(Assert.Single(result.Requirements).Evidence); embedding.VerifyNoOtherCalls();
    }
}

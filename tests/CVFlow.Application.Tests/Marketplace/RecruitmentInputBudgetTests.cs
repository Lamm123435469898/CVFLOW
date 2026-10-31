using CVFlow.Application.Auth;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Jobs;
using CVFlow.Application.Jobs.Analysis;
using CVFlow.Application.Jobs.Models;
using CVFlow.Application.Jobs.Requirements;
using CVFlow.Application.Jobs.Requirements.Models;
using CVFlow.Domain.Entities;
using Moq;
using Xunit;

namespace CVFlow.Application.Tests.Marketplace;

public sealed class RecruitmentInputBudgetTests
{
    [Fact]
    public void Description_ExactLimitAccepted_OneOverRejected_WithoutEcho()
    {
        RecruitmentInputLimits.Description(new string('x', 20000), true);
        var error = Assert.Throws<RecruitmentInputException>(() => RecruitmentInputLimits.Description("SYNTHETIC_MARKER" + new string('x', 20000), true));
        Assert.DoesNotContain("SYNTHETIC_MARKER", error.Message);
        Assert.Throws<RecruitmentInputException>(() => RecruitmentInputLimits.Description(" ", true));
        RecruitmentInputLimits.Description(null);
    }

    [Theory]
    [InlineData("count")]
    [InlineData("text")]
    [InlineData("aggregate")]
    [InlineData("rule")]
    [InlineData("category")]
    [InlineData("empty")]
    public void InvalidRequirementBudget_IsRejected(string shape)
    {
        var values = shape switch
        {
            "count" => Enumerable.Range(0, 21).Select(_ => ((string?)"Skills", (string?)"C#", (string?)null)),
            "text" => new[] { ((string?)"Skills", (string?)new string('x', 2001), (string?)null) },
            "aggregate" => Enumerable.Range(0, 11).Select(_ => ((string?)"Skills", (string?)new string('x', 2000), (string?)null)),
            "rule" => new[] { ((string?)"Skills", (string?)"C#", (string?)new string('x', 1001)) },
            "category" => new[] { ((string?)new string('x', 101), (string?)"C#", (string?)null) },
            _ => Array.Empty<(string?, string?, string?)>()
        };
        Assert.Throws<RecruitmentInputException>(() => RecruitmentInputLimits.Requirements(values));
    }

    [Fact]
    public void RequirementBoundaries_AreInclusive_AndNotTruncated()
    {
        RecruitmentInputLimits.Requirements(Enumerable.Range(0, 20).Select(_ => ((string?)"Skills", (string?)"C#", (string?)null)));
        RecruitmentInputLimits.Requirements(new[] { ((string?)new string('c', 100), (string?)new string('x', 2000), (string?)new string('r', 1000)) });
        RecruitmentInputLimits.Requirements(Enumerable.Range(0, 10).Select(_ => ((string?)"S", (string?)new string('x', 1999), (string?)null)));
    }

    [Fact]
    public async Task InvalidCreate_DoesNotPersist_AndStillRequiresActor()
    {
        var access = new Mock<IJobAccessAuthorizer>(MockBehavior.Strict);
        access.Setup(a => a.RequireRecruitmentActor()).Returns(Guid.NewGuid());
        var jobs = new Mock<IJobRepository>(MockBehavior.Strict);
        await Assert.ThrowsAsync<RecruitmentInputException>(() => new JobService(jobs.Object, access.Object)
            .CreateJobAsync(new("Title", null, new string('x', 20001))));
        access.Verify(a => a.RequireRecruitmentActor(), Times.Once);
        jobs.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task InvalidUpdate_DoesNotMutateTrackedJobOrPersist()
    {
        var id = Guid.NewGuid(); var job = new Job(id, "Before") { Description = "Before" };
        var access = new Mock<IJobAccessAuthorizer>();
        var jobs = new Mock<IJobRepository>(MockBehavior.Strict);
        jobs.Setup(j => j.GetByIdAsync(id, default)).ReturnsAsync(job);
        await Assert.ThrowsAsync<RecruitmentInputException>(() => new JobService(jobs.Object, access.Object)
            .UpdateJobAsync(id, new("After", null, new string('x', 20001))));
        Assert.Equal("Before", job.Title); Assert.Equal("Before", job.Description);
        jobs.Verify(j => j.UpdateAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OversizedLegacyJd_CannotEnqueue()
    {
        var id = Guid.NewGuid(); var jobs = new Mock<IJobRepository>();
        jobs.Setup(j => j.GetByIdAsync(id, default)).ReturnsAsync(new Job(id, "Title") { Description = new string('x', 20001) });
        var queue = new Mock<IAIProcessingJobRepository>(MockBehavior.Strict);
        await Assert.ThrowsAsync<RecruitmentInputException>(() => new AnalyzeJobDescriptionService(jobs.Object, queue.Object,
            Mock.Of<IJobAccessAuthorizer>()).AnalyzeJobDescriptionAsync(id));
        queue.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Analyze_ReturnsExistingQueueReceipt_NotTheDiscardedNewId()
    {
        var id = Guid.NewGuid(); var receipt = Guid.NewGuid(); var jobs = new Mock<IJobRepository>();
        jobs.Setup(j => j.GetByIdAsync(id, default)).ReturnsAsync(new Job(id, "Title") { Description = "JD" });
        var queue = new Mock<IAIProcessingJobRepository>(MockBehavior.Strict);
        queue.Setup(q => q.EnqueueJobAnalysisAsync(It.Is<AIProcessingJob>(j => j.EntityId == id), "JD", default)).ReturnsAsync(receipt);
        Assert.Equal(receipt, await new AnalyzeJobDescriptionService(jobs.Object, queue.Object, Mock.Of<IJobAccessAuthorizer>()).AnalyzeJobDescriptionAsync(id));
        queue.Verify(q => q.EnqueueAsync(It.IsAny<AIProcessingJob>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task InvalidManualRequirements_CannotWriteVersion()
    {
        var id = Guid.NewGuid(); var jobs = new Mock<IJobRepository>();
        jobs.Setup(j => j.GetByIdAsync(id, default)).ReturnsAsync(new Job(id, "Title"));
        var persistence = new Mock<IJobRequirementPersistence>(MockBehavior.Strict);
        var service = new JobRequirementService(persistence.Object, jobs.Object, Mock.Of<IJobAccessAuthorizer>());
        var rows = Enumerable.Range(0, 21).Select(_ => new EditJobRequirementInput { Category = "Skills", Requirement = "C#" }).ToList();
        await Assert.ThrowsAsync<RecruitmentInputException>(() => service.SaveEditedVersionAsync(id, 1, rows, default));
        persistence.VerifyNoOtherCalls();
    }
}

using System.Text.Json;
using CVFlow.Application.Auth;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Jobs;
using CVFlow.Application.Jobs.Requirements;
using CVFlow.Application.Jobs.Requirements.Models;
using CVFlow.Application.Screening;
using CVFlow.Domain.Entities;
using Moq;
using Xunit;

namespace CVFlow.Application.Tests.Marketplace;

public sealed class ScreeningBudgetTests
{
    [Fact]
    public void QueuePayload_BoundsCandidateCountAndShape_WithoutEcho()
    {
        var ids = Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).ToList();
        Assert.Equal(ids, ScreeningPayloadValidator.ParseAndValidateCandidateIds(JsonSerializer.Serialize(new { candidateIds = ids })));
        ids.Add(Guid.NewGuid());
        Assert.Throws<ArgumentException>(() => ScreeningPayloadValidator.ParseAndValidateCandidateIds(JsonSerializer.Serialize(new { candidateIds = ids })));
        Assert.Throws<ArgumentException>(() => ScreeningPayloadValidator.ParseAndValidateCandidateIds(new string('x', 16385)));
        Assert.Throws<ArgumentException>(() => ScreeningPayloadValidator.ParseAndValidateCandidateIds(JsonSerializer.Serialize(new { candidateIds = new[] { Guid.Empty } })));
        var e = Assert.Throws<ArgumentException>(() => ScreeningPayloadValidator.ParseAndValidateCandidateIds("{\"candidateIds\":[\"SYNTHETIC_PRIVATE_MARKER\"]}"));
        Assert.DoesNotContain("SYNTHETIC_PRIVATE_MARKER", e.Message);
    }

    [Fact]
    public async Task ExplicitOversizedBatch_IsDeniedBeforeRepositoryReads()
    {
        var jobs = new Mock<IJobRepository>(MockBehavior.Strict); var access = new Mock<IJobAccessAuthorizer>();
        var service = new StartScreeningService(jobs.Object, Mock.Of<IJobRequirementService>(MockBehavior.Strict),
            Mock.Of<ICandidateEligibilityService>(MockBehavior.Strict), Mock.Of<IScreeningRunPersistence>(MockBehavior.Strict), access.Object);
        await Assert.ThrowsAsync<RecruitmentInputException>(() => service.StartScreeningAsync(Guid.NewGuid(), Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToList()));
        access.Verify(a => a.RequireJobAccessAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once); jobs.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(101, 1)]
    [InlineData(1, 21)]
    public async Task OversizedResolvedBatchOrHistoricalCriteria_CannotPersistRun(int candidates, int criteria)
    {
        var id = Guid.NewGuid(); var jobs = new Mock<IJobRepository>(); jobs.Setup(j => j.GetByIdAsync(id, default)).ReturnsAsync(new Job(id, "Synthetic"));
        var reqs = new Mock<IJobRequirementService>(); reqs.Setup(r => r.GetLatestRequirementsAsync(id, default)).ReturnsAsync(new JobRequirementSetDto
        { Version = 1, IsConfirmed = true, Requirements = Enumerable.Range(0, criteria).Select(_ => new JobRequirementDto { Category = "Skills", Requirement = "C#" }).ToList() });
        var eligibility = new Mock<ICandidateEligibilityService>(MockBehavior.Strict);
        if (criteria <= 20) eligibility.Setup(e => e.GetEligibleCandidateIdsAsync(id, default)).ReturnsAsync(Enumerable.Range(0, candidates).Select(_ => Guid.NewGuid()).ToList());
        var persistence = new Mock<IScreeningRunPersistence>(MockBehavior.Strict);
        var service = new StartScreeningService(jobs.Object, reqs.Object, eligibility.Object, persistence.Object, Mock.Of<IJobAccessAuthorizer>());
        await Assert.ThrowsAsync<RecruitmentInputException>(() => service.StartScreeningAsync(id, null));
        persistence.VerifyNoOtherCalls(); if (criteria > 20) eligibility.VerifyNoOtherCalls();
    }
}

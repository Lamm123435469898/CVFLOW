using System;
using System.Linq;
using System.Threading.Tasks;
using CVFlow.Api.Tests.Helpers;
using CVFlow.Application.Auth;
using CVFlow.Application.Exceptions;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Queries;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CVFlow.Api.Tests.Queries;

/// <summary>
/// P0 regression tests: RecruiterReviewQueryService must invoke object-level job-access
/// authorization before any protected candidate data is loaded. Uses EF InMemory (with
/// vector/JSON-compatible mappings via TestCVFlowDbContext) so these run without PostgreSQL;
/// enforcement mechanics, not DB translation, are under test.
/// </summary>
public class RecruiterReviewQueryServiceGuardTests
{
    private static readonly Guid JobId = Guid.NewGuid();
    private static readonly Guid RunId = Guid.NewGuid();
    private static readonly Guid CandidateId = Guid.NewGuid();

    // Per-test-instance database name so seeding and the service under test share one store.
    private readonly string _dbName = Guid.NewGuid().ToString();

    private sealed class StubAuthorizer(bool allow, Guid? authorizedJobId = null) : IJobAccessAuthorizer
    {
        public int Calls;
        private readonly Guid _authorizedJobId = authorizedJobId ?? JobId;
        public Guid RequireRecruitmentActor() => Guid.NewGuid();
        public Task RequireJobAccessAsync(Guid jobId, System.Threading.CancellationToken cancellationToken = default) { Calls++; return Task.CompletedTask; }
        public Task<Guid> RequireRunAccessAsync(Guid runId, System.Threading.CancellationToken cancellationToken = default)
        {
            Calls++;
            if (!allow) throw new RecruitmentAccessException(RecruitmentAccessFailure.ResourceNotFound);
            return Task.FromResult(_authorizedJobId);
        }
        public Task<Guid> RequireInterviewAccessAsync(Guid interviewId, System.Threading.CancellationToken cancellationToken = default) { Calls++; return Task.FromResult(JobId); }
    }

    private TestCVFlowDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseInMemoryDatabase(_dbName)
            .Options);

    private async Task SeedAsync(bool completedRun = false)
    {
        using var ctx = CreateContext();
        ctx.Jobs.Add(new Job(JobId, "Job") { Department = "Dev", Description = "Desc" });
        ctx.Candidates.Add(new Candidate(CandidateId, "Jane Doe", "jane@example.com"));
        ctx.ScreeningRuns.Add(new ScreeningRun(RunId, JobId, 1)
        {
            Status = completedRun ? ScreeningRunStatus.Completed : ScreeningRunStatus.Pending
        });
        ctx.JobRequirements.Add(new JobRequirement(Guid.NewGuid(), JobId, "Skill", "5+ years C#", 1));
        ctx.Resumes.Add(new Resume(Guid.NewGuid(), JobId, CandidateId, "r.pdf", "k", "h"));
        ctx.CandidateScreeningResults.Add(new CandidateScreeningResult(Guid.NewGuid(), RunId, CandidateId, HardFilterStatus.Pass) { OverallScore = 80, Rank = 1 });
        await ctx.SaveChangesAsync();
    }

    [Fact]
    public async Task GetResults_ForeignRun_ThrowsBeforeLoadingCandidateData()
    {
        await SeedAsync();
        var authorizer = new StubAuthorizer(allow: false);
        using var ctx = CreateContext();
        var sut = new RecruiterReviewQueryService(ctx, authorizer);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.GetScreeningResultsAsync(RunId));

        Assert.Equal(1, authorizer.Calls);
        // No candidate/resume/result data was materialized by the query pipeline.
        Assert.Empty(ctx.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetDetail_ForeignRun_ThrowsBeforeLoadingCandidateData()
    {
        await SeedAsync();
        var authorizer = new StubAuthorizer(allow: false);
        using var ctx = CreateContext();
        var sut = new RecruiterReviewQueryService(ctx, authorizer);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.GetScreeningResultDetailAsync(RunId, CandidateId));

        Assert.Equal(1, authorizer.Calls);
        Assert.Empty(ctx.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetResults_AuthorizedRun_ReturnsResults()
    {
        await SeedAsync();
        var authorizer = new StubAuthorizer(allow: true);
        using var ctx = CreateContext();
        var sut = new RecruiterReviewQueryService(ctx, authorizer);

        var results = await sut.GetScreeningResultsAsync(RunId);

        Assert.Equal(1, authorizer.Calls);
        Assert.NotNull(results);
        Assert.Single(results);
        Assert.Equal(CandidateId, results![0].CandidateId);
    }

    [Fact]
    public async Task GetDetail_AuthorizedRun_ReturnsDetailWithPii()
    {
        await SeedAsync();
        var authorizer = new StubAuthorizer(allow: true);
        using var ctx = CreateContext();
        var sut = new RecruiterReviewQueryService(ctx, authorizer);

        var detail = await sut.GetScreeningResultDetailAsync(RunId, CandidateId);

        Assert.Equal(1, authorizer.Calls);
        Assert.NotNull(detail);
        Assert.Equal(CandidateId, detail!.CandidateId);
        Assert.Equal("Jane Doe", detail.FullName);
        Assert.Single(detail.Requirements);
    }

    [Fact]
    public async Task GetDetail_CandidateNotInRun_ReturnsNull_EvenWhenAuthorized()
    {
        // Membership check still applies on the authorized path (F05 regression guard).
        await SeedAsync();
        var authorizer = new StubAuthorizer(allow: true);
        using var ctx = CreateContext();
        var sut = new RecruiterReviewQueryService(ctx, authorizer);

        var detail = await sut.GetScreeningResultDetailAsync(RunId, Guid.NewGuid());

        Assert.Null(detail);
    }

    [Fact]
    public async Task GetResults_RunParentChangedAfterAuthorization_Denies()
    {
        await SeedAsync();
        var authorizer = new StubAuthorizer(allow: true, authorizedJobId: Guid.NewGuid());
        using var ctx = CreateContext();
        var sut = new RecruiterReviewQueryService(ctx, authorizer);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.GetScreeningResultsAsync(RunId));

        Assert.Equal(1, authorizer.Calls);
        Assert.Empty(ctx.ChangeTracker.Entries());
    }

    [Fact]
    public async Task CopilotContext_ForeignRun_DeniesBeforeDatabaseReads()
    {
        var authorizer = new StubAuthorizer(allow: false);
        using var ctx = CreateContext();
        var sut = new CopilotContextQueryService(ctx, authorizer);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.GetContextAsync(RunId, CandidateId));

        Assert.Equal(1, authorizer.Calls);
        Assert.Empty(ctx.ChangeTracker.Entries());
    }

    [Fact]
    public async Task CopilotContext_RunParentChangedAfterAuthorization_Denies()
    {
        await SeedAsync();
        var authorizer = new StubAuthorizer(allow: true, authorizedJobId: Guid.NewGuid());
        using var ctx = CreateContext();
        var sut = new CopilotContextQueryService(ctx, authorizer);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.GetContextAsync(RunId, CandidateId));

        Assert.Equal(1, authorizer.Calls);
        Assert.Empty(ctx.ChangeTracker.Entries());
    }

    [Fact]
    public async Task CopilotContext_CandidateWithoutRunResult_ReturnsGenericNotFound()
    {
        await SeedAsync(completedRun: true);
        var authorizer = new StubAuthorizer(allow: true);
        using var ctx = CreateContext();
        var sut = new CopilotContextQueryService(ctx, authorizer);

        var error = await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.GetContextAsync(RunId, Guid.NewGuid()));

        Assert.Equal(RecruitmentAccessFailure.ResourceNotFound, error.Failure);
        Assert.Equal(1, authorizer.Calls);
    }
}

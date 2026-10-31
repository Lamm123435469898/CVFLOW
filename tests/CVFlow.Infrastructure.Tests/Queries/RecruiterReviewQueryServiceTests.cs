using System;
using System.Linq;
using System.Threading.Tasks;
using CVFlow.Application.Screening.Models;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Queries;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Queries;

[Collection("PostgreSQL Integration")]
public class RecruiterReviewQueryServiceTests : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await Persistence.PostgreSqlTestDatabase.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private CVFlowDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(Persistence.TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .Options;
        return new CVFlowDbContext(options);
    }

    [Fact]
    public async Task GetScreeningResultsAsync_ReturnsResultsInCorrectOrder()
    {
        var jobId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var candPass = Guid.NewGuid();
        var candUnknown = Guid.NewGuid();
        var candFail = Guid.NewGuid();

        using (var ctx = CreateContext())
        {
            ctx.Jobs.Add(new Job(jobId, "Job") { Department = "Dev", Description = "Desc" });
            ctx.Candidates.Add(new Candidate(candPass, "Cand Pass", "pass@b.com"));
            ctx.Candidates.Add(new Candidate(candUnknown, "Cand Unknown", "unknown@b.com"));
            ctx.Candidates.Add(new Candidate(candFail, "Cand Fail", "fail@b.com"));
            await ctx.SaveChangesAsync();

            ctx.ScreeningRuns.Add(new ScreeningRun(runId, jobId, 1));
            
            // Add Resumes
            ctx.Resumes.Add(new Resume(Guid.NewGuid(), jobId, candPass, "r1", "k1", "h1"));
            ctx.Resumes.Add(new Resume(Guid.NewGuid(), jobId, candUnknown, "r2", "k2", "h2"));
            ctx.Resumes.Add(new Resume(Guid.NewGuid(), jobId, candFail, "r3", "k3", "h3"));

            await ctx.SaveChangesAsync();
        }

        using (var ctx = CreateContext())
        {
            // Pass gets Rank 2
            ctx.CandidateScreeningResults.Add(new CandidateScreeningResult(Guid.NewGuid(), runId, candPass, HardFilterStatus.Pass) { OverallScore = 80, Rank = 2 });
            // Unknown gets Rank 1
            ctx.CandidateScreeningResults.Add(new CandidateScreeningResult(Guid.NewGuid(), runId, candUnknown, HardFilterStatus.Unknown) { OverallScore = 90, Rank = 1 });
            // Fail gets no rank
            ctx.CandidateScreeningResults.Add(new CandidateScreeningResult(Guid.NewGuid(), runId, candFail, HardFilterStatus.Fail));

            await ctx.SaveChangesAsync();
        }

        using (var ctx = CreateContext())
        {
            var service = new RecruiterReviewQueryService(ctx, new AllowAllJobAccessAuthorizer { RunJobId = jobId });
            var results = await service.GetScreeningResultsAsync(runId);

            Assert.NotNull(results);
            Assert.Equal(3, results.Count);

            // Ranked 1
            Assert.Equal(candUnknown, results[0].CandidateId);
            Assert.Equal(1, results[0].Rank);

            // Ranked 2
            Assert.Equal(candPass, results[1].CandidateId);
            Assert.Equal(2, results[1].Rank);

            // Unranked Fail
            Assert.Equal(candFail, results[2].CandidateId);
            Assert.Null(results[2].Rank);
        }
    }

    [Fact]
    public async Task GetScreeningResultDetailAsync_ReturnsCorrectDetailWithEvaluationsAndEvidence()
    {
        var jobId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var candId = Guid.NewGuid();
        var req1Id = Guid.NewGuid();
        var req2Id = Guid.NewGuid();
        var req3Id = Guid.NewGuid(); // no evaluation

        using (var ctx = CreateContext())
        {
            ctx.Jobs.Add(new Job(jobId, "Job") { Department = "Dev", Description = "Desc" });
            ctx.Candidates.Add(new Candidate(candId, "Cand", "cand@b.com"));
            await ctx.SaveChangesAsync();

            ctx.ScreeningRuns.Add(new ScreeningRun(runId, jobId, 1));
            ctx.Resumes.Add(new Resume(Guid.NewGuid(), jobId, candId, "r", "k", "h"));
            
            // Requirements for version 1
            var req1 = new JobRequirement(req1Id, jobId, "Cat", "Req 1", 1);
            req1.SetConfiguration(true, null);
            ctx.JobRequirements.Add(req1);

            var req2 = new JobRequirement(req2Id, jobId, "Cat", "Req 2", 1);
            req2.SetConfiguration(false, null);
            ctx.JobRequirements.Add(req2);

            ctx.JobRequirements.Add(new JobRequirement(req3Id, jobId, "Cat", "Req 3", 1));

            await ctx.SaveChangesAsync();
        }

        Guid resultId = Guid.NewGuid();
        using (var ctx = CreateContext())
        {
            ctx.CandidateScreeningResults.Add(new CandidateScreeningResult(resultId, runId, candId, HardFilterStatus.Pass) { OverallScore = 85, Rank = 1 });
            
            ctx.CandidateRequirementEvaluations.Add(new CandidateRequirementEvaluation(Guid.NewGuid(), resultId, req1Id, HardFilterStatus.Pass));
            ctx.CandidateRequirementEvaluations.Add(new CandidateRequirementEvaluation(Guid.NewGuid(), resultId, req2Id, HardFilterStatus.Unknown));

            var ev = new MatchEvidence(Guid.NewGuid(), resultId, req2Id, 0.95, "ev text", "src");
            ev.SetScore(85);
            ctx.MatchEvidence.Add(ev);

            await ctx.SaveChangesAsync();
        }

        using (var ctx = CreateContext())
        {
            var service = new RecruiterReviewQueryService(ctx, new AllowAllJobAccessAuthorizer { RunJobId = jobId });
            var detail = await service.GetScreeningResultDetailAsync(runId, candId);

            Assert.NotNull(detail);
            Assert.Equal(runId, detail.RunId);
            Assert.Equal(candId, detail.CandidateId);
            Assert.Equal(HardFilterStatus.Pass, detail.HardRequirementResult);
            
            Assert.Equal(3, detail.Requirements.Count);

            var r1 = detail.Requirements.First(r => r.JobRequirementId == req1Id);
            Assert.Equal(HardFilterStatus.Pass, r1.HardFilterStatus);
            Assert.Null(r1.Evidence);

            var r2 = detail.Requirements.First(r => r.JobRequirementId == req2Id);
            Assert.Equal(HardFilterStatus.Unknown, r2.HardFilterStatus);
            Assert.NotNull(r2.Evidence);
            Assert.Equal(0.95, r2.Evidence.SemanticSimilarity);
            Assert.Equal(85, r2.Evidence.Score);

            var r3 = detail.Requirements.First(r => r.JobRequirementId == req3Id);
            Assert.Null(r3.HardFilterStatus); // missing evaluation
            Assert.Null(r3.Evidence);
        }
    }
}

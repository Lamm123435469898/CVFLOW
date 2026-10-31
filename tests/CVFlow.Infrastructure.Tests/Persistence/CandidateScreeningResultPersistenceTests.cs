using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence;

[Collection("PostgreSQL Integration")]
public class CandidateScreeningResultPersistenceTests : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await PostgreSqlTestDatabase.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private CVFlowDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .Options;
        return new CVFlowDbContext(options);
    }

    [Theory]
    [InlineData(HardFilterStatus.Pass)]
    [InlineData(HardFilterStatus.Fail)]
    [InlineData(HardFilterStatus.Unknown)]
    public async Task CandidateScreeningResult_EnumRoundTrip(HardFilterStatus status)
    {
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var resultId = Guid.NewGuid();
        var reqId = Guid.NewGuid();

        using (var setupCtx = CreateContext())
        {
            setupCtx.Jobs.Add(new Job(jobId, "Job") { Description = "Desc", Department = "Dept" });
            setupCtx.Candidates.Add(new Candidate(candidateId, "Candidate", "a@b.com"));
            await setupCtx.SaveChangesAsync();

            setupCtx.JobRequirements.Add(new JobRequirement(reqId, jobId, "Cat", "Req"));
            setupCtx.ScreeningRuns.Add(new ScreeningRun(runId, jobId, 1));
            await setupCtx.SaveChangesAsync();
        }

        using (var opCtx = CreateContext())
        {
            var repo = new CVFlow.Infrastructure.Persistence.Repositories.CandidateScreeningResultPersistence(opCtx);
            var result = new CandidateScreeningResult(resultId, runId, candidateId, status);
            var evidence = new[] { new MatchEvidence(Guid.NewGuid(), resultId, reqId, 0.85, "match", "src") };
            await repo.SaveScreeningResultAsync(result, Array.Empty<CandidateRequirementEvaluation>(), evidence);
        }

        using (var verifyCtx = CreateContext())
        {
            var loadedResult = await verifyCtx.CandidateScreeningResults.FindAsync(resultId);
            Assert.NotNull(loadedResult);
            Assert.Equal(status, loadedResult.HardRequirementResult);

            var loadedEvidence = await verifyCtx.MatchEvidence.Where(m => m.ResultId == resultId).ToListAsync();
            Assert.Single(loadedEvidence);
            Assert.Equal(0.85, loadedEvidence[0].SemanticSimilarity);
        }
    }

    [Fact]
    public async Task SaveScreeningResultAsync_IdempotentReplace()
    {
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var resultId = Guid.NewGuid();
        var req1Id = Guid.NewGuid();
        var req2Id = Guid.NewGuid();

        using (var setupCtx = CreateContext())
        {
            setupCtx.Jobs.Add(new Job(jobId, "Job") { Description = "Desc", Department = "Dept" });
            setupCtx.Candidates.Add(new Candidate(candidateId, "Candidate", "a@b.com"));
            await setupCtx.SaveChangesAsync();

            setupCtx.JobRequirements.Add(new JobRequirement(req1Id, jobId, "Cat", "Req1"));
            setupCtx.JobRequirements.Add(new JobRequirement(req2Id, jobId, "Cat", "Req2"));
            setupCtx.ScreeningRuns.Add(new ScreeningRun(runId, jobId, 1));
            await setupCtx.SaveChangesAsync();
        }

        // Attempt 1: R1 = PASS, R2 = FAIL
        using (var opCtx1 = CreateContext())
        {
            var repo1 = new CVFlow.Infrastructure.Persistence.Repositories.CandidateScreeningResultPersistence(opCtx1);
            var result1 = new CandidateScreeningResult(resultId, runId, candidateId, HardFilterStatus.Fail);
            var evals1 = new[] {
                new CandidateRequirementEvaluation(Guid.NewGuid(), resultId, req1Id, HardFilterStatus.Pass),
                new CandidateRequirementEvaluation(Guid.NewGuid(), resultId, req2Id, HardFilterStatus.Fail)
            };
            var evidence1 = Array.Empty<MatchEvidence>();
            await repo1.SaveScreeningResultAsync(result1, evals1, evidence1);
        }

        // Attempt 2 (Retry): R1 = PASS, R2 = UNKNOWN
        using (var opCtx2 = CreateContext())
        {
            var repo2 = new CVFlow.Infrastructure.Persistence.Repositories.CandidateScreeningResultPersistence(opCtx2);
            var result2 = new CandidateScreeningResult(Guid.NewGuid(), runId, candidateId, HardFilterStatus.Unknown);
            result2.OverallScore = 95;
            result2.Rank = 1;
            var evals2 = new[] {
                new CandidateRequirementEvaluation(Guid.NewGuid(), result2.Id, req1Id, HardFilterStatus.Pass),
                new CandidateRequirementEvaluation(Guid.NewGuid(), result2.Id, req2Id, HardFilterStatus.Unknown)
            };
            var evidence2 = new[] { new MatchEvidence(Guid.NewGuid(), result2.Id, req1Id, 0.9, "v2", "src2") };
            
            await repo2.SaveScreeningResultAsync(result2, evals2, evidence2);
        }

        using (var verifyCtx = CreateContext())
        {
            var results = await verifyCtx.CandidateScreeningResults.Where(r => r.RunId == runId && r.CandidateId == candidateId).ToListAsync();
            Assert.Single(results);
            
            var loadedResult = results[0];
            Assert.Equal(resultId, loadedResult.Id);
            Assert.Equal(HardFilterStatus.Unknown, loadedResult.HardRequirementResult);
            Assert.Equal(95m, loadedResult.OverallScore);
            Assert.Equal(1, loadedResult.Rank);

            var evidences = await verifyCtx.MatchEvidence.Where(m => m.ResultId == loadedResult.Id).ToListAsync();
            Assert.Single(evidences);
            Assert.Equal(0.9, evidences[0].SemanticSimilarity);
            Assert.Equal("v2", evidences[0].EvidenceText);

            var loadedEvals = await verifyCtx.CandidateRequirementEvaluations.Where(e => e.CandidateScreeningResultId == loadedResult.Id).ToListAsync();
            Assert.Equal(2, loadedEvals.Count);
            Assert.Contains(loadedEvals, e => e.JobRequirementId == req1Id && e.Status == HardFilterStatus.Pass);
            Assert.Contains(loadedEvals, e => e.JobRequirementId == req2Id && e.Status == HardFilterStatus.Unknown);
            Assert.DoesNotContain(loadedEvals, e => e.Status == HardFilterStatus.Fail); // No stale FAIL row
        }
    }

    [Fact]
    public async Task UpdateRanksAsync_DurableRanking_IsolationAndNoDuplicateRows()
    {
        var jobId = Guid.NewGuid();
        var runAId = Guid.NewGuid();
        var runBId = Guid.NewGuid();

        var candA1 = Guid.NewGuid();
        var candA2 = Guid.NewGuid();
        var candA3 = Guid.NewGuid(); // FAIL candidate
        var candB1 = Guid.NewGuid();

        var reqId = Guid.NewGuid();

        using (var setupCtx = CreateContext())
        {
            setupCtx.Jobs.Add(new Job(jobId, "Job") { Description = "Desc", Department = "Dept" });
            setupCtx.Candidates.Add(new Candidate(candA1, "Cand A1", "a1@b.com"));
            setupCtx.Candidates.Add(new Candidate(candA2, "Cand A2", "a2@b.com"));
            setupCtx.Candidates.Add(new Candidate(candA3, "Cand A3", "a3@b.com"));
            setupCtx.Candidates.Add(new Candidate(candB1, "Cand B1", "b1@b.com"));
            await setupCtx.SaveChangesAsync();

            setupCtx.JobRequirements.Add(new JobRequirement(reqId, jobId, "Cat", "Req"));
            setupCtx.ScreeningRuns.Add(new ScreeningRun(runAId, jobId, 1));
            setupCtx.ScreeningRuns.Add(new ScreeningRun(runBId, jobId, 1));
            await setupCtx.SaveChangesAsync();
        }

        // Save Run A candidates
        using (var opCtx = CreateContext())
        {
            var repo = new CVFlow.Infrastructure.Persistence.Repositories.CandidateScreeningResultPersistence(opCtx);

            var resA1 = new CandidateScreeningResult(Guid.NewGuid(), runAId, candA1, HardFilterStatus.Pass) { OverallScore = 85.00m };
            var evA1 = new MatchEvidence(Guid.NewGuid(), resA1.Id, reqId, 0.85, "text1", "chunk:1");
            evA1.SetScore(85.00m);
            await repo.SaveScreeningResultAsync(resA1, Array.Empty<CandidateRequirementEvaluation>(), new[] { evA1 });

            var resA2 = new CandidateScreeningResult(Guid.NewGuid(), runAId, candA2, HardFilterStatus.Unknown) { OverallScore = 92.50m };
            var evA2 = new MatchEvidence(Guid.NewGuid(), resA2.Id, reqId, 0.925, "text2", "chunk:2");
            evA2.SetScore(92.50m);
            await repo.SaveScreeningResultAsync(resA2, Array.Empty<CandidateRequirementEvaluation>(), new[] { evA2 });

            var resA3 = new CandidateScreeningResult(Guid.NewGuid(), runAId, candA3, HardFilterStatus.Fail) { OverallScore = null };
            await repo.SaveScreeningResultAsync(resA3, Array.Empty<CandidateRequirementEvaluation>(), Array.Empty<MatchEvidence>());

            // Save Run B candidate (has existing rank 1)
            var resB1 = new CandidateScreeningResult(Guid.NewGuid(), runBId, candB1, HardFilterStatus.Pass) { OverallScore = 99.00m, Rank = 1 };
            var evB1 = new MatchEvidence(Guid.NewGuid(), resB1.Id, reqId, 0.99, "textB", "chunk:0");
            evB1.SetScore(99.00m);
            await repo.SaveScreeningResultAsync(resB1, Array.Empty<CandidateRequirementEvaluation>(), new[] { evB1 });
        }

        // Update Ranks for Run A only
        using (var rankCtx = CreateContext())
        {
            var repo = new CVFlow.Infrastructure.Persistence.Repositories.CandidateScreeningResultPersistence(rankCtx);
            var ranks = new Dictionary<Guid, int?>
            {
                [candA2] = 1, // 92.50 gets Rank 1
                [candA1] = 2, // 85.00 gets Rank 2
                [candA3] = null // FAIL gets Rank null
            };

            await repo.UpdateRanksAsync(runAId, ranks);
        }

        // Assert with Fresh DbContext
        using (var verifyCtx = CreateContext())
        {
            var runAResults = await verifyCtx.CandidateScreeningResults
                .Where(r => r.RunId == runAId)
                .ToDictionaryAsync(r => r.CandidateId);

            Assert.Equal(3, runAResults.Count);

            // Candidate A2
            Assert.Equal(1, runAResults[candA2].Rank);
            Assert.Equal(92.50m, runAResults[candA2].OverallScore);
            Assert.Equal(HardFilterStatus.Unknown, runAResults[candA2].HardRequirementResult);

            // Candidate A1
            Assert.Equal(2, runAResults[candA1].Rank);
            Assert.Equal(85.00m, runAResults[candA1].OverallScore);
            Assert.Equal(HardFilterStatus.Pass, runAResults[candA1].HardRequirementResult);

            // Candidate A3 (FAIL)
            Assert.Null(runAResults[candA3].Rank);
            Assert.Null(runAResults[candA3].OverallScore);
            Assert.Equal(HardFilterStatus.Fail, runAResults[candA3].HardRequirementResult);

            // Isolation: Run B candidate is completely untouched
            var runBResult = await verifyCtx.CandidateScreeningResults
                .FirstOrDefaultAsync(r => r.RunId == runBId && r.CandidateId == candB1);

            Assert.NotNull(runBResult);
            Assert.Equal(1, runBResult.Rank);
            Assert.Equal(99.00m, runBResult.OverallScore);

            // MatchEvidence scores durable
            var ev1 = await verifyCtx.MatchEvidence.FirstOrDefaultAsync(m => m.ResultId == runAResults[candA1].Id);
            Assert.NotNull(ev1);
            Assert.Equal(85.00m, ev1.Score);

            var ev2 = await verifyCtx.MatchEvidence.FirstOrDefaultAsync(m => m.ResultId == runAResults[candA2].Id);
            Assert.NotNull(ev2);
            Assert.Equal(92.50m, ev2.Score);
        }

        // Re-ranking is idempotent and does not create duplicate rows
        using (var reRankCtx = CreateContext())
        {
            var repo = new CVFlow.Infrastructure.Persistence.Repositories.CandidateScreeningResultPersistence(reRankCtx);
            var updatedRanks = new Dictionary<Guid, int?>
            {
                [candA1] = 1,
                [candA2] = 2,
                [candA3] = null
            };

            await repo.UpdateRanksAsync(runAId, updatedRanks);
        }

        using (var verifyCtx2 = CreateContext())
        {
            var count = await verifyCtx2.CandidateScreeningResults.CountAsync(r => r.RunId == runAId);
            Assert.Equal(3, count); // No duplicate rows

            var resA1 = await verifyCtx2.CandidateScreeningResults.FirstAsync(r => r.RunId == runAId && r.CandidateId == candA1);
            Assert.Equal(1, resA1.Rank);

            var resA2 = await verifyCtx2.CandidateScreeningResults.FirstAsync(r => r.RunId == runAId && r.CandidateId == candA2);
            Assert.Equal(2, resA2.Rank);
        }
    }
}

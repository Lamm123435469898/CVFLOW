using System;
using System.Threading.Tasks;
using CVFlow.Application.Copilot.Models;
using CVFlow.Application.Exceptions;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Queries;
using CVFlow.Infrastructure.Tests;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence.Queries;

[Collection("PostgreSQL Integration")]
public class CopilotContextQueryServiceIntegrationTests : IAsyncLifetime
{
    private CVFlowDbContext _context = null!;
    private CopilotContextQueryService _sut = null!;
    private AllowAllJobAccessAuthorizer _authorizer = null!;

    public async Task InitializeAsync()
    {
        await PostgreSqlTestDatabase.ResetAsync();
        
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .Options;
        _context = new CVFlowDbContext(options);
        _authorizer = new AllowAllJobAccessAuthorizer();
        _sut = new CopilotContextQueryService(_context, _authorizer);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
    }

    private async Task SeedDataAsync(
        Guid jobId, Guid candidateId, Guid runId, Guid reqId, Guid resultId, Guid resumeId, ScreeningRunStatus runStatus,
        bool includeEvidence = true, HardFilterStatus filterStatus = HardFilterStatus.Pass)
    {
        using var tx = await _context.Database.BeginTransactionAsync();

        var job = new Job(jobId, "Test Job") { Description = "Test", Department = "IT" };
        var candidate = new Candidate(candidateId, "First Last", "test@test.com") { Phone = "1234567890" };
        _context.Jobs.Add(job);
        _context.Candidates.Add(candidate);
        await _context.SaveChangesAsync();

        var req = new JobRequirement(reqId, jobId, "Skill", "C#", version: 1);
        req.SetConfiguration(true, null);
        var run = new ScreeningRun(runId, jobId, 1) { Status = runStatus };
        var resume = new Resume(resumeId, jobId, candidateId, "cv.pdf", "cv.pdf", "hash") 
        { 
            ParsingStatus = ResumeParsingStatus.Parsed, 
            ParsedText = "I know C#" 
        };
        _context.JobRequirements.Add(req);
        _context.ScreeningRuns.Add(run);
        _context.Resumes.Add(resume);
        await _context.SaveChangesAsync();

        var result = new CandidateScreeningResult(resultId, runId, candidateId, filterStatus);
        _context.CandidateScreeningResults.Add(result);
        await _context.SaveChangesAsync();

        var eval = new CandidateRequirementEvaluation(Guid.NewGuid(), resultId, reqId, filterStatus);
        _context.CandidateRequirementEvaluations.Add(eval);

        if (includeEvidence)
        {
            var evidence = new MatchEvidence(Guid.NewGuid(), resultId, reqId, 0.9, "I know C#", "cv.pdf");
            evidence.SetScore(90m);
            _context.MatchEvidence.Add(evidence);
        }

        await _context.SaveChangesAsync();
        await tx.CommitAsync();
    }

    [Fact]
    public async Task GetContextAsync_CompletedRun_ReturnsCorrectContext()
    {
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var reqId = Guid.NewGuid();
        var resultId = Guid.NewGuid();
        var resumeId = Guid.NewGuid();

        await SeedDataAsync(jobId, candidateId, runId, reqId, resultId, resumeId, ScreeningRunStatus.Completed);
        _authorizer.RunJobId = jobId;

        var context = await _sut.GetContextAsync(runId, candidateId);

        context.Should().NotBeNull();
        context.RunId.Should().Be(runId);
        context.JobId.Should().Be(jobId);
        context.RequirementVersion.Should().Be(1);
        context.Candidate.CandidateId.Should().Be(candidateId);
        context.Candidate.ResumeText.Should().Be("I know C#");
        
        context.Requirements.Should().HaveCount(1);
        var req = context.Requirements[0];
        req.JobRequirementId.Should().Be(reqId);
        req.EvaluationStatus.Should().Be(HardFilterStatus.Pass);
        req.Evidence.Should().NotBeNull();
        req.Evidence!.Score.Should().Be(90m);
        req.Evidence!.EvidenceText.Should().Be("I know C#");
    }

    [Fact]
    public async Task GetContextAsync_PendingRun_ThrowsException()
    {
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var runId = Guid.NewGuid();

        await SeedDataAsync(jobId, candidateId, runId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ScreeningRunStatus.Pending);
        _authorizer.RunJobId = jobId;

        await _sut.Invoking(s => s.GetContextAsync(runId, candidateId))
            .Should().ThrowAsync<CopilotContextValidationException>()
            .WithMessage($"ScreeningRun {runId} is not Completed.");
    }
    
    [Fact]
    public async Task GetContextAsync_MissingRun_ThrowsException()
    {
        await _sut.Invoking(s => s.GetContextAsync(Guid.NewGuid(), Guid.NewGuid()))
            .Should().ThrowAsync<CVFlow.Application.Exceptions.RecruitmentAccessException>()
            .Where(ex => ex.Failure == CVFlow.Application.Exceptions.RecruitmentAccessFailure.ResourceNotFound);
    }

    [Fact]
    public async Task GetContextAsync_AmbiguousResume_ThrowsException()
    {
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var resumeId = Guid.NewGuid();

        await SeedDataAsync(jobId, candidateId, runId, Guid.NewGuid(), Guid.NewGuid(), resumeId, ScreeningRunStatus.Completed);
        _authorizer.RunJobId = jobId;

        // Add second parsed resume
        var secondResume = new Resume(Guid.NewGuid(), jobId, candidateId, "cv2.pdf", "cv2.pdf", "hash2") 
        { 
            ParsingStatus = ResumeParsingStatus.Parsed, 
            ParsedText = "Second resume" 
        };
        _context.Resumes.Add(secondResume);
        await _context.SaveChangesAsync();

        await _sut.Invoking(s => s.GetContextAsync(runId, candidateId))
            .Should().ThrowAsync<CopilotContextValidationException>()
            .WithMessage("Ambiguous Resume source*");
    }

    [Fact]
    public async Task GetContextAsync_MissingEvidence_IsHandledCorrectly()
    {
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var reqId = Guid.NewGuid();
        var resultId = Guid.NewGuid();

        await SeedDataAsync(jobId, candidateId, runId, reqId, resultId, Guid.NewGuid(), ScreeningRunStatus.Completed,
            includeEvidence: false, filterStatus: HardFilterStatus.Fail);
        _authorizer.RunJobId = jobId;

        var context = await _sut.GetContextAsync(runId, candidateId);

        var ctxReq = context.Requirements[0];
        ctxReq.EvaluationStatus.Should().Be(HardFilterStatus.Fail);
        ctxReq.Evidence.Should().BeNull(); // Missing evidence is represented honestly
    }
}

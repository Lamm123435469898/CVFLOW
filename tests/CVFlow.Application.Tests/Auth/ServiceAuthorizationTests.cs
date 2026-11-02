using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.AI;
using CVFlow.Application.Auth;
using CVFlow.Application.Copilot.Models;
using CVFlow.Application.Copilot.Services;
using CVFlow.Application.Copilot.Validation;
using CVFlow.Application.Decisions;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Interviews;
using CVFlow.Application.Jobs;
using CVFlow.Application.Jobs.Analysis;
using CVFlow.Application.Jobs.Requirements;
using CVFlow.Application.Jobs.Requirements.Models;
using CVFlow.Application.Resumes;
using CVFlow.Application.Resumes.Models;
using CVFlow.Application.Screening;
using CVFlow.Domain.Enums;
using Moq;
using Xunit;

namespace CVFlow.Application.Tests.Auth;

/// <summary>
/// Production-path authorization regression tests (P0 remediation).
/// Prove that each Job-scoped application service invokes IJobAccessAuthorizer BEFORE
/// any protected read/mutation/side effect, and that approved paths still function.
/// Mock-based: no database required.
/// </summary>
public class ServiceAuthorizationTests
{
    private static readonly Guid JobA = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid JobB = Guid.Parse("30000000-0000-0000-0000-000000000002");
    private static readonly Guid RunA = Guid.Parse("31000000-0000-0000-0000-000000000001");
    private static readonly Guid RunB = Guid.Parse("31000000-0000-0000-0000-000000000002");
    private static readonly Guid InterviewA = Guid.Parse("32000000-0000-0000-0000-000000000001");
    private static readonly Guid Candidate = Guid.Parse("33000000-0000-0000-0000-000000000001");
    private static readonly Guid Actor = Guid.Parse("34000000-0000-0000-0000-000000000001");

    // ─── Fake authorizer ──────────────────────────────────────────────────────

    private sealed class StubAuthorizer : IJobAccessAuthorizer
    {
        public readonly List<string> Calls = new();
        public Func<Guid, string, RecruitmentAccessException?>? OnAccess { get; set; }

        private void Check(Guid resource, string method)
        {
            Calls.Add(method);
            var failure = OnAccess?.Invoke(resource, method);
            if (failure != null) throw failure;
        }

        public Guid RequireRecruitmentActor() { Calls.Add("Actor"); return Actor; }
        public Task RequireJobAccessAsync(Guid jobId, CancellationToken cancellationToken = default) { Check(jobId, "Job"); return Task.CompletedTask; }
        public Task<Guid> RequireRunAccessAsync(Guid runId, CancellationToken cancellationToken = default) { Check(runId, "Run"); return Task.FromResult(JobA); }
        public Task<Guid> RequireInterviewAccessAsync(Guid interviewId, CancellationToken cancellationToken = default) { Check(interviewId, "Interview"); return Task.FromResult(JobA); }
    }

    private static RecruitmentAccessException Denied() =>
        new(RecruitmentAccessFailure.ResourceNotFound);

    private static StubAuthorizer Denying(StubAuthorizer authorizer)
    {
        authorizer.OnAccess = (_, _) => Denied();
        return authorizer;
    }

    // ─── 1. RecruiterCopilotService — authorization before context load and AI call ──

    private static (RecruiterCopilotService Sut, StubAuthorizer Auth, Mock<ICopilotContextQueryService> Ctx, Mock<IAIService> Ai) NewCopilot()
    {
        var auth = new StubAuthorizer();
        var ctx = new Mock<ICopilotContextQueryService>();
        var ai = new Mock<IAIService>();
        var sut = new RecruiterCopilotService(ctx.Object, ai.Object, new Mock<ICopilotCitationValidator>().Object, auth);
        return (sut, auth, ctx, ai);
    }

    [Fact]
    public async Task Copilot_ForeignRun_DeniesBeforeContextLoadAndAiCall()
    {
        var (sut, auth, ctx, ai) = NewCopilot();
        Denying(auth);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.AskAsync(RunB, Candidate, "strengths?"));

        Assert.Equal(new[] { "Run" }, auth.Calls);
        ctx.Verify(c => c.GetContextAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        ai.Verify(a => a.GenerateCopilotResponseAsync(It.IsAny<CopilotPromptContext>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Copilot_AuthorizedRun_LoadsContextAndCallsAi()
    {
        var (sut, auth, ctx, ai) = NewCopilot();
        var context = new CopilotPromptContext(
            RunId: RunA, JobId: JobA, RequirementVersion: 1,
            Candidate: new CopilotCandidateContext(Candidate, "Jane", "CV text"),
            Requirements: Array.Empty<CopilotRequirementContext>(),
            OverallScore: 80m, Rank: 1, HardRequirementResult: HardFilterStatus.Pass);
        ctx.Setup(c => c.GetContextAsync(RunA, Candidate, It.IsAny<CancellationToken>())).ReturnsAsync(context);
        ai.Setup(a => a.GenerateCopilotResponseAsync(context, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CopilotAnalysisResult("ok", Array.Empty<string>(), Array.Empty<string>(), Array.Empty<CopilotCitationDto>(), Array.Empty<string>(), "Standard"));

        var result = await sut.AskAsync(RunA, Candidate, "q");

        Assert.Equal(new[] { "Run" }, auth.Calls);
        Assert.Equal("Fallback", result.ContextCoverage); // Authorized provider call does not make uncited prose factual.
        Assert.DoesNotContain("ok", result.Answer);
        ai.Verify(a => a.GenerateCopilotResponseAsync(context, It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ─── 2. AnalyzeJobDescriptionService — authorization before JD read and enqueue ──

    private static (AnalyzeJobDescriptionService Sut, StubAuthorizer Auth, Mock<IJobRepository> Repo, Mock<IAIProcessingJobRepository> Queue) NewAnalyze()
    {
        var auth = new StubAuthorizer();
        var repo = new Mock<IJobRepository>();
        var queue = new Mock<IAIProcessingJobRepository>();
        var sut = new AnalyzeJobDescriptionService(repo.Object, queue.Object, auth);
        return (sut, auth, repo, queue);
    }

    [Fact]
    public async Task Analyze_ForeignJob_DeniesBeforeJobReadAndEnqueue()
    {
        var (sut, auth, repo, queue) = NewAnalyze();
        Denying(auth);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.AnalyzeJobDescriptionAsync(JobB));

        Assert.Equal(new[] { "Job" }, auth.Calls);
        repo.Verify(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        queue.Verify(q => q.EnqueueAsync(It.IsAny<Domain.Entities.AIProcessingJob>(), It.IsAny<CancellationToken>()), Times.Never);
        queue.Verify(q => q.EnqueueJobAnalysisAsync(It.IsAny<Domain.Entities.AIProcessingJob>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Analyze_AuthorizedJob_Enqueues()
    {
        var (sut, auth, repo, queue) = NewAnalyze();
        repo.Setup(r => r.GetByIdAsync(JobA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Domain.Entities.Job(JobA, "J") { Description = "desc" });
        queue.Setup(q => q.EnqueueJobAnalysisAsync(It.IsAny<Domain.Entities.AIProcessingJob>(), "desc", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Domain.Entities.AIProcessingJob j, string _, CancellationToken _) => j.Id);

        var processingJobId = await sut.AnalyzeJobDescriptionAsync(JobA);

        Assert.Equal(new[] { "Job" }, auth.Calls);
        Assert.NotNull(processingJobId);
        queue.Verify(q => q.EnqueueJobAnalysisAsync(It.IsAny<Domain.Entities.AIProcessingJob>(), "desc", It.IsAny<CancellationToken>()), Times.Once);
    }

    // ─── 3. JobRequirementService — authorization before requirement reads/writes ──

    private static (JobRequirementService Sut, StubAuthorizer Auth, Mock<IJobRequirementPersistence> Persistence) NewRequirements()
    {
        var auth = new StubAuthorizer();
        var persistence = new Mock<IJobRequirementPersistence>();
        var repo = new Mock<IJobRepository>();
        repo.Setup(r => r.GetByIdAsync(JobA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Domain.Entities.Job(JobA, "J"));
        repo.Setup(r => r.GetByIdAsync(JobB, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Domain.Entities.Job(JobB, "J"));
        var sut = new JobRequirementService(persistence.Object, repo.Object, auth);
        return (sut, auth, persistence);
    }

    [Fact]
    public async Task Requirements_Get_ForeignJob_DeniesBeforeRead()
    {
        var (sut, auth, persistence) = NewRequirements();
        Denying(auth);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.GetLatestRequirementsAsync(JobB, CancellationToken.None));

        Assert.Equal(new[] { "Job" }, auth.Calls);
        persistence.Verify(p => p.GetLatestRequirementsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Requirements_Edit_ForeignJob_DeniesBeforeWrite()
    {
        var (sut, auth, persistence) = NewRequirements();
        Denying(auth);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.SaveEditedVersionAsync(JobB, 1, new List<EditJobRequirementInput> { new() }, CancellationToken.None));

        Assert.Equal(new[] { "Job" }, auth.Calls);
        persistence.Verify(p => p.SaveEditedVersionAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<IReadOnlyList<Domain.Entities.JobRequirement>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Requirements_Confirm_ForeignJob_DeniesBeforeWrite()
    {
        var (sut, auth, persistence) = NewRequirements();
        Denying(auth);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.ConfirmVersionAsync(JobB, 1, CancellationToken.None));

        Assert.Equal(new[] { "Job" }, auth.Calls);
        persistence.Verify(p => p.ConfirmVersionAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Requirements_GetByVersion_ForeignJob_DeniesBeforeRead()
    {
        var (sut, auth, persistence) = NewRequirements();
        Denying(auth);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.GetRequirementsByVersionAsync(JobB, 1));

        Assert.Equal(new[] { "Job" }, auth.Calls);
        persistence.Verify(p => p.GetRequirementsByVersionAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ─── 4. StartScreeningService — authorization before job/requirements/eligibility ──

    private static (StartScreeningService Sut, StubAuthorizer Auth, Mock<IJobRepository> Repo, Mock<ICandidateEligibilityService> Eligibility, Mock<IScreeningRunPersistence> Persistence) NewScreening()
    {
        var auth = new StubAuthorizer();
        var repo = new Mock<IJobRepository>();
        var eligibility = new Mock<ICandidateEligibilityService>();
        var persistence = new Mock<IScreeningRunPersistence>();
        var requirements = new Mock<IJobRequirementService>();
        var sut = new StartScreeningService(repo.Object, requirements.Object, eligibility.Object, persistence.Object, auth);
        return (sut, auth, repo, eligibility, persistence);
    }

    [Fact]
    public async Task StartScreening_ForeignJob_DeniesBeforeReadsAndRunCreation()
    {
        var (sut, auth, repo, eligibility, persistence) = NewScreening();
        Denying(auth);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.StartScreeningAsync(JobB, null));

        Assert.Equal(new[] { "Job" }, auth.Calls);
        repo.Verify(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        eligibility.Verify(e => e.GetEligibleCandidateIdsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        persistence.Verify(p => p.SaveScreeningRunAndJobAsync(It.IsAny<Domain.Entities.ScreeningRun>(), It.IsAny<Domain.Entities.AIProcessingJob>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ─── 5. UploadResumeService — authorization before file storage and persistence ──

    [Fact]
    public async Task Upload_ForeignJob_DeniesBeforeStorageAndPersistence()
    {
        var auth = new StubAuthorizer();
        Denying(auth);
        var storage = new Mock<IFileStorage>();
        var persistence = new Mock<IResumePersistence>();
        var repo = new Mock<IJobRepository>();
        var sut = new UploadResumeService(repo.Object, storage.Object, persistence.Object, auth,
            new Microsoft.Extensions.Logging.Abstractions.NullLogger<UploadResumeService>());

        var request = new UploadResumeRequest { Content = new MemoryStream(new byte[] { 1, 2, 3 }), OriginalFileName = "cv.pdf" };

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.UploadAsync(JobB, new[] { request }, CancellationToken.None));

        Assert.Equal(new[] { "Job" }, auth.Calls);
        storage.Verify(s => s.SaveFileAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        persistence.Verify(p => p.CreateResumeAndJobAsync(It.IsAny<Domain.Entities.Resume>(), It.IsAny<Domain.Entities.AIProcessingJob>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ─── 6. CandidateDecisionService — authorization before eligibility read and write ──

    [Fact]
    public async Task Decision_ForeignJob_DeniesBeforeEligibilityReadAndWrite()
    {
        var auth = new StubAuthorizer();
        Denying(auth);
        var persistence = new Mock<ICandidateDecisionPersistence>();
        var sut = new CandidateDecisionService(persistence.Object, auth);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.RecordDecisionAsync(JobB, Candidate, DecisionType.Shortlist, "{}", null, CancellationToken.None));

        Assert.Equal(new[] { "Actor", "Job" }, auth.Calls);
        persistence.Verify(p => p.HasCandidateBeenScreenedForJobAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        persistence.Verify(p => p.RecordDecisionAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<DecisionType>(), It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Decision_AuthorizedJob_RecordsDecision()
    {
        var auth = new StubAuthorizer();
        var persistence = new Mock<ICandidateDecisionPersistence>();
        persistence.Setup(p => p.HasCandidateBeenScreenedForJobAsync(JobA, Candidate, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        persistence.Setup(p => p.RecordDecisionAsync(JobA, Candidate, Actor, DecisionType.Shortlist, It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Domain.Entities.CandidateDecision(Guid.NewGuid(), Candidate, JobA, Actor, DecisionType.Shortlist, "{}"));

        var sut = new CandidateDecisionService(persistence.Object, auth);
        var decisionId = await sut.RecordDecisionAsync(JobA, Candidate, DecisionType.Shortlist, "{}", null, CancellationToken.None);

        Assert.Equal(new[] { "Actor", "Job" }, auth.Calls);
        Assert.NotEqual(Guid.Empty, decisionId);
    }

    // ─── 7. InterviewApplicationService — authorization before decision read / approval ──

    [Fact]
    public async Task InterviewCreate_ForeignJob_DeniesBeforeDecisionReadAndCreation()
    {
        var auth = new StubAuthorizer();
        Denying(auth);
        var decisions = new Mock<ICandidateDecisionPersistence>();
        var interviews = new Mock<IInterviewPersistence>();
        var sut = new InterviewApplicationService(interviews.Object, decisions.Object, new Mock<IInterviewTokenService>().Object, auth);

        var slots = new List<ProposedSlotDto>
        {
            new() { StartTime = DateTimeOffset.UtcNow, EndTime = DateTimeOffset.UtcNow.AddHours(1) }
        };
        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.CreateInterviewAsync(JobB, Candidate, slots, CancellationToken.None));

        Assert.Equal(new[] { "Actor", "Job" }, auth.Calls);
        decisions.Verify(d => d.GetLatestDecisionAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        interviews.Verify(i => i.CreateInterviewAsync(It.IsAny<Domain.Entities.Interview>(), It.IsAny<List<Domain.Entities.InterviewSlot>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task InterviewApprove_ForeignInterview_DeniesBeforeLookupAndOutboxWrite()
    {
        var auth = new StubAuthorizer();
        Denying(auth);
        var interviews = new Mock<IInterviewPersistence>();
        var sut = new InterviewApplicationService(interviews.Object, new Mock<ICandidateDecisionPersistence>().Object, new Mock<IInterviewTokenService>().Object, auth);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.ApproveInterviewAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal(new[] { "Interview" }, auth.Calls);
        interviews.Verify(i => i.GetInterviewAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        interviews.Verify(i => i.ApproveInterviewAsync(It.IsAny<Guid>(), It.IsAny<Domain.Entities.InterviewOutbox>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task InterviewApprove_Authorized_StillApproves()
    {
        var auth = new StubAuthorizer();
        var interview = new Domain.Entities.Interview(Guid.NewGuid(), Candidate, JobA, Actor);
        var interviews = new Mock<IInterviewPersistence>();
        interviews.Setup(i => i.GetInterviewAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(interview);

        var sut = new InterviewApplicationService(interviews.Object, new Mock<ICandidateDecisionPersistence>().Object, new Mock<IInterviewTokenService>().Object, auth);
        await sut.ApproveInterviewAsync(interview.Id, CancellationToken.None);

        Assert.Equal(new[] { "Interview" }, auth.Calls);
        interviews.Verify(i => i.ApproveInterviewAsync(interview.Id, It.IsAny<Domain.Entities.InterviewOutbox>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task InterviewApprove_ParentChangedAfterAuthorization_DeniesBeforeNoOp()
    {
        var auth = new StubAuthorizer();
        var interview = new Domain.Entities.Interview(Guid.NewGuid(), Candidate, JobB, Actor);
        interview.Approve();
        var interviews = new Mock<IInterviewPersistence>();
        interviews.Setup(i => i.GetInterviewAsync(interview.Id, It.IsAny<CancellationToken>())).ReturnsAsync(interview);
        var sut = new InterviewApplicationService(interviews.Object, new Mock<ICandidateDecisionPersistence>().Object,
            new Mock<IInterviewTokenService>().Object, auth);

        await Assert.ThrowsAsync<RecruitmentAccessException>(
            () => sut.ApproveInterviewAsync(interview.Id, CancellationToken.None));

        Assert.Equal(new[] { "Interview" }, auth.Calls);
        interviews.Verify(i => i.ApproveInterviewAsync(It.IsAny<Guid>(), It.IsAny<Domain.Entities.InterviewOutbox>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task InterviewCreate_UsesAuthenticatedActorForAttribution()
    {
        var auth = new StubAuthorizer();
        var decisions = new Mock<ICandidateDecisionPersistence>();
        var interviews = new Mock<IInterviewPersistence>();
        var candidateDecision = new Domain.Entities.CandidateDecision(
            Guid.NewGuid(), Candidate, JobA, Actor, DecisionType.Shortlist, "{}");
        decisions.Setup(d => d.GetLatestDecisionAsync(JobA, Candidate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidateDecision);
        Domain.Entities.Interview? capturedInterview = null;
        interviews.Setup(i => i.CreateInterviewAsync(
                It.IsAny<Domain.Entities.Interview>(), It.IsAny<List<Domain.Entities.InterviewSlot>>(), It.IsAny<CancellationToken>()))
            .Callback<Domain.Entities.Interview, List<Domain.Entities.InterviewSlot>, CancellationToken>((interview, _, _) => capturedInterview = interview)
            .ReturnsAsync((Domain.Entities.Interview interview, List<Domain.Entities.InterviewSlot> _, CancellationToken _) => interview);
        var sut = new InterviewApplicationService(interviews.Object, decisions.Object, new Mock<IInterviewTokenService>().Object, auth);
        var slots = new List<ProposedSlotDto>
        {
            new() { StartTime = DateTimeOffset.UtcNow, EndTime = DateTimeOffset.UtcNow.AddHours(1) }
        };

        await sut.CreateInterviewAsync(JobA, Candidate, slots, CancellationToken.None);

        Assert.NotNull(capturedInterview);
        Assert.Equal(Actor, capturedInterview!.CreatedBy);
        Assert.Equal(new[] { "Actor", "Job" }, auth.Calls);
    }
}

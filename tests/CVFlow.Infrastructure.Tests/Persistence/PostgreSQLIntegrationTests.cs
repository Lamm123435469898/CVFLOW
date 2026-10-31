using CVFlow.Application.AI.Models;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence;

/// <summary>
/// PostgreSQL integration tests. Runs sequentially (no parallelism) to prevent
/// cross-test row interference on the shared cvflow_test database.
/// Each test gets a clean database state via IAsyncLifetime.InitializeAsync().
/// Concurrency within each test (Task.WhenAll) is still real concurrency.
/// </summary>
[Collection("PostgreSQL Integration")]
public class PostgreSQLIntegrationTests : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        // Reset all application data before each test.
        // Ensures no row from a previous test or run can be claimed or interfere.
        await PostgreSqlTestDatabase.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private CVFlowDbContext CreateContext()
    {
        // Reuse the single shared NpgsqlDataSource — prevents ManyServiceProvidersCreatedWarning
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .Options;

        return new CVFlowDbContext(options);
    }

    [Fact]
    public async Task TwoWorkers_CannotClaimSameProcessingJob()
    {
        using var context = CreateContext();
        var repo1 = new AIProcessingJobRepository(context);
        var repo2 = new AIProcessingJobRepository(context);

        var job = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Job, Guid.NewGuid(), "AnalyzeJobDescription", "{}");
        await repo1.EnqueueAsync(job, CancellationToken.None);

        var token1 = "token1";
        var token2 = "token2";

        var claimed1 = await repo1.ClaimNextJobAsync("AnalyzeJobDescription", "Job", token1, CancellationToken.None);
        var claimed2 = await repo2.ClaimNextJobAsync("AnalyzeJobDescription", "Job", token2, CancellationToken.None);

        Assert.NotNull(claimed1);
        Assert.Equal(job.Id, claimed1.Id);
        Assert.Null(claimed2); // Second worker should get nothing because SKIP LOCKED prevents it
    }

    [Fact]
    public async Task ConcurrentFinalization_GetsDifferentVersions()
    {
        // Arrange — each worker gets its OWN DbContext and repository instance.
        // Sharing a single context between concurrent operations that each open
        // their own transaction causes: "connection already in a transaction".
        using var setupContext = CreateContext();
        var aiRepo = new AIProcessingJobRepository(setupContext);

        var jobId = Guid.NewGuid();
        var domainJob = new Job(jobId, "Test Job");
        setupContext.Jobs.Add(domainJob);
        await setupContext.SaveChangesAsync();

        var aiJob1 = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Job, jobId, "AnalyzeJobDescription", "{}");
        var aiJob2 = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Job, jobId, "AnalyzeJobDescription", "{}");

        await aiRepo.EnqueueAsync(aiJob1, CancellationToken.None);
        await aiRepo.EnqueueAsync(aiJob2, CancellationToken.None);

        await aiRepo.ClaimNextJobAsync("AnalyzeJobDescription", "Job", "t1", CancellationToken.None);
        await aiRepo.ClaimNextJobAsync("AnalyzeJobDescription", "Job", "t2", CancellationToken.None);

        var reqs1 = new List<ExtractedJobRequirementDto> { new ExtractedJobRequirementDto("Cat", "Req1", false) };
        var reqs2 = new List<ExtractedJobRequirementDto> { new ExtractedJobRequirementDto("Cat", "Req2", false) };

        // Act — Worker A and Worker B each own a separate context + repo
        var t1 = Task.Run(async () =>
        {
            using var ctxA = CreateContext();
            var repoA = new JobRequirementPersistence(ctxA);
            await repoA.CompleteJobAndSaveRequirementsAsync(aiJob1.Id, jobId, "t1", null, reqs1, CancellationToken.None);
        });

        var t2 = Task.Run(async () =>
        {
            using var ctxB = CreateContext();
            var repoB = new JobRequirementPersistence(ctxB);
            await repoB.CompleteJobAndSaveRequirementsAsync(aiJob2.Id, jobId, "t2", null, reqs2, CancellationToken.None);
        });

        await Task.WhenAll(t1, t2);

        // Assert — each worker created a distinct version
        using var readContext = CreateContext();
        var savedReqs = await readContext.JobRequirements.Where(r => r.JobId == jobId).ToListAsync();
        Assert.Equal(2, savedReqs.Count);
        Assert.NotEqual(savedReqs[0].Version, savedReqs[1].Version);
    }

    [Fact]
    public async Task LostClaimToken_RollsBackRequirements()
    {
        // Arrange
        using var context = CreateContext();
        var aiRepo = new AIProcessingJobRepository(context);
        var reqRepo = new JobRequirementPersistence(context);

        var jobId = Guid.NewGuid();
        var domainJob = new Job(jobId, "Test Job");
        context.Jobs.Add(domainJob);
        await context.SaveChangesAsync();

        // Enqueue and claim with token "t1"
        var aiJob = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Job, jobId, "AnalyzeJobDescription", "{}");
        await aiRepo.EnqueueAsync(aiJob, CancellationToken.None);
        await aiRepo.ClaimNextJobAsync("AnalyzeJobDescription", "Job", "t1", CancellationToken.None);

        var reqs = new List<ExtractedJobRequirementDto> { new ExtractedJobRequirementDto("Cat", "Req1", false) };

        // Act — finalize with WRONG token; CompleteJobAndSaveRequirementsAsync rolls back silently
        // (rowsAffected == 0, so it returns without committing — no exception is thrown)
        await reqRepo.CompleteJobAndSaveRequirementsAsync(aiJob.Id, jobId, "wrong-token", null, reqs, CancellationToken.None);

        // Assert — verify via fresh context (avoids EF change tracker cache)
        using var readContext = CreateContext();
        var savedReqs = await readContext.JobRequirements
            .Where(r => r.JobId == jobId)
            .ToListAsync();
        Assert.Empty(savedReqs); // Requirements must NOT have been committed

        // Job must remain in Processing state (the wrong-token attempt does NOT
        // change the job status; only FailJobAsync / RecoverStaleJobsAsync can do that)
        var dbAiJob = await readContext.AIProcessingJobs.FindAsync(aiJob.Id);
        Assert.Equal(AIProcessingJobStatus.Processing, dbAiJob!.Status);
    }

    [Fact]
    public async Task StaleRecovery_FollowsRetryBoundary()
    {
        var aiJobId = Guid.NewGuid();

        // Arrange initial job
        using (var context = CreateContext())
        {
            var aiRepo = new AIProcessingJobRepository(context);
            var aiJob = new AIProcessingJob(aiJobId, AIProcessingEntityType.Job, Guid.NewGuid(), "AnalyzeJobDescription", "{}");
            await aiRepo.EnqueueAsync(aiJob, CancellationToken.None);
        }

        // Context 1: Claim
        using (var context = CreateContext())
        {
            var repo = new AIProcessingJobRepository(context);
            await repo.ClaimNextJobAsync("AnalyzeJobDescription", "Job", "t1", CancellationToken.None);
        }

        // Context 2: Make stale
        using (var context = CreateContext())
        {
            var dbJob = await context.AIProcessingJobs.FindAsync(aiJobId);
            dbJob!.ClaimedAt = DateTimeOffset.UtcNow.AddMinutes(-15);
            await context.SaveChangesAsync();
        }

        // Context 3: Recover 1
        using (var context = CreateContext())
        {
            var repo = new AIProcessingJobRepository(context);
            await repo.RecoverStaleJobsAsync(CancellationToken.None);
        }

        // Context 4: Assert Pending + RetryCount = 1
        using (var context = CreateContext())
        {
            var dbJob = await context.AIProcessingJobs.FindAsync(aiJobId);
            Assert.Equal(AIProcessingJobStatus.Pending, dbJob!.Status);
            Assert.Equal(1, dbJob.RetryCount);
        }

        // Context 5: Claim
        using (var context = CreateContext())
        {
            var repo = new AIProcessingJobRepository(context);
            await repo.ClaimNextJobAsync("AnalyzeJobDescription", "Job", "t2", CancellationToken.None);
        }

        // Context 6: Make stale and prepare for exhaustion
        using (var context = CreateContext())
        {
            var dbJob = await context.AIProcessingJobs.FindAsync(aiJobId);
            dbJob!.ClaimedAt = DateTimeOffset.UtcNow.AddMinutes(-15);
            dbJob.RetryCount = 2; // Setup exhaustion condition
            await context.SaveChangesAsync();
        }

        // Diagnostic Context before final recovery
        using (var context = CreateContext())
        {
            var dbJob = await context.AIProcessingJobs.FindAsync(aiJobId);
            Assert.Equal(AIProcessingJobStatus.Processing, dbJob!.Status);
            Assert.Equal(2, dbJob.RetryCount);
            Assert.Equal(3, dbJob.MaxRetries);
            Assert.NotNull(dbJob.ClaimedAt);
            Assert.True(dbJob.ClaimedAt < DateTimeOffset.UtcNow.AddMinutes(-10));
            Assert.NotNull(dbJob.ClaimToken);
        }

        // Context 7: Recover 2 (Retry 3 -> DLQ)
        using (var context = CreateContext())
        {
            var repo = new AIProcessingJobRepository(context);
            await repo.RecoverStaleJobsAsync(CancellationToken.None);
        }

        // Context 8: Assert DLQ
        using (var context = CreateContext())
        {
            var dbJob = await context.AIProcessingJobs.FindAsync(aiJobId);
            Assert.Equal(AIProcessingJobStatus.DLQ, dbJob!.Status);
            Assert.Equal(3, dbJob.RetryCount);
            Assert.Null(dbJob.ClaimToken);
            Assert.Null(dbJob.ClaimedAt);
        }
    }
    [Fact]
    public async Task Task009A_Resume_WithValidJobId_Persists()
    {
        using var context = CreateContext();
        
        var jobId = Guid.NewGuid();
        var domainJob = new Job(jobId, "Test Job");
        context.Jobs.Add(domainJob);
        await context.SaveChangesAsync();

        var resume = new Resume(Guid.NewGuid(), jobId, null, "test.pdf", "storageKey", "hash");
        context.Resumes.Add(resume);
        await context.SaveChangesAsync();

        var dbResume = await context.Resumes.FindAsync(resume.Id);
        Assert.NotNull(dbResume);
        Assert.Equal(jobId, dbResume.JobId);
        Assert.Null(dbResume.CandidateId);
    }

    [Fact]
    public async Task Task009A_Resume_WithInvalidJobId_ViolatesForeignKey()
    {
        using var context = CreateContext();
        
        var invalidJobId = Guid.NewGuid();
        var resume = new Resume(Guid.NewGuid(), invalidJobId, null, "test.pdf", "storageKey", "hash");
        context.Resumes.Add(resume);

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Task009A_DeleteJob_WithReferencedResume_IsRestricted()
    {
        using var context = CreateContext();
        
        var jobId = Guid.NewGuid();
        var domainJob = new Job(jobId, "Test Job");
        context.Jobs.Add(domainJob);
        await context.SaveChangesAsync();

        var resume = new Resume(Guid.NewGuid(), jobId, null, "test.pdf", "storageKey", "hash");
        context.Resumes.Add(resume);
        await context.SaveChangesAsync();

        await Assert.ThrowsAsync<PostgresException>(async () => 
            await context.Jobs.Where(j => j.Id == jobId).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task Task009A_ResumeAndProcessResumeJob_CommitAtomically_WithJobId()
    {
        using var context = CreateContext();
        var persistence = new ResumePersistence(context);

        var jobId = Guid.NewGuid();
        var domainJob = new Job(jobId, "Test Job");
        context.Jobs.Add(domainJob);
        await context.SaveChangesAsync();

        var resume = new Resume(Guid.NewGuid(), jobId, null, "test.pdf", "storageKey", "hash");
        var job = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Resume, resume.Id, CVFlow.Domain.Constants.AIJobTypes.ProcessResume, "{}");

        await persistence.CreateResumeAndJobAsync(resume, job, CancellationToken.None);

        var dbResume = await context.Resumes.FindAsync(resume.Id);
        var dbJob = await context.AIProcessingJobs.FindAsync(job.Id);

        Assert.NotNull(dbResume);
        Assert.NotNull(dbJob);
        Assert.Equal(jobId, dbResume.JobId);
        Assert.Null(dbResume.CandidateId);
    }

    [Fact]
    public async Task Task009_Claim_SelectsAnalyzeJobDescription_LeavesProcessResume()
    {
        using var context = CreateContext();
        var repo = new AIProcessingJobRepository(context);

        var jobId = Guid.NewGuid();
        var resumeId = Guid.NewGuid();
        var jdJob = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Job, jobId, CVFlow.Domain.Constants.AIJobTypes.AnalyzeJobDescription, "{}");
        var cvJob = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Resume, resumeId, CVFlow.Domain.Constants.AIJobTypes.ProcessResume, "{}");

        await repo.EnqueueAsync(jdJob, CancellationToken.None);
        await repo.EnqueueAsync(cvJob, CancellationToken.None);

        var claimed = await repo.ClaimNextJobAsync(CVFlow.Domain.Constants.AIJobTypes.AnalyzeJobDescription, AIProcessingEntityType.Job.ToString(), "token", CancellationToken.None);

        Assert.NotNull(claimed);
        Assert.Equal(jdJob.Id, claimed.Id); // JD Job claimed

        var dbCvJob = await context.AIProcessingJobs.FindAsync(cvJob.Id);
        Assert.Equal(AIProcessingJobStatus.Pending, dbCvJob!.Status); // CV Job remains pending
    }
    [Fact]
    public async Task Task010_CompleteResumeProcessing_CommitsCandidateResumeAndJobAtomically()
    {
        // Arrange
        using var context = CreateContext();
        var persistence = new ResumePersistence(context);

        var jobId = Guid.NewGuid();
        var domainJob = new Job(jobId, "Software Engineer");
        context.Jobs.Add(domainJob);
        await context.SaveChangesAsync();

        var resumeId = Guid.NewGuid();
        var resume = new Resume(resumeId, jobId, null, "cv.pdf", "storagekey-abc", "hash123");
        var aiJob = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Resume, resumeId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessResume, "{}");

        await persistence.CreateResumeAndJobAsync(resume, aiJob, CancellationToken.None);

        // Simulate claim: transition to Processing with a claim token
        var claimToken = "claim-token-a";
        var dbAiJob = await context.AIProcessingJobs.FindAsync(aiJob.Id);
        dbAiJob!.Status = AIProcessingJobStatus.Processing;
        dbAiJob.ClaimToken = claimToken;
        dbAiJob.ClaimedAt = DateTimeOffset.UtcNow;
        await context.SaveChangesAsync();

        // Prepare the resume update and new candidate
        var dbResume = await context.Resumes.FindAsync(resumeId);
        dbResume!.ParsedText = "John Doe - Software Engineer";
        dbResume.ParsingStatus = ResumeParsingStatus.Parsed;
        var candidateId = Guid.NewGuid();
        dbResume.CandidateId = candidateId;

        var candidate = new Candidate(candidateId, "John Doe", "john@example.com");

        // Act
        await persistence.CompleteResumeProcessingAsync(
            aiJob.Id, claimToken, dbResume, candidate, System.Array.Empty<ResumeEmbedding>(), CancellationToken.None);

        // Assert — fresh reads
        using var assertContext = CreateContext();
        var freshResume = await assertContext.Resumes.FindAsync(resumeId);
        var freshCandidate = await assertContext.Candidates.FindAsync(candidateId);
        var freshAiJob = await assertContext.AIProcessingJobs.FindAsync(aiJob.Id);

        Assert.NotNull(freshCandidate);
        Assert.Equal(candidateId, freshResume!.CandidateId);
        Assert.Equal("John Doe - Software Engineer", freshResume.ParsedText);
        Assert.Equal(ResumeParsingStatus.Parsed, freshResume.ParsingStatus);
        Assert.Equal(AIProcessingJobStatus.Completed, freshAiJob!.Status);
        Assert.Null(freshAiJob.ClaimToken);
    }

    [Fact]
    public async Task Task010_CompleteResumeProcessing_LostClaimToken_RollsBackEverything()
    {
        // Arrange
        using var context = CreateContext();
        var persistence = new ResumePersistence(context);

        var jobId = Guid.NewGuid();
        context.Jobs.Add(new Job(jobId, "Developer"));
        await context.SaveChangesAsync();

        var resumeId = Guid.NewGuid();
        var resume = new Resume(resumeId, jobId, null, "cv.pdf", "key-rollback", "hash-rb");
        var aiJob = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Resume, resumeId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessResume, "{}");

        await persistence.CreateResumeAndJobAsync(resume, aiJob, CancellationToken.None);

        var realToken = "real-token";
        var dbAiJob = await context.AIProcessingJobs.FindAsync(aiJob.Id);
        dbAiJob!.Status = AIProcessingJobStatus.Processing;
        dbAiJob.ClaimToken = realToken;
        dbAiJob.ClaimedAt = DateTimeOffset.UtcNow;
        await context.SaveChangesAsync();

        // Prepare update with a STALE token
        var dbResume = await context.Resumes.FindAsync(resumeId);
        var candidateId = Guid.NewGuid();
        dbResume!.ParsedText = "Parsed text that must not be committed";
        dbResume.ParsingStatus = ResumeParsingStatus.Parsed;
        dbResume.CandidateId = candidateId;

        var candidate = new Candidate(candidateId, "Ghost Candidate", "ghost@example.com");

        // Act — stale token must cause ConcurrencyConflictException and rollback
        await Assert.ThrowsAsync<CVFlow.Application.Exceptions.ConcurrencyConflictException>(async () =>
            await persistence.CompleteResumeProcessingAsync(
                aiJob.Id, "stale-wrong-token", dbResume, candidate, System.Array.Empty<ResumeEmbedding>(), CancellationToken.None));

        // Assert — fresh reads must show no committed changes
        using var readContext = CreateContext();
        var freshCandidate = await readContext.Candidates.FindAsync(candidateId);
        var freshResume = await readContext.Resumes.FindAsync(resumeId);
        var freshAiJob = await readContext.AIProcessingJobs.FindAsync(aiJob.Id);

        Assert.Null(freshCandidate); // Candidate must NOT have been committed
        Assert.Null(freshResume!.CandidateId); // Resume link unchanged
        Assert.Null(freshResume.ParsedText); // ParsedText unchanged
        Assert.NotEqual(ResumeParsingStatus.Parsed, freshResume.ParsingStatus);
        Assert.NotEqual(AIProcessingJobStatus.Completed, freshAiJob!.Status); // Job not completed
    }

    [Fact]
    public async Task Task010_CompleteResumeProcessing_JobNotProcessing_RollsBackEverything()
    {
        // Arrange: job is Pending (not Processing), so ownership check must fail
        using var context = CreateContext();
        var persistence = new ResumePersistence(context);

        var jobId = Guid.NewGuid();
        context.Jobs.Add(new Job(jobId, "QA Engineer"));
        await context.SaveChangesAsync();

        var resumeId = Guid.NewGuid();
        var resume = new Resume(resumeId, jobId, null, "cv.pdf", "key-notprocessing", "hash-np");
        var aiJob = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Resume, resumeId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessResume, "{}");

        await persistence.CreateResumeAndJobAsync(resume, aiJob, CancellationToken.None);

        // Intentionally DO NOT transition to Processing — job stays Pending
        var claimToken = "some-token";

        var dbResume = await context.Resumes.FindAsync(resumeId);
        var candidateId = Guid.NewGuid();
        dbResume!.ParsedText = "Should not commit";
        dbResume.ParsingStatus = ResumeParsingStatus.Parsed;
        dbResume.CandidateId = candidateId;

        var candidate = new Candidate(candidateId, "Not Real", "notreal@example.com");

        // Act — job is not Processing, ownership check fails
        await Assert.ThrowsAsync<CVFlow.Application.Exceptions.ConcurrencyConflictException>(async () =>
            await persistence.CompleteResumeProcessingAsync(
                aiJob.Id, claimToken, dbResume, candidate, System.Array.Empty<ResumeEmbedding>(), CancellationToken.None));

        // Assert — nothing committed
        using var readContext = CreateContext();
        var freshCandidate = await readContext.Candidates.FindAsync(candidateId);
        var freshResume = await readContext.Resumes.FindAsync(resumeId);
        var freshAiJob = await readContext.AIProcessingJobs.FindAsync(aiJob.Id);

        Assert.Null(freshCandidate);
        Assert.Null(freshResume!.CandidateId);
        Assert.Null(freshResume.ParsedText);
        Assert.Equal(AIProcessingJobStatus.Pending, freshAiJob!.Status); // still Pending
    }

    [Fact]
    public async Task Task010_CandidateJsonb_RoundTripsStructuredProfile()
    {
        // Arrange
        using var writeContext = CreateContext();

        var candidateId = Guid.NewGuid();
        var candidate = new Candidate(candidateId, "Alice Smith", "alice@example.com")
        {
            Phone = "+84-123-456-789",
            Education = new List<CandidateEducation>
            {
                new CandidateEducation
                {
                    Institution = "Hanoi University of Technology",
                    Degree = "Bachelor",
                    FieldOfStudy = "Computer Science",
                    StartDate = "2018-09",
                    EndDate = "2022-06"
                }
            },
            Experience = new List<CandidateExperience>
            {
                new CandidateExperience
                {
                    Company = "Acme Corp",
                    Position = "Software Engineer",
                    StartDate = "2022-07",
                    EndDate = "2024-01",
                    Description = "Developed microservices"
                }
            },
            Skills = new List<string> { "C#", ".NET", "PostgreSQL", "Docker" }
        };

        writeContext.Candidates.Add(candidate);
        await writeContext.SaveChangesAsync();

        // Act — reload from PostgreSQL using a fresh context to bypass change tracking
        using var readContext = CreateContext();
        var loaded = await readContext.Candidates.FindAsync(candidateId);

        // Assert — exact semantic round-trip
        Assert.NotNull(loaded);
        Assert.Equal("Alice Smith", loaded.FullName);
        Assert.Equal("alice@example.com", loaded.Email);
        Assert.Equal("+84-123-456-789", loaded.Phone);

        Assert.Single(loaded.Education);
        Assert.Equal("Hanoi University of Technology", loaded.Education[0].Institution);
        Assert.Equal("Bachelor", loaded.Education[0].Degree);
        Assert.Equal("Computer Science", loaded.Education[0].FieldOfStudy);
        Assert.Equal("2018-09", loaded.Education[0].StartDate);
        Assert.Equal("2022-06", loaded.Education[0].EndDate);

        Assert.Single(loaded.Experience);
        Assert.Equal("Acme Corp", loaded.Experience[0].Company);
        Assert.Equal("Software Engineer", loaded.Experience[0].Position);
        Assert.Equal("2022-07", loaded.Experience[0].StartDate);
        Assert.Equal("2024-01", loaded.Experience[0].EndDate);
        Assert.Equal("Developed microservices", loaded.Experience[0].Description);

        Assert.Equal(4, loaded.Skills.Count);
        Assert.Contains("C#", loaded.Skills);
        Assert.Contains(".NET", loaded.Skills);
        Assert.Contains("PostgreSQL", loaded.Skills);
        Assert.Contains("Docker", loaded.Skills);
    }

    [Fact]
    public async Task Task010_StaleRecovery_Retry_ReturnsResumeToPending()
    {
        // Arrange
        using var context = CreateContext();
        var persistence = new ResumePersistence(context);
        var aiRepo = new AIProcessingJobRepository(context);

        var jobId = Guid.NewGuid();
        context.Jobs.Add(new Job(jobId, "DevOps Engineer"));
        await context.SaveChangesAsync();

        var resumeId = Guid.NewGuid();
        var resume = new Resume(resumeId, jobId, null, "cv.pdf", "key-stale-retry", "hash-sr");
        var aiJob = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Resume, resumeId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessResume, "{}");

        await persistence.CreateResumeAndJobAsync(resume, aiJob, CancellationToken.None);

        // Claim the job
        await aiRepo.ClaimNextJobAsync(
            CVFlow.Domain.Constants.AIJobTypes.ProcessResume,
            AIProcessingEntityType.Resume.ToString(),
            "stale-token", CancellationToken.None);

        // Manually backdate claimed_at to simulate a stale job (beyond 10-minute threshold)
        var dbAiJob = await context.AIProcessingJobs.FindAsync(aiJob.Id);
        dbAiJob!.ClaimedAt = DateTimeOffset.UtcNow.AddMinutes(-15);

        // Also set Resume to Processing to reflect mid-process state
        var dbResume = await context.Resumes.FindAsync(resumeId);
        dbResume!.ParsingStatus = ResumeParsingStatus.Processing;
        await context.SaveChangesAsync();

        // Act — stale recovery
        using var recoveryContext = CreateContext();
        var freshRepo = new AIProcessingJobRepository(recoveryContext);
        await freshRepo.RecoverStaleJobsAsync(CancellationToken.None);

        // Assert — fresh state
        using var assertContext = CreateContext();
        var freshAiJob = await assertContext.AIProcessingJobs.FindAsync(aiJob.Id);
        var freshResume = await assertContext.Resumes.FindAsync(resumeId);

        Assert.Equal(AIProcessingJobStatus.Pending, freshAiJob!.Status);
        Assert.Equal(1, freshAiJob.RetryCount);
        Assert.Null(freshAiJob.ClaimToken);
        Assert.Null(freshAiJob.ClaimedAt);
        Assert.Equal(ResumeParsingStatus.Pending, freshResume!.ParsingStatus);
    }

    [Fact]
    public async Task Task010_StaleRecovery_Dlq_SetsResumeFailed()
    {
        // Arrange — a ProcessResume job already at max_retries - 1, so one more recovery → DLQ
        using var context = CreateContext();
        var persistence = new ResumePersistence(context);
        var aiRepo = new AIProcessingJobRepository(context);

        var jobId = Guid.NewGuid();
        context.Jobs.Add(new Job(jobId, "Data Analyst"));
        await context.SaveChangesAsync();

        var resumeId = Guid.NewGuid();
        var resume = new Resume(resumeId, jobId, null, "cv.pdf", "key-dlq", "hash-dlq");
        var aiJob = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Resume, resumeId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessResume, "{}");

        await persistence.CreateResumeAndJobAsync(resume, aiJob, CancellationToken.None);

        // Claim and set up at boundary: RetryCount = MaxRetries - 1, Status = Processing, stale
        var dbAiJob = await context.AIProcessingJobs.FindAsync(aiJob.Id);
        dbAiJob!.Status = AIProcessingJobStatus.Processing;
        dbAiJob.ClaimToken = "dlq-token";
        dbAiJob.ClaimedAt = DateTimeOffset.UtcNow.AddMinutes(-15);
        dbAiJob.RetryCount = dbAiJob.MaxRetries - 1; // one more recovery will push it to DLQ

        var dbResume = await context.Resumes.FindAsync(resumeId);
        dbResume!.ParsingStatus = ResumeParsingStatus.Processing;
        await context.SaveChangesAsync();

        // Act — stale recovery
        await aiRepo.RecoverStaleJobsAsync(CancellationToken.None);

        // Assert — fresh state
        await context.Entry(dbAiJob).ReloadAsync();
        await context.Entry(dbResume).ReloadAsync();

        Assert.Equal(AIProcessingJobStatus.DLQ, dbAiJob.Status);
        Assert.Equal(dbAiJob.MaxRetries, dbAiJob.RetryCount);
        Assert.Null(dbAiJob.ClaimToken);
        Assert.Equal(ResumeParsingStatus.Failed, dbResume.ParsingStatus);
    }

    [Fact]
    public async Task Task010_TwoWorkers_CannotFinalizeSameResume()
    {
        // Arrange
        using var context = CreateContext();
        var persistence = new ResumePersistence(context);

        var jobId = Guid.NewGuid();
        context.Jobs.Add(new Job(jobId, "Backend Developer"));
        await context.SaveChangesAsync();

        var resumeId = Guid.NewGuid();
        var resume = new Resume(resumeId, jobId, null, "cv.pdf", "key-twoworkers", "hash-tw");
        var aiJob = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Resume, resumeId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessResume, "{}");

        await persistence.CreateResumeAndJobAsync(resume, aiJob, CancellationToken.None);

        // Worker A claims the job
        var tokenA = "worker-a-token";
        var dbAiJob = await context.AIProcessingJobs.FindAsync(aiJob.Id);
        dbAiJob!.Status = AIProcessingJobStatus.Processing;
        dbAiJob.ClaimToken = tokenA;
        dbAiJob.ClaimedAt = DateTimeOffset.UtcNow;
        await context.SaveChangesAsync();

        // Worker A prepares finalization
        var dbResume = await context.Resumes.FindAsync(resumeId);
        var candidateIdA = Guid.NewGuid();
        dbResume!.ParsedText = "Worker A parsed text";
        dbResume.ParsingStatus = ResumeParsingStatus.Parsed;
        dbResume.CandidateId = candidateIdA;
        var candidateA = new Candidate(candidateIdA, "Worker A Candidate", "workera@example.com");

        // Stale Worker B tries to finalize with a different/stale token
        var tokenB = "worker-b-stale-token";
        var staleResumeCopy = await context.Resumes.AsNoTracking().FirstAsync(r => r.Id == resumeId);
        var candidateIdB = Guid.NewGuid();
        staleResumeCopy.CandidateId = candidateIdB;
        staleResumeCopy.ParsedText = "Worker B stale text";
        staleResumeCopy.ParsingStatus = ResumeParsingStatus.Parsed;
        var candidateB = new Candidate(candidateIdB, "Worker B Ghost", "workerb@example.com");

        // Act — stale Worker B must be rejected
        await Assert.ThrowsAsync<CVFlow.Application.Exceptions.ConcurrencyConflictException>(async () =>
            await persistence.CompleteResumeProcessingAsync(
                aiJob.Id, tokenB, staleResumeCopy, candidateB, System.Array.Empty<ResumeEmbedding>(), CancellationToken.None));

        // Worker A succeeds
        await persistence.CompleteResumeProcessingAsync(
            aiJob.Id, tokenA, dbResume, candidateA, System.Array.Empty<ResumeEmbedding>(), CancellationToken.None);

        // Assert — only Worker A's candidate exists
        using var readContext = CreateContext();
        var freshCandidateA = await readContext.Candidates.FindAsync(candidateIdA);
        var freshCandidateB = await readContext.Candidates.FindAsync(candidateIdB);
        var freshResume = await readContext.Resumes.FindAsync(resumeId);
        var freshAiJob = await readContext.AIProcessingJobs.FindAsync(aiJob.Id);

        Assert.NotNull(freshCandidateA);
        Assert.Null(freshCandidateB); // Worker B's candidate must NOT be committed
        Assert.Equal(candidateIdA, freshResume!.CandidateId);
        Assert.Equal("Worker A parsed text", freshResume.ParsedText);
        Assert.Equal(AIProcessingJobStatus.Completed, freshAiJob!.Status);
    }

    [Fact]
    public async Task Task010_Resume_LinksCreatedCandidate()
    {
        // Arrange
        using var context = CreateContext();
        var persistence = new ResumePersistence(context);

        var jobId = Guid.NewGuid();
        context.Jobs.Add(new Job(jobId, "Full Stack Developer"));
        await context.SaveChangesAsync();

        var resumeId = Guid.NewGuid();
        var resume = new Resume(resumeId, jobId, null, "cv.pdf", "key-linktest", "hash-lt");
        var aiJob = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Resume, resumeId,
            CVFlow.Domain.Constants.AIJobTypes.ProcessResume, "{}");

        await persistence.CreateResumeAndJobAsync(resume, aiJob, CancellationToken.None);

        var claimToken = "link-token";
        var dbAiJob = await context.AIProcessingJobs.FindAsync(aiJob.Id);
        dbAiJob!.Status = AIProcessingJobStatus.Processing;
        dbAiJob.ClaimToken = claimToken;
        dbAiJob.ClaimedAt = DateTimeOffset.UtcNow;
        await context.SaveChangesAsync();

        var dbResume = await context.Resumes.FindAsync(resumeId);
        var candidateId = Guid.NewGuid();
        dbResume!.ParsedText = "Jane Smith - Full Stack Developer";
        dbResume.ParsingStatus = ResumeParsingStatus.Parsed;
        dbResume.CandidateId = candidateId;

        var candidate = new Candidate(candidateId, "Jane Smith", "jane@example.com")
        {
            Phone = "+1-555-0100"
        };

        // Act
        await persistence.CompleteResumeProcessingAsync(
            aiJob.Id, claimToken, dbResume, candidate, System.Array.Empty<ResumeEmbedding>(), CancellationToken.None);

        // Assert — reload from fresh context to bypass tracking
        using var readContext = CreateContext();

        var freshResume = await readContext.Resumes.FindAsync(resumeId);
        var freshCandidate = await readContext.Candidates.FindAsync(candidateId);

        // Resume links Candidate
        Assert.NotNull(freshResume!.CandidateId);
        Assert.Equal(candidateId, freshResume.CandidateId);
        Assert.NotNull(freshCandidate);
        Assert.Equal("Jane Smith", freshCandidate!.FullName);
        Assert.Equal("jane@example.com", freshCandidate.Email);

        // Resume retains original JobId (not overwritten)
        Assert.Equal(jobId, freshResume.JobId);

        // Candidate is global — it has no JobId property
        // (Candidate entity does not have a JobId — confirmed by domain model)
        Assert.True(freshCandidate.Id == candidateId);
    }
}

using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Npgsql;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using System.Linq;

namespace CVFlow.Infrastructure.Tests.Persistence;

[Collection("PostgreSQL Integration")]
public class InterviewPersistenceTests : IAsyncLifetime
{
    public Task InitializeAsync() => PostgreSqlTestDatabase.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Insert_Interview_PersistsSuccessfully()
    {
        using var context = TestConnectionHelper.CreateContext();
        
        var user = new User { Email = $"test-{Guid.NewGuid()}@example.com", PasswordHash = "hash" };
        var job = new Job(Guid.NewGuid(), "Job") { Department = "HR", Status = JobStatus.Draft };
        var candidate = new Candidate(Guid.NewGuid(), "Name", "email@test.com");
        
        context.Users.Add(user);
        context.Jobs.Add(job);
        context.Candidates.Add(candidate);
        await context.SaveChangesAsync();

        var interview = new Interview(Guid.NewGuid(), candidate.Id, job.Id, user.Id);
        interview.Approve();
        interview.CalendarEventId = "evt_123";
        interview.MeetingUrl = "https://meet.google.com/abc";

        context.Interviews.Add(interview);
        
        try
        {
            await context.SaveChangesAsync();
        }
        catch (PostgresException ex) when (ex.SqlState == "42703") // undefined_column
        {
            Assert.Fail($"Schema drift detected. The test database does not have the updated DDL columns yet. Actual Error: {ex.Message}");
        }

        using var assertContext = TestConnectionHelper.CreateContext();
        var saved = await assertContext.Interviews.FindAsync(interview.Id);

        Assert.NotNull(saved);
        Assert.Equal(InterviewStatus.Scheduled, saved.Status);
        Assert.Equal(InterviewApprovalStatus.Approved, saved.ApprovalStatus);
        Assert.Equal("evt_123", saved.CalendarEventId);
        Assert.Equal("https://meet.google.com/abc", saved.MeetingUrl);
        Assert.Equal(candidate.Id, saved.CandidateId);
        Assert.Equal(job.Id, saved.JobId);
        Assert.Equal(user.Id, saved.CreatedBy);
    }

    [Fact]
    public async Task Insert_InterviewSlot_PersistsSuccessfully()
    {
        using var context = TestConnectionHelper.CreateContext();
        
        var job = new Job(Guid.NewGuid(), "Job") { Department = "HR", Status = JobStatus.Draft };
        var candidate = new Candidate(Guid.NewGuid(), "Name", "email@test.com");
        context.Jobs.Add(job);
        context.Candidates.Add(candidate);
        await context.SaveChangesAsync();

        var interview = new Interview(Guid.NewGuid(), candidate.Id, job.Id);
        context.Interviews.Add(interview);

        // Ensure we avoid UTC precision loss issues by truncating milliseconds
        var start = DateTimeOffset.UtcNow;
        start = new DateTimeOffset(start.Year, start.Month, start.Day, start.Hour, start.Minute, start.Second, start.Offset);
        var end = start.AddHours(1);
        
        var slot = new InterviewSlot(Guid.NewGuid(), interview.Id, start, end);
        slot.Book();
        
        context.InterviewSlots.Add(slot);
        
        try
        {
            await context.SaveChangesAsync();
        }
        catch (PostgresException ex) when (ex.SqlState == "42703")
        {
            Assert.Fail($"Schema drift detected. Actual Error: {ex.Message}");
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01") // undefined_table
        {
            Assert.Fail($"Schema drift detected. Actual Error: {ex.Message}");
        }

        using var assertContext = TestConnectionHelper.CreateContext();
        var saved = await assertContext.InterviewSlots.FindAsync(slot.Id);

        Assert.NotNull(saved);
        Assert.Equal(InterviewSlotStatus.Booked, saved.Status);
        Assert.Equal(2, saved.Version);
        Assert.Equal(start, saved.StartTime);
        Assert.Equal(end, saved.EndTime);
    }

    [Fact]
    public async Task Insert_InterviewOutbox_PersistsSuccessfully()
    {
        using var context = TestConnectionHelper.CreateContext();
        
        var job = new Job(Guid.NewGuid(), "Job") { Department = "HR", Status = JobStatus.Draft };
        var candidate = new Candidate(Guid.NewGuid(), "Name", "email@test.com");
        context.Jobs.Add(job);
        context.Candidates.Add(candidate);
        await context.SaveChangesAsync();

        var interview = new Interview(Guid.NewGuid(), candidate.Id, job.Id);
        context.Interviews.Add(interview);

        var outbox = new InterviewOutbox(Guid.NewGuid(), interview.Id, "Interview.Approved", "idemp-" + Guid.NewGuid(), "{}");
        outbox.MarkProcessing();

        context.InterviewOutboxes.Add(outbox);
        
        try
        {
            await context.SaveChangesAsync();
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01") // undefined_table
        {
            Assert.Fail($"Schema drift detected. The interview_outbox table does not exist yet. Actual Error: {ex.Message}");
        }

        using var assertContext = TestConnectionHelper.CreateContext();
        var saved = await assertContext.InterviewOutboxes.FindAsync(outbox.Id);

        Assert.NotNull(saved);
        Assert.Equal(InterviewOutboxStatus.Processing, saved.Status);
        Assert.Equal(1, saved.AttemptCount);
        Assert.Equal("Interview.Approved", saved.EventType);
    }
}

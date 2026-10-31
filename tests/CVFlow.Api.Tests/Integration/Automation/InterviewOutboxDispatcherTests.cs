using System.Net;
using System.Text.Json;
using CVFlow.Api.Workers;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Interviews;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Automation;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using CVFlow.Infrastructure.Tests.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CVFlow.Api.Tests.Integration.Automation;

public class InterviewOutboxDispatcherTests : AutomationPostgresTest
{
    private static ServiceProvider Services(RecordingHttpHandler handler, N8nOptions settings, InterviewDispatchOptions options, string? tokenSecret = null)
    {
        var services = new ServiceCollection();
        services.AddDbContext<CVFlowDbContext>(b => b.UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector()));
        services.AddSingleton(Options.Create(options));
        services.AddScoped<IInterviewPersistence, InterviewPersistence>();
        services.AddScoped<ICandidateDecisionPersistence, CandidateDecisionPersistence>();
        services.AddSingleton(new InterviewTokenOptions { SecretKey = tokenSecret ?? Secret, ExpiryDays = 2 });
        services.AddScoped<IInterviewTokenService, InterviewTokenService>();
        services.AddSingleton<IInterviewAutomationService>(new N8nAdapter(new HttpClient(handler), Options.Create(settings), NullLogger<N8nAdapter>.Instance));
        return services.BuildServiceProvider();
    }
    private static InterviewOutboxDispatcherWorker Worker(ServiceProvider services, N8nOptions settings, InterviewDispatchOptions options) =>
        new(services, NullLogger<InterviewOutboxDispatcherWorker>.Instance, Options.Create(options), Options.Create(settings));

    // Test-only permissive authorizer: these tests exercise the public invitation-token paths,
    // which are intentionally not guarded by recruiter job-access authorization.
    private sealed class AllowAllAuthorizer : CVFlow.Application.Auth.IJobAccessAuthorizer
    {
        public Guid RequireRecruitmentActor() => Guid.NewGuid();
        public Task RequireJobAccessAsync(Guid jobId, System.Threading.CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<Guid> RequireRunAccessAsync(Guid runId, System.Threading.CancellationToken cancellationToken = default) => Task.FromResult(Guid.NewGuid());
        public Task<Guid> RequireInterviewAccessAsync(Guid interviewId, System.Threading.CancellationToken cancellationToken = default) => Task.FromResult(Guid.NewGuid());
    }

    [Fact]
    public async Task ActualWorker_Success_DispatchesSignedInvitationAndPersistsSucceeded()
    {
        var interview = await SeedInterview();
        var item = await SeedOutbox(interview, "InterviewApproved");
        string recipient;
        await using (var db = Context())
            recipient = await db.Candidates.Where(c => c.Id == interview.CandidateId).Select(c => c.Email).SingleAsync();
        var handler = new RecordingHttpHandler();
        var settings = Settings();
        var options = DispatchOptions();
        using var services = Services(handler, settings, options);
        using var worker = Worker(services, settings, options);
        await worker.StartAsync(default);
        try
        {
            await Until(async () => (await ReadOutbox(item.Id)).Status == InterviewOutboxStatus.Succeeded);
            Assert.Equal(1, handler.Calls);
            Assert.True(WebhookSecurity.Verify(handler.Headers[0].Timestamp, handler.Headers[0].Signature, handler.Bodies[0], Secret, 300));
            using var json = JsonDocument.Parse(handler.Bodies[0]);
            Assert.Equal(item.Id.ToString(), json.RootElement.GetProperty("eventId").GetString());
            Assert.Equal(recipient, json.RootElement.GetProperty("payload").GetProperty("RecipientEmail").GetString());
            var url = new Uri(json.RootElement.GetProperty("payload").GetProperty("InvitationUrl").GetString()!);
            Assert.Equal("/", url.AbsolutePath);
            Assert.Empty(url.Query);
            Assert.StartsWith("#interview=", url.Fragment, StringComparison.Ordinal);
            var token = Uri.UnescapeDataString(url.Fragment["#interview=".Length..]);
            var tokenService = new InterviewTokenService(new InterviewTokenOptions { SecretKey = Secret, ExpiryDays = 2 });
            Assert.True(tokenService.ValidateInvitationToken(token, out var interviewId, out var candidateId));
            Assert.Equal(interview.Id, interviewId);
            Assert.Equal(interview.CandidateId, candidateId);
            var decoded = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(token)).Split(':');
            Assert.InRange(long.Parse(decoded[2]) - DateTimeOffset.UtcNow.ToUnixTimeSeconds(), 172790, 172801);
            await using var db = Context();
            Assert.DoesNotContain(token, (await ReadOutbox(item.Id)).Payload);
            Assert.DoesNotContain(recipient, (await ReadOutbox(item.Id)).Payload);
            var app = new InterviewApplicationService(new InterviewPersistence(db), new CandidateDecisionPersistence(db), tokenService, new AllowAllAuthorizer());
            Assert.Empty(await app.GetAvailableSlotsAsync(token, default));
            var wrongCandidate = tokenService.GenerateInvitationToken(interview.Id, Guid.NewGuid());
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => app.GetAvailableSlotsAsync(wrongCandidate, default));
        }
        finally { await worker.StopAsync(default); }
    }

    [Fact]
    public async Task ActualWorker_ConfirmationIncludesRecipientAndBookedUtcTimes_WithoutPersistingThemToOutbox()
    {
        var interview = await SeedInterview();
        var item = await SeedOutbox(interview);
        string recipient;
        await using (var db = Context())
            recipient = await db.Candidates.Where(c => c.Id == interview.CandidateId).Select(c => c.Email).SingleAsync();

        var handler = new RecordingHttpHandler();
        var settings = Settings();
        var options = DispatchOptions();
        using var services = Services(handler, settings, options);
        using var worker = Worker(services, settings, options);
        await worker.StartAsync(default);
        try
        {
            await Until(async () => (await ReadOutbox(item.Id)).Status == InterviewOutboxStatus.Succeeded);
            Assert.Equal(1, handler.Calls);
            Assert.True(WebhookSecurity.Verify(handler.Headers[0].Timestamp, handler.Headers[0].Signature, handler.Bodies[0], Secret, 300));
            using var envelope = JsonDocument.Parse(handler.Bodies[0]);
            var payload = envelope.RootElement.GetProperty("payload");
            Assert.Equal(recipient, payload.GetProperty("RecipientEmail").GetString());
            Assert.Equal("2030-04-05T03:00:00.0000000Z", payload.GetProperty("StartTimeUtc").GetString());
            Assert.Equal("2030-04-05T04:00:00.0000000Z", payload.GetProperty("EndTimeUtc").GetString());
            var persisted = await ReadOutbox(item.Id);
            Assert.DoesNotContain(recipient, persisted.Payload);
            Assert.DoesNotContain("StartTimeUtc", persisted.Payload);
        }
        finally { await worker.StopAsync(default); }
    }

    [Fact]
    public async Task ActualWorker_Disabled_PreservesPendingWithoutHttp()
    {
        var item = await SeedOutbox(await SeedInterview());
        var handler = new RecordingHttpHandler();
        var settings = Settings(false);
        var options = DispatchOptions();
        using var services = Services(handler, settings, options);
        using var worker = Worker(services, settings, options);
        await worker.StartAsync(default);
        await Task.Delay(100);
        await worker.StopAsync(default);
        var persisted = await ReadOutbox(item.Id);
        Assert.Equal(InterviewOutboxStatus.Pending, persisted.Status);
        Assert.Equal(0, persisted.AttemptCount);
        Assert.Equal(0, handler.Calls);
        var adapter = new N8nAdapter(new HttpClient(handler), Options.Create(settings), NullLogger<N8nAdapter>.Instance);
        await Assert.ThrowsAsync<InvalidOperationException>(() => adapter.SendEventAsync("id", "type", "{}", default));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task ActualWorker_AmbiguousHttpResponse_IsNotRetried()
    {
        var item = await SeedOutbox(await SeedInterview());
        var handler = new RecordingHttpHandler { Respond = (_, _) => Task.FromResult(HttpStatusCode.TooManyRequests) };
        var settings = Settings();
        var options = DispatchOptions();
        using var services = Services(handler, settings, options);
        using var worker = Worker(services, settings, options);
        await worker.StartAsync(default);
        try
        {
            await Until(async () => (await ReadOutbox(item.Id)).Status == InterviewOutboxStatus.Uncertain);
            await Task.Delay(100);
            Assert.Equal(1, handler.Calls);
            Assert.Equal(1, (await ReadOutbox(item.Id)).AttemptCount);
        }
        finally { await worker.StopAsync(default); }
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, InterviewOutboxStatus.Uncertain)]
    [InlineData(HttpStatusCode.BadRequest, InterviewOutboxStatus.Failed)]
    [InlineData(HttpStatusCode.Accepted, InterviewOutboxStatus.Uncertain)]
    public async Task ActualWorker_UnexpectedResponse_DoesNotGenerateMoreAttempts(HttpStatusCode status, InterviewOutboxStatus expected)
    {
        var item = await SeedOutbox(await SeedInterview());
        var handler = new RecordingHttpHandler { Respond = (_, _) => Task.FromResult(status) };
        var settings = Settings();
        var options = DispatchOptions(2);
        using var services = Services(handler, settings, options);
        using var worker = Worker(services, settings, options);
        await worker.StartAsync(default);
        try
        {
            await Until(async () => { var row = await ReadOutbox(item.Id); return row.Status == expected && row.NextAttemptAt == null; });
            await Task.Delay(100);
            Assert.Equal(1, handler.Calls);
            Assert.Equal(1, (await ReadOutbox(item.Id)).AttemptCount);
        }
        finally { await worker.StopAsync(default); }
    }

    [Fact]
    public async Task ActualWorker_ExpiredCrashLease_IsQuarantinedWithoutRedelivery()
    {
        var item = await SeedOutbox(await SeedInterview());
        await using (var db = Context())
        {
            await new InterviewPersistence(db).ClaimNextOutboxEventAsync(default);
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE interview_outbox SET next_attempt_at = NOW() - INTERVAL '1 minute' WHERE id = {item.Id}");
        }
        var handler = new RecordingHttpHandler();
        var settings = Settings();
        var options = DispatchOptions();
        using var services = Services(handler, settings, options);
        using var worker = Worker(services, settings, options);
        await worker.StartAsync(default);
        try
        {
            await Until(async () => (await ReadOutbox(item.Id)).Status == InterviewOutboxStatus.Uncertain);
            Assert.Equal(1, (await ReadOutbox(item.Id)).AttemptCount);
            Assert.Equal(0, handler.Calls);
        }
        finally { await worker.StopAsync(default); }
    }

    [Fact]
    public async Task ActualWorker_ShutdownLeavesLeaseForRecovery()
    {
        var item = await SeedOutbox(await SeedInterview());
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new RecordingHttpHandler { Respond = async (_, token) => { entered.SetResult(); await Task.Delay(Timeout.Infinite, token); return HttpStatusCode.OK; } };
        var settings = Settings();
        var options = DispatchOptions();
        using var services = Services(handler, settings, options);
        using var worker = Worker(services, settings, options);
        await worker.StartAsync(default);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await worker.StopAsync(default);
        var row = await ReadOutbox(item.Id);
        Assert.Equal(InterviewOutboxStatus.Processing, row.Status);
        Assert.Equal(1, row.AttemptCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ActualWorker_DraftOrMissingTokenSecret_NeverSends(bool approved)
    {
        var interview = await SeedInterview(approved);
        var item = await SeedOutbox(interview, "InterviewApproved");
        var handler = new RecordingHttpHandler();
        var settings = Settings();
        var options = DispatchOptions();
        using var services = Services(handler, settings, options, tokenSecret: "");
        using var worker = Worker(services, settings, options);
        await worker.StartAsync(default);
        try
        {
            await Until(async () => (await ReadOutbox(item.Id)).Status == InterviewOutboxStatus.Failed);
            Assert.Equal(0, handler.Calls);
            Assert.Null((await ReadOutbox(item.Id)).NextAttemptAt);
        }
        finally { await worker.StopAsync(default); }
    }
}

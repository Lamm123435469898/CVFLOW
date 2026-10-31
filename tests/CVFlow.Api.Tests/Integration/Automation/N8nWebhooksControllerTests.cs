using System.Text;
using System.Text.Json;
using CVFlow.Api.Workers;
using CVFlow.Domain.Entities;
using CVFlow.Infrastructure.Automation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace CVFlow.Api.Tests.Integration.Automation;

public class N8nWebhooksControllerTests : AutomationPostgresTest
{
    [Fact]
    public async Task ValidSignature_PersistsMetadataAndDedupRecord()
    {
        var interview = await SeedInterview();
        var payload = Payload(interview);
        Assert.Equal(200, Status(await Callback(payload)));
        await using var db = Context();
        var saved = await db.Interviews.AsNoTracking().SingleAsync(x => x.Id == interview.Id);
        Assert.Equal(payload.CalendarEventId, saved.CalendarEventId);
        Assert.Equal(payload.MeetingUrl, saved.MeetingUrl);
        Assert.Equal(1, await db.ProcessedWebhookEvents.CountAsync(x => x.IdempotencyKey == payload.EventId));
    }

    [Fact]
    public async Task SameIdSameContent_IsNoOp()
    {
        var interview = await SeedInterview();
        var payload = Payload(interview);
        Assert.Equal(200, Status(await Callback(payload)));
        await using var db = Context();
        var before = (await db.Interviews.AsNoTracking().SingleAsync(x => x.Id == interview.Id)).UpdatedAt;
        Assert.Equal(200, Status(await Callback(payload)));
        await using var fresh = Context();
        Assert.Equal(before, (await fresh.Interviews.AsNoTracking().SingleAsync(x => x.Id == interview.Id)).UpdatedAt);
        Assert.Equal(1, await fresh.ProcessedWebhookEvents.CountAsync(x => x.IdempotencyKey == payload.EventId));
    }

    [Theory]
    [InlineData("EventType")]
    [InlineData("InterviewId")]
    [InlineData("SlotId")]
    [InlineData("CalendarEventId")]
    [InlineData("MeetingUrl")]
    public async Task SameIdChangedMeaningfulContent_IsConflict(string field)
    {
        var interview = await SeedInterview();
        var payload = Payload(interview);
        Assert.Equal(200, Status(await Callback(payload)));
        switch (field)
        {
            case "EventType": payload.EventType = "Other"; break;
            case "InterviewId": payload.InterviewId = Guid.NewGuid(); break;
            case "SlotId": payload.SlotId = Guid.NewGuid(); break;
            case "CalendarEventId": payload.CalendarEventId = "changed"; break;
            case "MeetingUrl": payload.MeetingUrl = "https://meet.example.test/changed"; break;
        }
        Assert.Equal(409, Status(await Callback(payload)));
        await using var db = Context();
        var saved = await db.Interviews.AsNoTracking().SingleAsync(x => x.Id == interview.Id);
        Assert.Equal("calendar-test", saved.CalendarEventId);
        Assert.Equal("https://meet.example.test/room", saved.MeetingUrl);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrentDuplicate_UniqueViolationComparesWinningContent(bool changed)
    {
        var interview = await SeedInterview();
        var first = Payload(interview);
        var second = JsonSerializer.Deserialize<CVFlow.Api.Controllers.N8nWebhookPayload>(JsonSerializer.Serialize(first))!;
        if (changed) second.MeetingUrl = "https://meet.example.test/other";
        var barrier = new InsertBarrier();
        var results = await Task.WhenAll(Callback(first, interceptors: new IInterceptor[] { barrier }),
            Callback(second, interceptors: new IInterceptor[] { barrier }));
        var statuses = results.Select(Status).OrderBy(x => x).ToArray();
        Assert.Equal(changed ? new[] { 200, 409 } : new[] { 200, 200 }, statuses);
        await using var db = Context();
        var stored = await db.ProcessedWebhookEvents.AsNoTracking().SingleAsync(x => x.IdempotencyKey == first.EventId);
        using var fingerprint = JsonDocument.Parse(stored.Payload);
        Assert.Equal(1, fingerprint.RootElement.GetProperty("fingerprintVersion").GetInt32());
        Assert.False(stored.Payload.Contains(first.MeetingUrl!, StringComparison.Ordinal));
        var saved = await db.Interviews.AsNoTracking().SingleAsync(x => x.Id == interview.Id);
        Assert.Equal(first.MeetingUrl, saved.MeetingUrl);
    }

    [Fact]
    public async Task LegacyStoredPayload_RemainsIdempotentDuringFingerprintRollout()
    {
        var interview = await SeedInterview();
        var payload = Payload(interview);
        await using (var db = Context())
        {
            db.ProcessedWebhookEvents.Add(new ProcessedWebhookEvent(Guid.NewGuid(), payload.EventId, payload.EventType,
                JsonSerializer.Serialize(payload)));
            await db.SaveChangesAsync();
        }

        Assert.Equal(200, Status(await Callback(payload)));
        await using var fresh = Context();
        Assert.Equal(1, await fresh.ProcessedWebhookEvents.CountAsync(x => x.IdempotencyKey == payload.EventId));
    }

    [Fact]
    public async Task MetadataFailure_RollsBackDedupInsertAndMetadata()
    {
        var interview = await SeedInterview();
        var payload = Payload(interview);
        Assert.Equal(500, Status(await Callback(payload, interceptors: new IInterceptor[] { new FailMetadataUpdate() })));
        await using var db = Context();
        var saved = await db.Interviews.AsNoTracking().SingleAsync(x => x.Id == interview.Id);
        Assert.Null(saved.CalendarEventId);
        Assert.Null(saved.MeetingUrl);
        Assert.False(await db.ProcessedWebhookEvents.AnyAsync(x => x.IdempotencyKey == payload.EventId));
        Assert.Equal(200, Status(await Callback(payload)));
    }

    [Theory]
    [InlineData(-600)]
    [InlineData(600)]
    public async Task SignedTimestampOutsideWindow_IsRejected(int offset)
    {
        var payload = Payload(await SeedInterview());
        var time = (DateTimeOffset.UtcNow.ToUnixTimeSeconds() + offset).ToString();
        Assert.Equal(401, Status(await Callback(payload, timestamp: time)));
        await using var db = Context();
        Assert.Empty(await db.ProcessedWebhookEvents.ToListAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-timestamp")]
    public async Task MissingOrMalformedTimestamp_IsRejected(string timestamp)
    {
        Assert.Equal(401, Status(await Callback(Payload(await SeedInterview()), timestamp: timestamp)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-hex")]
    public async Task MissingOrMalformedSignature_IsRejected(string signature)
    {
        Assert.Equal(401, Status(await Callback(Payload(await SeedInterview()), signature: signature)));
    }

    [Fact]
    public async Task TamperedTimestampOrExactBodyBytes_IsRejected()
    {
        var payload = Payload(await SeedInterview());
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload);
        var time = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var signature = Convert.ToHexString(WebhookSecurity.Sign(time, bytes, Secret));
        Assert.Equal(401, Status(await Callback(payload, timestamp: (long.Parse(time) + 1).ToString(), signature: signature)));
        var changed = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes) + " ");
        Assert.Equal(401, Status(await Callback(payload, timestamp: time, signature: signature, rawBytes: changed)));
        Assert.Equal(200, Status(await Callback(payload, timestamp: time, rawBytes: changed)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisabledOrMissingSecret_FailsClosed(bool enabled)
    {
        var settings = Settings(enabled);
        settings.WebhookSecret = null;
        Assert.Equal(503, Status(await Callback(Payload(await SeedInterview()), settings: settings)));
    }

    [Fact]
    public async Task Retention_DeletesOnlyLogsOlderThan24Hours()
    {
        await using var db = Context();
        var old = new ProcessedWebhookEvent(Guid.NewGuid(), "old", "test", "{}");
        var recent = new ProcessedWebhookEvent(Guid.NewGuid(), "recent", "test", "{}");
        db.AddRange(old, recent);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE processed_webhook_events SET processed_at = NOW() - INTERVAL '25 hours' WHERE id = {old.Id}");
        Assert.Equal(1, await WebhookRetentionWorker.DeleteExpiredAsync(db, default));
        await using var fresh = Context();
        Assert.Null(await fresh.ProcessedWebhookEvents.FindAsync(old.Id));
        Assert.NotNull(await fresh.ProcessedWebhookEvents.FindAsync(recent.Id));
    }

    [Fact]
    public async Task PostgreSqlMappings_KeepJsonbAndVector()
    {
        await using var db = Context();
        Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", db.Database.ProviderName);
        Assert.Equal("jsonb", db.Model.FindEntityType(typeof(ProcessedWebhookEvent))!.FindProperty("Payload")!.GetColumnType());
        Assert.Equal("vector(768)", db.Model.FindEntityType(typeof(ResumeEmbedding))!.FindProperty("_embedding")!.GetColumnType());
        Assert.Equal("jsonb", db.Model.FindEntityType(typeof(Candidate))!.FindProperty("Education")!.GetColumnType());
    }

    private sealed class InsertBarrier : SaveChangesInterceptor
    {
        private int _arrived;
        private readonly TaskCompletionSource _both = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<ProcessedWebhookEvent>().Any(x => x.State == EntityState.Added))
            {
                if (Interlocked.Increment(ref _arrived) == 2) _both.TrySetResult();
                await _both.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            }
            return result;
        }
    }
    private sealed class FailMetadataUpdate : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<Interview>().Any(x => x.State == EntityState.Modified))
                throw new InvalidOperationException("Test-only metadata failure.");
            return ValueTask.FromResult(result);
        }
    }
}


using System.Net;
using System.Text;
using System.Text.Json;
using CVFlow.Api.Controllers;
using CVFlow.Application.Interviews;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Automation;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using CVFlow.Infrastructure.Tests.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CVFlow.Api.Tests.Integration.Automation;

public abstract class AutomationPostgresTest : IAsyncLifetime
{
    protected static readonly string Secret = "test-only-webhook-and-token-secret-32-bytes";
    protected static N8nOptions Settings(bool enabled = true) => new()
    {
        IsEnabled = enabled, WebhookUrl = "https://n8n.example.test/webhook",
        WebhookSecret = Secret, PublicBaseUrl = "https://cvflow.example.test"
    };
    protected static InterviewDispatchOptions DispatchOptions(int max = 5) => new()
    {
        MaxAttempts = max, PollingInterval = TimeSpan.FromMilliseconds(10),
        RetryBaseDelay = TimeSpan.FromMilliseconds(10), RecoveryInterval = TimeSpan.FromMilliseconds(20)
    };
    protected static CVFlowDbContext Context(params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .AddInterceptors(interceptors).Options;
        return new CVFlowDbContext(options);
    }
    public Task InitializeAsync() => PostgreSqlTestDatabase.ResetAsync();
    public Task DisposeAsync() => PostgreSqlTestDatabase.ResetAsync();

    protected static async Task<Interview> SeedInterview(bool approved = true)
    {
        await using var db = Context();
        var job = new Job(Guid.NewGuid(), "Scheduling test");
        var candidate = new Candidate(Guid.NewGuid(), "Candidate", Guid.NewGuid() + "@example.test");
        var user = new User { Id = Guid.NewGuid(), Email = Guid.NewGuid() + "@example.test", PasswordHash = "test", Role = UserRole.Recruiter };
        db.AddRange(job, candidate, user);
        await db.SaveChangesAsync();
        db.CandidateDecisions.Add(new CandidateDecision(Guid.NewGuid(), candidate.Id, job.Id, user.Id, DecisionType.Shortlist, "{}"));
        var interview = new Interview(Guid.NewGuid(), candidate.Id, job.Id, user.Id);
        if (approved) interview.Approve();
        db.Interviews.Add(interview);
        await db.SaveChangesAsync();
        return interview;
    }
    protected static async Task<InterviewOutbox> SeedOutbox(Interview interview, string eventType = "InterviewConfirmed")
    {
        await using var db = Context();
        var slotId = Guid.NewGuid();
        var payload = eventType == "InterviewConfirmed"
            ? JsonSerializer.Serialize(new { InterviewId = interview.Id, SlotId = slotId, Action = "Confirm" })
            : JsonSerializer.Serialize(new { InterviewId = interview.Id, Action = "Approve" });
        var item = new InterviewOutbox(Guid.NewGuid(), interview.Id, eventType, Guid.NewGuid().ToString(),
            payload);
        if (eventType == "InterviewConfirmed")
        {
            var slot = new InterviewSlot(slotId, interview.Id,
                new DateTimeOffset(2030, 4, 5, 10, 0, 0, TimeSpan.FromHours(7)),
                new DateTimeOffset(2030, 4, 5, 11, 0, 0, TimeSpan.FromHours(7)));
            slot.Book();
            db.InterviewSlots.Add(slot);
        }
        db.InterviewOutboxes.Add(item);
        await db.SaveChangesAsync();
        return item;
    }
    protected static async Task<InterviewOutbox> ReadOutbox(Guid id)
    {
        await using var db = Context();
        return await db.InterviewOutboxes.AsNoTracking().SingleAsync(x => x.Id == id);
    }
    protected static N8nWebhookPayload Payload(Interview interview) => new()
    {
        EventId = Guid.NewGuid().ToString(), EventType = "InterviewCalendarCreated", InterviewId = interview.Id,
        CalendarEventId = "calendar-test", MeetingUrl = "https://meet.example.test/room"
    };
    protected static async Task<IActionResult> Callback(N8nWebhookPayload payload, string? timestamp = null,
        string? signature = null, byte[]? rawBytes = null, N8nOptions? settings = null, params IInterceptor[] interceptors)
    {
        await using var db = Context(interceptors);
        var controller = new N8nWebhooksController(db, Options.Create(settings ?? Settings()), NullLogger<N8nWebhooksController>.Instance);
        var body = rawBytes ?? JsonSerializer.SerializeToUtf8Bytes(payload);
        var time = timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
        var http = new DefaultHttpContext();
        http.Request.Body = new MemoryStream(body);
        http.Request.Headers["x-cvflow-timestamp"] = time;
        http.Request.Headers["x-cvflow-signature"] = signature ?? Convert.ToHexString(WebhookSecurity.Sign(time, body, Secret)).ToLowerInvariant();
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        return await controller.HandleInterviewEvent(CancellationToken.None);
    }
    protected static int Status(IActionResult result) => result switch
    {
        ObjectResult objectResult => objectResult.StatusCode ?? 200,
        StatusCodeResult statusResult => statusResult.StatusCode,
        _ => throw new InvalidOperationException("Unexpected result")
    };
    protected static async Task Until(Func<Task<bool>> condition)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!await condition()) await Task.Delay(10, deadline.Token);
    }
}

public sealed class RecordingHttpHandler : HttpMessageHandler
{
    public List<byte[]> Bodies { get; } = new();
    public List<(string Timestamp, string Signature)> Headers { get; } = new();
    public Func<int, CancellationToken, Task<HttpStatusCode>> Respond { get; set; } = (_, _) => Task.FromResult(HttpStatusCode.OK);
    public int Calls => Bodies.Count;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        var bytes = await request.Content!.ReadAsByteArrayAsync(token);
        Bodies.Add(bytes);
        Headers.Add((request.Headers.GetValues("x-cvflow-timestamp").Single(), request.Headers.GetValues("x-cvflow-signature").Single()));
        var response = new HttpResponseMessage(await Respond(Bodies.Count, token));
        using var requestJson = JsonDocument.Parse(bytes);
        var eventId = requestJson.RootElement.GetProperty("eventId").GetString();
        response.Content = new StringContent(JsonSerializer.Serialize(new { accepted = true, eventId }),
            System.Text.Encoding.UTF8, "application/json");
        return response;
    }
}


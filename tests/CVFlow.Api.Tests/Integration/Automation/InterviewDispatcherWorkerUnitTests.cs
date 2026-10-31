using System.Net;
using System.Text.Json;
using CVFlow.Api.Workers;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Interviews;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Automation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Integration.Automation;

// These tests execute the real worker with fake transport. PostgreSQL ownership/atomicity is tested separately.
public class InterviewDispatcherWorkerUnitTests
{
    private static readonly DateTimeOffset SlotStart = new(2030, 4, 5, 3, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SlotEnd = new(2030, 4, 5, 4, 0, 0, TimeSpan.Zero);

    private static InterviewOutbox ConfirmationEvent(Guid interviewId) => new(Guid.NewGuid(), interviewId,
        "InterviewConfirmed", "test-key", JsonSerializer.Serialize(new
        { InterviewId = interviewId, SlotId = Guid.Parse("66666666-6666-4666-8666-666666666666"), Action = "Confirm" }));

    private static void SetupDeliveryDetails(Mock<IInterviewPersistence> persistence, Guid interviewId) =>
        persistence.Setup(x => x.GetAutomationDetailsAsync(interviewId, It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CVFlow.Application.Interviews.InterviewAutomationDetails("candidate@example.invalid", SlotStart, SlotEnd));

    [Theory]
    [InlineData(HttpStatusCode.OK, InterviewOutboxStatus.Succeeded)]
    [InlineData(HttpStatusCode.ServiceUnavailable, InterviewOutboxStatus.Uncertain)]
    [InlineData(HttpStatusCode.BadRequest, InterviewOutboxStatus.Failed)]
    [InlineData(HttpStatusCode.Accepted, InterviewOutboxStatus.Uncertain)]
    public async Task ActualWorker_PersistsSuccessFailureOrUncertainOutcome(HttpStatusCode response, InterviewOutboxStatus expected)
    {
        var interview = new Interview(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        interview.Approve();
        var item = ConfirmationEvent(interview.Id);
        item.MarkProcessing(); // last permitted claim
        var persistence = new Mock<IInterviewPersistence>();
        persistence.SetupSequence(x => x.ClaimNextOutboxEventAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(item).ReturnsAsync((InterviewOutbox?)null);
        persistence.Setup(x => x.GetInterviewAsync(interview.Id, It.IsAny<CancellationToken>())).ReturnsAsync(interview);
        SetupDeliveryDetails(persistence, interview.Id);
        var finalized = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        persistence.Setup(x => x.CompleteOutboxEventAsync(item.Id, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => { item.MarkSucceeded(); finalized.TrySetResult(); return true; });
        persistence.Setup(x => x.FailOutboxEventAsync(item.Id, 1, It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => { item.MarkFailed("failure", null); finalized.TrySetResult(); return true; });
        persistence.Setup(x => x.MarkOutboxEventUncertainAsync(item.Id, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => { item.MarkUncertain("outcome uncertain"); finalized.TrySetResult(); return true; });
        var handler = new RecordingHttpHandler { Respond = (_, _) => Task.FromResult(response) };
        var settings = new N8nOptions { IsEnabled = true, WebhookUrl = "https://n8n.example.test", WebhookSecret = "test-secret" };
        var options = new InterviewDispatchOptions { MaxAttempts = 1, PollingInterval = TimeSpan.FromMilliseconds(5) };
        var services = new ServiceCollection();
        services.AddSingleton(persistence.Object);
        services.AddSingleton<IInterviewAutomationService>(new N8nAdapter(new HttpClient(handler), Options.Create(settings), NullLogger<N8nAdapter>.Instance));
        using var provider = services.BuildServiceProvider();
        using var worker = new InterviewOutboxDispatcherWorker(provider, NullLogger<InterviewOutboxDispatcherWorker>.Instance, Options.Create(options), Options.Create(settings));
        await worker.StartAsync(default);
        try
        {
            await finalized.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Task.Delay(50);
            Assert.Equal(1, handler.Calls);
            using var sent = JsonDocument.Parse(handler.Bodies[0]);
            var sentPayload = sent.RootElement.GetProperty("payload");
            Assert.Equal("candidate@example.invalid", sentPayload.GetProperty("RecipientEmail").GetString());
            Assert.Equal(SlotStart.UtcDateTime.ToString("O"), sentPayload.GetProperty("StartTimeUtc").GetString());
            Assert.Equal(SlotEnd.UtcDateTime.ToString("O"), sentPayload.GetProperty("EndTimeUtc").GetString());
            Assert.Equal(expected, item.Status);
            Assert.Null(item.NextAttemptAt);
            if (expected == InterviewOutboxStatus.Succeeded) persistence.Verify(x => x.CompleteOutboxEventAsync(item.Id, 1, It.IsAny<CancellationToken>()), Times.Once);
            else if (expected == InterviewOutboxStatus.Failed) persistence.Verify(x => x.FailOutboxEventAsync(item.Id, 1, It.IsAny<string>(), null, It.IsAny<CancellationToken>()), Times.Once);
            else persistence.Verify(x => x.MarkOutboxEventUncertainAsync(item.Id, 1, It.IsAny<CancellationToken>()), Times.Once);
        }
        finally { await worker.StopAsync(default); }
    }

    [Fact]
    public async Task ActualWorker_Disabled_DoesNotEvenResolvePersistenceOrTransport()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        using var worker = new InterviewOutboxDispatcherWorker(provider, NullLogger<InterviewOutboxDispatcherWorker>.Instance,
            Options.Create(new InterviewDispatchOptions { PollingInterval = TimeSpan.FromMilliseconds(5) }),
            Options.Create(new N8nOptions()));
        await worker.StartAsync(default);
        await Task.Delay(50);
        Assert.False(worker.ExecuteTask!.IsCompleted);
        await worker.StopAsync(default);
        Assert.True(worker.ExecuteTask.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task ActualWorker_AmbiguousTransportResponse_BecomesUncertainWithoutRetry()
    {
        var interview = new Interview(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        interview.Approve();
        var item = ConfirmationEvent(interview.Id);
        item.MarkProcessing();
        var persistence = new Mock<IInterviewPersistence>();
        persistence.SetupSequence(x => x.ClaimNextOutboxEventAsync(It.IsAny<CancellationToken>())).ReturnsAsync(item).ReturnsAsync((InterviewOutbox?)null);
        persistence.Setup(x => x.GetInterviewAsync(interview.Id, It.IsAny<CancellationToken>())).ReturnsAsync(interview);
        SetupDeliveryDetails(persistence, interview.Id);
        var uncertain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        persistence.Setup(x => x.MarkOutboxEventUncertainAsync(item.Id, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => { item.MarkUncertain("outcome uncertain"); uncertain.TrySetResult(); return true; });
        var handler = new RecordingHttpHandler { Respond = (_, _) => Task.FromResult(HttpStatusCode.TooManyRequests) };
        var settings = new N8nOptions { IsEnabled = true, WebhookUrl = "https://n8n.example.test", WebhookSecret = "test-secret" };
        var services = new ServiceCollection();
        services.AddSingleton(persistence.Object);
        services.AddSingleton<IInterviewAutomationService>(new N8nAdapter(new HttpClient(handler), Options.Create(settings), NullLogger<N8nAdapter>.Instance));
        using var provider = services.BuildServiceProvider();
        using var worker = new InterviewOutboxDispatcherWorker(provider, NullLogger<InterviewOutboxDispatcherWorker>.Instance,
            Options.Create(new InterviewDispatchOptions { PollingInterval = TimeSpan.FromMilliseconds(5) }), Options.Create(settings));
        await worker.StartAsync(default);
        try
        {
            await uncertain.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(1, handler.Calls);
            Assert.Equal(InterviewOutboxStatus.Uncertain, item.Status);
            Assert.Null(item.NextAttemptAt);
        }
        finally { await worker.StopAsync(default); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ActualWorker_TransportExceptionOrTimeout_BecomesUncertainWithoutRetry(bool timeout)
    {
        var interview = new Interview(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        interview.Approve();
        var item = ConfirmationEvent(interview.Id);
        item.MarkProcessing();
        var persistence = new Mock<IInterviewPersistence>();
        persistence.SetupSequence(x => x.ClaimNextOutboxEventAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(item).ReturnsAsync((InterviewOutbox?)null);
        persistence.Setup(x => x.GetInterviewAsync(interview.Id, It.IsAny<CancellationToken>())).ReturnsAsync(interview);
        SetupDeliveryDetails(persistence, interview.Id);
        var uncertain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        persistence.Setup(x => x.MarkOutboxEventUncertainAsync(item.Id, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => { item.MarkUncertain("outcome uncertain"); uncertain.TrySetResult(); return true; });
        var handler = new RecordingHttpHandler
        {
            Respond = (_, _) => timeout
                ? Task.FromException<HttpStatusCode>(new TaskCanceledException())
                : Task.FromException<HttpStatusCode>(new HttpRequestException())
        };
        var settings = new N8nOptions { IsEnabled = true, WebhookUrl = "https://n8n.example.test", WebhookSecret = "test-secret" };
        var services = new ServiceCollection();
        services.AddSingleton(persistence.Object);
        services.AddSingleton<IInterviewAutomationService>(new N8nAdapter(new HttpClient(handler), Options.Create(settings), NullLogger<N8nAdapter>.Instance));
        using var provider = services.BuildServiceProvider();
        using var worker = new InterviewOutboxDispatcherWorker(provider, NullLogger<InterviewOutboxDispatcherWorker>.Instance,
            Options.Create(new InterviewDispatchOptions { PollingInterval = TimeSpan.FromMilliseconds(5) }), Options.Create(settings));

        await worker.StartAsync(default);
        try
        {
            await uncertain.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(1, handler.Calls);
            Assert.Equal(InterviewOutboxStatus.Uncertain, item.Status);
            Assert.Null(item.NextAttemptAt);
        }
        finally { await worker.StopAsync(default); }
    }

    [Fact]
    public async Task ActualWorker_FalseAcknowledgement_BecomesUncertainWithoutRetry()
    {
        var interview = new Interview(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        interview.Approve();
        var item = ConfirmationEvent(interview.Id);
        item.MarkProcessing();
        var persistence = new Mock<IInterviewPersistence>();
        persistence.SetupSequence(x => x.ClaimNextOutboxEventAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(item).ReturnsAsync((InterviewOutbox?)null);
        persistence.Setup(x => x.GetInterviewAsync(interview.Id, It.IsAny<CancellationToken>())).ReturnsAsync(interview);
        SetupDeliveryDetails(persistence, interview.Id);
        var uncertain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        persistence.Setup(x => x.MarkOutboxEventUncertainAsync(item.Id, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => { item.MarkUncertain("outcome uncertain"); uncertain.TrySetResult(); return true; });
        var automation = new Mock<IInterviewAutomationService>();
        automation.SetupGet(x => x.IsEnabled).Returns(true);
        automation.Setup(x => x.SendEventAsync(item.Id.ToString(), item.EventType, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var settings = new N8nOptions { IsEnabled = true };
        var services = new ServiceCollection();
        services.AddSingleton(persistence.Object);
        services.AddSingleton(automation.Object);
        using var provider = services.BuildServiceProvider();
        using var worker = new InterviewOutboxDispatcherWorker(provider, NullLogger<InterviewOutboxDispatcherWorker>.Instance,
            Options.Create(new InterviewDispatchOptions { PollingInterval = TimeSpan.FromMilliseconds(5) }), Options.Create(settings));

        await worker.StartAsync(default);
        try
        {
            await uncertain.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Task.Delay(50);
            automation.Verify(x => x.SendEventAsync(item.Id.ToString(), item.EventType, It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
            persistence.Verify(x => x.MarkOutboxEventUncertainAsync(item.Id, 1, It.IsAny<CancellationToken>()), Times.Once);
            persistence.Verify(x => x.FailOutboxEventAsync(item.Id, It.IsAny<int>(), It.IsAny<string>(), It.IsAny<DateTimeOffset?>(), It.IsAny<CancellationToken>()), Times.Never);
            Assert.Equal(InterviewOutboxStatus.Uncertain, item.Status);
        }
        finally { await worker.StopAsync(default); }
    }

    [Fact]
    public async Task ActualWorker_MissingBookedSlotDetails_FailsClosedBeforeHttp()
    {
        var interview = new Interview(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        interview.Approve();
        var item = ConfirmationEvent(interview.Id);
        item.MarkProcessing();
        var persistence = new Mock<IInterviewPersistence>();
        persistence.SetupSequence(x => x.ClaimNextOutboxEventAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(item).ReturnsAsync((InterviewOutbox?)null);
        persistence.Setup(x => x.GetInterviewAsync(interview.Id, It.IsAny<CancellationToken>())).ReturnsAsync(interview);
        persistence.Setup(x => x.GetAutomationDetailsAsync(interview.Id, It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CVFlow.Application.Interviews.InterviewAutomationDetails?)null);
        var failed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        persistence.Setup(x => x.FailOutboxEventAsync(item.Id, 1, It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
            .Returns((Guid _, int _, string message, DateTimeOffset? _, CancellationToken _) =>
            { item.MarkFailed(message, null); failed.TrySetResult(message); return Task.FromResult(true); });
        var handler = new RecordingHttpHandler();
        var settings = new N8nOptions { IsEnabled = true, WebhookUrl = "https://n8n.example.test", WebhookSecret = "test-secret" };
        var services = new ServiceCollection();
        services.AddSingleton(persistence.Object);
        services.AddSingleton<IInterviewAutomationService>(new N8nAdapter(new HttpClient(handler), Options.Create(settings), NullLogger<N8nAdapter>.Instance));
        using var provider = services.BuildServiceProvider();
        using var worker = new InterviewOutboxDispatcherWorker(provider, NullLogger<InterviewOutboxDispatcherWorker>.Instance,
            Options.Create(new InterviewDispatchOptions { MaxAttempts = 1, PollingInterval = TimeSpan.FromMilliseconds(5) }), Options.Create(settings));
        await worker.StartAsync(default);
        try
        {
            Assert.Equal("Automation configuration or contract failure.", await failed.Task.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal(0, handler.Calls);
            Assert.Equal(InterviewOutboxStatus.Failed, item.Status);
        }
        finally { await worker.StopAsync(default); }
    }
}


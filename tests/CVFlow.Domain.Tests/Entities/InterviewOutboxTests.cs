using System;
using Xunit;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Tests.Entities;

public class InterviewOutboxTests
{
    [Fact]
    public void Constructor_SetsInitialState()
    {
        var interviewId = Guid.NewGuid();
        var outbox = new InterviewOutbox(Guid.NewGuid(), interviewId, "TestEvent", "idemp-key-123", "{\"foo\":\"bar\"}");

        Assert.Equal(interviewId, outbox.InterviewId);
        Assert.Equal("TestEvent", outbox.EventType);
        Assert.Equal("idemp-key-123", outbox.IdempotencyKey);
        Assert.Equal("{\"foo\":\"bar\"}", outbox.Payload);
        Assert.Equal(InterviewOutboxStatus.Pending, outbox.Status);
        Assert.Equal(0, outbox.AttemptCount);
    }

    [Fact]
    public void MarkProcessing_FromPending_Succeeds()
    {
        var outbox = new InterviewOutbox(Guid.NewGuid(), Guid.NewGuid(), "Event", "Key", "Payload");
        
        outbox.MarkProcessing();

        Assert.Equal(InterviewOutboxStatus.Processing, outbox.Status);
        Assert.Equal(1, outbox.AttemptCount);
    }

    [Fact]
    public void MarkSucceeded_FromProcessing_Succeeds()
    {
        var outbox = new InterviewOutbox(Guid.NewGuid(), Guid.NewGuid(), "Event", "Key", "Payload");
        outbox.MarkProcessing();
        
        outbox.MarkSucceeded();

        Assert.Equal(InterviewOutboxStatus.Succeeded, outbox.Status);
        Assert.NotNull(outbox.ProcessedAt);
    }

    [Fact]
    public void MarkFailed_FromProcessing_Succeeds()
    {
        var outbox = new InterviewOutbox(Guid.NewGuid(), Guid.NewGuid(), "Event", "Key", "Payload");
        outbox.MarkProcessing();
        
        var nextAttempt = DateTimeOffset.UtcNow.AddMinutes(5);
        outbox.MarkFailed("Timeout", nextAttempt);

        Assert.Equal(InterviewOutboxStatus.Failed, outbox.Status);
        Assert.Equal("Timeout", outbox.LastError);
        Assert.Equal(nextAttempt, outbox.NextAttemptAt);
    }

    [Fact]
    public void MarkUncertain_FromProcessing_IsTerminal()
    {
        var outbox = new InterviewOutbox(Guid.NewGuid(), Guid.NewGuid(), "Event", "Key", "Payload");
        outbox.MarkProcessing();

        outbox.MarkUncertain("outcome uncertain");

        Assert.Equal(InterviewOutboxStatus.Uncertain, outbox.Status);
        Assert.Equal("outcome uncertain", outbox.LastError);
        Assert.Null(outbox.NextAttemptAt);
        Assert.Throws<InvalidOperationException>(() => outbox.MarkProcessing());
    }

    [Fact]
    public void MarkSucceeded_FromPending_ThrowsException()
    {
        var outbox = new InterviewOutbox(Guid.NewGuid(), Guid.NewGuid(), "Event", "Key", "Payload");
        
        Assert.Throws<InvalidOperationException>(() => outbox.MarkSucceeded());
    }
}

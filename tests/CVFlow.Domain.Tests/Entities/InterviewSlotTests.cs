using System;
using Xunit;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Tests.Entities;

public class InterviewSlotTests
{
    [Fact]
    public void Constructor_EndTimeGreaterThanStartTime_Succeeds()
    {
        var startTime = DateTimeOffset.UtcNow;
        var endTime = startTime.AddHours(1);
        
        var slot = new InterviewSlot(Guid.NewGuid(), Guid.NewGuid(), startTime, endTime);
        
        Assert.Equal(startTime, slot.StartTime);
        Assert.Equal(endTime, slot.EndTime);
    }

    [Fact]
    public void Constructor_EndTimeEqualsStartTime_ThrowsArgumentException()
    {
        var startTime = DateTimeOffset.UtcNow;
        var endTime = startTime;

        var exception = Assert.Throws<ArgumentException>(() => new InterviewSlot(Guid.NewGuid(), Guid.NewGuid(), startTime, endTime));
        Assert.Contains("EndTime must be strictly greater than StartTime", exception.Message);
    }

    [Fact]
    public void Constructor_EndTimeLessThanStartTime_ThrowsArgumentException()
    {
        var startTime = DateTimeOffset.UtcNow;
        var endTime = startTime.AddHours(-1);

        var exception = Assert.Throws<ArgumentException>(() => new InterviewSlot(Guid.NewGuid(), Guid.NewGuid(), startTime, endTime));
        Assert.Contains("EndTime must be strictly greater than StartTime", exception.Message);
    }

    [Fact]
    public void Book_AvailableSlot_SucceedsAndIncrementsVersion()
    {
        var slot = new InterviewSlot(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1));
        
        Assert.Equal(InterviewSlotStatus.Available, slot.Status);
        Assert.Equal(1, slot.Version);

        slot.Book();

        Assert.Equal(InterviewSlotStatus.Booked, slot.Status);
        Assert.Equal(2, slot.Version);
    }

    [Fact]
    public void Book_AlreadyBooked_ThrowsException()
    {
        var slot = new InterviewSlot(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1));
        slot.Book();

        var exception = Assert.Throws<InvalidOperationException>(() => slot.Book());
        Assert.Contains("Cannot book an interview slot", exception.Message);
    }

    [Fact]
    public void Cancel_AvailableSlot_Succeeds()
    {
        var slot = new InterviewSlot(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1));
        
        slot.Cancel();

        Assert.Equal(InterviewSlotStatus.Cancelled, slot.Status);
    }

    [Fact]
    public void Cancel_AlreadyCancelled_ThrowsException()
    {
        var slot = new InterviewSlot(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1));
        slot.Cancel();

        var exception = Assert.Throws<InvalidOperationException>(() => slot.Cancel());
        Assert.Contains("Slot is already cancelled", exception.Message);
    }
}

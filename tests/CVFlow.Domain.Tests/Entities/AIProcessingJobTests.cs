using System;
using Xunit;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Tests.Entities;

public class AIProcessingJobTests
{
    [Fact]
    public void Property_RetryCount_NonNegative_Succeeds()
    {
        var job = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Job, Guid.NewGuid(), "Type", "Payload");
        
        job.RetryCount = 0;
        Assert.Equal(0, job.RetryCount);

        job.RetryCount = 5;
        Assert.Equal(5, job.RetryCount);
    }

    [Fact]
    public void Property_RetryCount_Negative_ThrowsArgumentOutOfRangeException()
    {
        var job = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Job, Guid.NewGuid(), "Type", "Payload");

        Assert.Throws<ArgumentOutOfRangeException>(() => job.RetryCount = -1);
    }

    [Fact]
    public void Property_MaxRetries_NonNegative_Succeeds()
    {
        var job = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Job, Guid.NewGuid(), "Type", "Payload");
        
        job.MaxRetries = 0;
        Assert.Equal(0, job.MaxRetries);

        job.MaxRetries = 5;
        Assert.Equal(5, job.MaxRetries);
    }

    [Fact]
    public void Property_MaxRetries_Negative_ThrowsArgumentOutOfRangeException()
    {
        var job = new AIProcessingJob(Guid.NewGuid(), AIProcessingEntityType.Job, Guid.NewGuid(), "Type", "Payload");

        Assert.Throws<ArgumentOutOfRangeException>(() => job.MaxRetries = -1);
    }
}

using System;
using Xunit;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Tests.Entities;

public class InterviewTests
{
    [Fact]
    public void Constructor_SetsInitialState()
    {
        var candidateId = Guid.NewGuid();
        var jobId = Guid.NewGuid();
        var createdBy = Guid.NewGuid();

        var interview = new Interview(Guid.NewGuid(), candidateId, jobId, createdBy);

        Assert.Equal(candidateId, interview.CandidateId);
        Assert.Equal(jobId, interview.JobId);
        Assert.Equal(createdBy, interview.CreatedBy);
        Assert.Equal(InterviewStatus.Scheduled, interview.Status);
        Assert.Equal(InterviewApprovalStatus.Draft, interview.ApprovalStatus);
    }

    [Fact]
    public void Approve_TransitionsDraftToApproved()
    {
        var interview = new Interview(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        
        interview.Approve();
        
        Assert.Equal(InterviewApprovalStatus.Approved, interview.ApprovalStatus);
    }

    [Fact]
    public void Approve_DuplicateApproval_DoesNothing()
    {
        var interview = new Interview(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        interview.Approve();
        
        // This should not throw
        interview.Approve();
        
        Assert.Equal(InterviewApprovalStatus.Approved, interview.ApprovalStatus);
    }

    [Fact]
    public void Complete_ScheduledToCompleted_Succeeds()
    {
        var interview = new Interview(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        
        interview.Complete();
        
        Assert.Equal(InterviewStatus.Completed, interview.Status);
    }

    [Fact]
    public void Complete_AlreadyCompleted_ThrowsException()
    {
        var interview = new Interview(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        interview.Complete();
        
        var exception = Assert.Throws<InvalidOperationException>(() => interview.Complete());
        Assert.Contains("Cannot complete an interview", exception.Message);
    }

    [Fact]
    public void Cancel_ScheduledToCancelled_Succeeds()
    {
        var interview = new Interview(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        
        interview.Cancel();
        
        Assert.Equal(InterviewStatus.Cancelled, interview.Status);
    }

    [Fact]
    public void Cancel_AlreadyCancelled_ThrowsException()
    {
        var interview = new Interview(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        interview.Cancel();
        
        var exception = Assert.Throws<InvalidOperationException>(() => interview.Cancel());
        Assert.Contains("Cannot cancel an interview", exception.Message);
    }
}

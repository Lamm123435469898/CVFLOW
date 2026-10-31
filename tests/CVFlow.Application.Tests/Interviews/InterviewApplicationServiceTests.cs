using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Auth;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Interviews;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Moq;
using Xunit;

namespace CVFlow.Application.Tests.Interviews;

public class InterviewApplicationServiceTests
{
    private static readonly Guid AuthenticatedActor = Guid.Parse("34000000-0000-0000-0000-000000000001");
    private static readonly Guid AuthorizedJob = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private readonly Mock<IInterviewPersistence> _persistenceMock;
    private readonly Mock<ICandidateDecisionPersistence> _decisionPersistenceMock;
    private readonly Mock<IInterviewTokenService> _tokenServiceMock;
    private readonly Mock<IJobAccessAuthorizer> _authorizerMock;
    private readonly InterviewApplicationService _sut;

    public InterviewApplicationServiceTests()
    {
        _persistenceMock = new Mock<IInterviewPersistence>();
        _decisionPersistenceMock = new Mock<ICandidateDecisionPersistence>();
        _tokenServiceMock = new Mock<IInterviewTokenService>();
        _authorizerMock = new Mock<IJobAccessAuthorizer>();
        _authorizerMock.Setup(a => a.RequireRecruitmentActor()).Returns(AuthenticatedActor);
        _authorizerMock.Setup(a => a.RequireInterviewAccessAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(AuthorizedJob);
        _sut = new InterviewApplicationService(_persistenceMock.Object, _decisionPersistenceMock.Object, _tokenServiceMock.Object, _authorizerMock.Object);
    }

    [Fact]
    public async Task CreateInterviewAsync_WhenLatestDecisionIsShortlist_ShouldSucceed()
    {
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var decision = new CandidateDecision(Guid.NewGuid(), candidateId, jobId, Guid.NewGuid(), DecisionType.Shortlist, "{}");
        
        _decisionPersistenceMock.Setup(x => x.GetLatestDecisionAsync(jobId, candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(decision);

        _persistenceMock.Setup(x => x.CreateInterviewAsync(It.IsAny<Interview>(), It.IsAny<List<InterviewSlot>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Interview i, List<InterviewSlot> s, CancellationToken c) => i);

        var slots = new List<ProposedSlotDto>
        {
            new ProposedSlotDto { StartTime = DateTimeOffset.UtcNow, EndTime = DateTimeOffset.UtcNow.AddHours(1) }
        };

        var (interview, createdSlots) = await _sut.CreateInterviewAsync(jobId, candidateId, slots, CancellationToken.None);

        Assert.NotNull(interview);
        Assert.Equal(InterviewStatus.Scheduled, interview.Status);
        Assert.Equal(InterviewApprovalStatus.Draft, interview.ApprovalStatus);
        Assert.Equal(AuthenticatedActor, interview.CreatedBy);
    }

    [Fact]
    public async Task CreateInterviewAsync_WhenLatestDecisionIsReject_ShouldThrow()
    {
        var jobId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var decision = new CandidateDecision(Guid.NewGuid(), candidateId, jobId, Guid.NewGuid(), DecisionType.Reject, "{}");
        
        _decisionPersistenceMock.Setup(x => x.GetLatestDecisionAsync(jobId, candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(decision);

        var slots = new List<ProposedSlotDto>
        {
            new ProposedSlotDto { StartTime = DateTimeOffset.UtcNow, EndTime = DateTimeOffset.UtcNow.AddHours(1) }
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.CreateInterviewAsync(jobId, candidateId, slots, CancellationToken.None));
        Assert.Contains("Candidate must be Shortlisted", ex.Message);
    }

    [Fact]
    public async Task ApproveInterview_WhenDraft_ShouldTransitionAndCreateOutbox()
    {
        var interviewId = Guid.NewGuid();
        var interview = new Interview(interviewId, Guid.NewGuid(), AuthorizedJob);
        
        _persistenceMock.Setup(x => x.GetInterviewAsync(interviewId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(interview);

        await _sut.ApproveInterviewAsync(interviewId, CancellationToken.None);

        _persistenceMock.Verify(x => x.ApproveInterviewAsync(interviewId, It.Is<InterviewOutbox>(o => o.EventType == "InterviewApproved"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ApproveInterview_WhenAlreadyApproved_ShouldNotDuplicateOutbox()
    {
        var interviewId = Guid.NewGuid();
        var interview = new Interview(interviewId, Guid.NewGuid(), AuthorizedJob);
        interview.Approve(); // Already approved
        
        _persistenceMock.Setup(x => x.GetInterviewAsync(interviewId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(interview);

        await _sut.ApproveInterviewAsync(interviewId, CancellationToken.None);

        // Assert that ApproveInterviewAsync is not called on persistence
        _persistenceMock.Verify(x => x.ApproveInterviewAsync(It.IsAny<Guid>(), It.IsAny<InterviewOutbox>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SelectSlotAtomicAsync_WhenTokenInvalid_ShouldThrow()
    {
        var outId = Guid.Empty;
        var outCandidateId = Guid.Empty;
        _tokenServiceMock.Setup(x => x.ValidateInvitationToken(It.IsAny<string>(), out outId, out outCandidateId))
            .Returns(false);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _sut.SelectSlotAtomicAsync("bad-token", Guid.NewGuid(), 1, CancellationToken.None));
        Assert.Contains("tampered, or expired", ex.Message);
    }

    [Fact]
    public async Task SelectSlotAtomicAsync_WhenConcurrentConflict_ShouldThrowConcurrencyConflictException()
    {
        var interviewId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        
        _tokenServiceMock.Setup(x => x.ValidateInvitationToken("good-token", out interviewId, out candidateId))
            .Returns(true);

        var interview = new Interview(interviewId, candidateId, Guid.NewGuid());
        interview.Approve();
        
        _persistenceMock.Setup(x => x.GetInterviewAsync(interviewId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(interview);

        _persistenceMock.Setup(x => x.SelectSlotAtomicAsync(interviewId, It.IsAny<Guid>(), 1, It.IsAny<InterviewOutbox>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false); // Simulates 0 rows affected

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => _sut.SelectSlotAtomicAsync("good-token", Guid.NewGuid(), 1, CancellationToken.None));
    }
}

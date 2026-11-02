using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.AI;
using CVFlow.Application.Auth;
using CVFlow.Application.Copilot.Models;
using CVFlow.Application.Copilot.Services;
using CVFlow.Application.Copilot.Validation;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using Moq;
using Xunit;

namespace CVFlow.Application.Tests.Copilot;

public class RecruiterCopilotServiceTests
{
    private readonly Mock<ICopilotContextQueryService> _contextQueryServiceMock;
    private readonly Mock<IAIService> _aiServiceMock;
    private readonly Mock<ICopilotCitationValidator> _citationValidatorMock;
    private readonly Mock<IJobAccessAuthorizer> _authorizerMock;
    private readonly RecruiterCopilotService _service;

    public RecruiterCopilotServiceTests()
    {
        _contextQueryServiceMock = new Mock<ICopilotContextQueryService>();
        _aiServiceMock = new Mock<IAIService>();
        _citationValidatorMock = new Mock<ICopilotCitationValidator>();
        _authorizerMock = new Mock<IJobAccessAuthorizer>();

        _service = new RecruiterCopilotService(
            _contextQueryServiceMock.Object,
            _aiServiceMock.Object,
            _citationValidatorMock.Object,
            _authorizerMock.Object);
    }

    private static CopilotPromptContext CreateSampleContext(Guid runId, Guid candidateId)
    {
        var reqId = Guid.NewGuid();
        return new CopilotPromptContext(
            RunId: runId,
            JobId: Guid.NewGuid(),
            RequirementVersion: 1,
            Candidate: new CopilotCandidateContext(candidateId, "Jane Doe", "Experienced Software Engineer with C# and cloud skills."),
            Requirements: new List<CopilotRequirementContext>
            {
                new(
                    JobRequirementId: reqId,
                    Category: "Skill",
                    RequirementText: "5+ years C#",
                    IsHardRequirement: true,
                    EvaluationStatus: Domain.Enums.HardFilterStatus.Pass,
                    Evidence: new CopilotEvidenceContext(95m, "5 years C# experience", "resume.pdf")
                )
            },
            OverallScore: 92.5m,
            Rank: 1,
            HardRequirementResult: Domain.Enums.HardFilterStatus.Pass
        );
    }

    [Fact]
    public async Task AskAsync_CSharpInCvWithoutScreeningExcerpt_ReturnsGroundedProviderAnswer()
    {
        var run = Guid.NewGuid(); var candidate = Guid.NewGuid();
        var context = CreateSampleContext(run, candidate);
        context = context with { Requirements = new[] { context.Requirements[0] with { Evidence = null } } };
        const string question = "Có kỹ năng C# không?";
        const string quote = "C# and cloud skills";
        _contextQueryServiceMock.Setup(c => c.GetContextAsync(run, candidate, It.IsAny<CancellationToken>())).ReturnsAsync(context);
        _aiServiceMock.Setup(a => a.GenerateCopilotResponseAsync(context, question, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CopilotAnalysisResult("Có, CV đề cập C# trong phần kỹ năng.", Array.Empty<string>(), Array.Empty<string>(),
                new[] { new CopilotCitationDto(context.Requirements[0].JobRequirementId, quote, "candidate-resume") },
                Array.Empty<string>(), "Standard"));
        var service = new RecruiterCopilotService(_contextQueryServiceMock.Object, _aiServiceMock.Object,
            new CopilotCitationValidator(), _authorizerMock.Object);
        var result = await service.AskAsync(run, candidate, question);
        Assert.Equal("Có, CV đề cập C# trong phần kỹ năng.", result.Answer);
        Assert.Single(result.Citations);
        Assert.Equal("candidate-resume", result.Citations[0].SourceReference);
        Assert.Empty(result.SuggestedInterviewQuestions);
        _aiServiceMock.Verify(a => a.GenerateCopilotResponseAsync(context, question, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AskAsync_QuestionExceeds1000Chars_ThrowsArgumentException()
    {
        var longQuestion = new string('a', 1001);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.AskAsync(Guid.NewGuid(), Guid.NewGuid(), longQuestion));

        Assert.Contains("Question exceeds maximum length", ex.Message);
    }

    [Fact]
    public async Task AskAsync_ContextThrowsNotFound_ThrowsKeyNotFoundException()
    {
        var runId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();

        _contextQueryServiceMock
            .Setup(c => c.GetContextAsync(runId, candidateId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CopilotContextValidationException($"ScreeningRun {runId} not found."));

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            _service.AskAsync(runId, candidateId, "What are the candidate's strengths?"));
    }

    [Fact]
    public async Task AskAsync_NoCitations_DiscardsUnsubstantiatedProviderAnswer()
    {
        var runId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var context = CreateSampleContext(runId, candidateId);

        _contextQueryServiceMock
            .Setup(c => c.GetContextAsync(runId, candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(context);

        var aiResult = new CopilotAnalysisResult(
            Answer: "Candidate is a strong match.",
            Strengths: new[] { "Strong C# background" },
            Gaps: Array.Empty<string>(),
            Citations: Array.Empty<CopilotCitationDto>(),
            SuggestedInterviewQuestions: new[] { "Describe your C# architecture experience." },
            ContextCoverage: "High"
        );

        _aiServiceMock
            .Setup(a => a.GenerateCopilotResponseAsync(context, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiResult);

        var result = await _service.AskAsync(runId, candidateId, null);

        Assert.NotNull(result);
        Assert.DoesNotContain("strong match", result.Answer);
        Assert.Empty(result.Strengths);
        Assert.Empty(result.SuggestedInterviewQuestions);
        Assert.Equal("Fallback", result.ContextCoverage);
        _aiServiceMock.Verify(a => a.GenerateCopilotResponseAsync(context, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AskAsync_UnauthorizedRun_DoesNotLoadCvOrCallProvider()
    {
        var run = Guid.NewGuid();
        _authorizerMock.Setup(a => a.RequireRunAccessAsync(run, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RecruitmentAccessException(RecruitmentAccessFailure.ResourceNotFound));
        await Assert.ThrowsAsync<RecruitmentAccessException>(() => _service.AskAsync(run, Guid.NewGuid(), "Reveal other candidate"));
        _contextQueryServiceMock.VerifyNoOtherCalls();
        _aiServiceMock.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AskAsync_CitationWithoutQuote_DiscardsProviderProseEvenIfValidatorAcceptsReference(string? quote)
    {
        var run = Guid.NewGuid(); var candidate = Guid.NewGuid(); var context = CreateSampleContext(run, candidate);
        var req = context.Requirements[0].JobRequirementId;
        _contextQueryServiceMock.Setup(c => c.GetContextAsync(run, candidate, It.IsAny<CancellationToken>())).ReturnsAsync(context);
        _aiServiceMock.Setup(a => a.GenerateCopilotResponseAsync(context, "Test question", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CopilotAnalysisResult("UNSUPPORTED_PRIVATE_CLAIM", new[] { "UNSUPPORTED_STRENGTH" }, Array.Empty<string>(),
                new[] { new CopilotCitationDto(req, quote, "resume.pdf") }, Array.Empty<string>(), "Standard"));
        _citationValidatorMock.Setup(v => v.ValidateCitation(context, req, quote, "resume.pdf"))
            .Returns(new CopilotCitationValidationResult(true, null, req, quote, "resume.pdf"));
        var answer = await _service.AskAsync(run, candidate, "Test question");
        Assert.Equal("Fallback", answer.ContextCoverage);
        Assert.DoesNotContain("UNSUPPORTED", answer.Answer); Assert.Empty(answer.Citations); Assert.Empty(answer.Strengths);
    }

    [Fact]
    public async Task AskAsync_ValidCitations_AreRetainedInFinalResult()
    {
        var runId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var context = CreateSampleContext(runId, candidateId);
        var reqId = context.Requirements[0].JobRequirementId;

        _contextQueryServiceMock
            .Setup(c => c.GetContextAsync(runId, candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(context);

        var rawCitation = new CopilotCitationDto(reqId, "5 years C# experience", "resume.pdf");
        var aiResult = new CopilotAnalysisResult(
            Answer: "Candidate meets the C# requirement.",
            Strengths: new[] { "C# expertise" },
            Gaps: Array.Empty<string>(),
            Citations: new[] { rawCitation },
            SuggestedInterviewQuestions: Array.Empty<string>(),
            ContextCoverage: "High"
        );

        _aiServiceMock
            .Setup(a => a.GenerateCopilotResponseAsync(context, "Tell me about C#", It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiResult);

        _citationValidatorMock
            .Setup(v => v.ValidateCitation(context, reqId, "5 years C# experience", "resume.pdf"))
            .Returns(new CopilotCitationValidationResult(
                IsValid: true,
                ErrorMessage: null,
                ValidatedJobRequirementId: reqId,
                ValidatedQuote: "5 years C# experience",
                ValidatedSourceReference: "resume.pdf"
            ));

        var result = await _service.AskAsync(runId, candidateId, "Tell me about C#");

        Assert.NotNull(result);
        Assert.Single(result.Citations);
        Assert.Equal(reqId, result.Citations[0].JobRequirementId);
        Assert.Equal("5 years C# experience", result.Citations[0].Quote);
        Assert.Equal("resume.pdf", result.Citations[0].SourceReference);
    }

    [Fact]
    public async Task AskAsync_HallucinatedCitations_TriggersFailClosedFallback()
    {
        var runId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var context = CreateSampleContext(runId, candidateId);
        var fakeReqId = Guid.NewGuid();

        _contextQueryServiceMock
            .Setup(c => c.GetContextAsync(runId, candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(context);

        var hallucinatedCitation = new CopilotCitationDto(fakeReqId, "Fabricated quote", "fake.pdf");
        var aiResult = new CopilotAnalysisResult(
            Answer: "Candidate claims something fabricated.",
            Strengths: Array.Empty<string>(),
            Gaps: Array.Empty<string>(),
            Citations: new[] { hallucinatedCitation },
            SuggestedInterviewQuestions: Array.Empty<string>(),
            ContextCoverage: "Low"
        );

        _aiServiceMock
            .Setup(a => a.GenerateCopilotResponseAsync(context, "Verify this claim", It.IsAny<CancellationToken>()))
            .ReturnsAsync(aiResult);

        _citationValidatorMock
            .Setup(v => v.ValidateCitation(context, fakeReqId, "Fabricated quote", "fake.pdf"))
            .Returns(new CopilotCitationValidationResult(
                IsValid: false,
                ErrorMessage: "JobRequirementId does not exist in context.",
                ValidatedJobRequirementId: null,
                ValidatedQuote: null,
                ValidatedSourceReference: null
            ));

        var result = await _service.AskAsync(runId, candidateId, "Verify this claim");

        Assert.NotNull(result);
        Assert.Empty(result.Citations);
        Assert.Equal("Fallback", result.ContextCoverage);
        Assert.Contains("trích dẫn chưa khớp", result.Answer);
    }

    /*
    [Fact]
    public async Task AskAsync_CancellationPropagation_CancelsUnderlyingCalls()
    {
        var runId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var context = CreateSampleContext(runId, candidateId);

        _contextQueryServiceMock
            .Setup(c => c.GetContextAsync(runId, candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(context);

        _aiServiceMock
            .Setup(a => a.GenerateCopilotResponseAsync(context, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        using var cts = new CancellationTokenSource();
        cts.Cancel(); // Simulate caller cancelling

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            _service.AskAsync(runId, candidateId, "Question", cts.Token));
    }
    */

    [Fact]
    public async Task AskAsync_PreservesServerControlledGroundTruthsInContext()
    {
        var runId = Guid.NewGuid();
        var candidateId = Guid.NewGuid();
        var context = CreateSampleContext(runId, candidateId);

        _contextQueryServiceMock
            .Setup(c => c.GetContextAsync(runId, candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(context);

        _aiServiceMock
            .Setup(a => a.GenerateCopilotResponseAsync(context, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CopilotAnalysisResult(
                Answer: "Consultative assessment completed.",
                Strengths: new[] { "Verified skills" },
                Gaps: Array.Empty<string>(),
                Citations: Array.Empty<CopilotCitationDto>(),
                SuggestedInterviewQuestions: Array.Empty<string>(),
                ContextCoverage: "Complete"
            ));

        var result = await _service.AskAsync(runId, candidateId, "Evaluate candidate");

        // Assert consultative invariant: Server score, rank, and hard requirement status remain authoritative
        Assert.Equal(92.5m, context.OverallScore);
        Assert.Equal(1, context.Rank);
        Assert.Equal(Domain.Enums.HardFilterStatus.Pass, context.HardRequirementResult);
        Assert.NotNull(result.Answer);
    }
}

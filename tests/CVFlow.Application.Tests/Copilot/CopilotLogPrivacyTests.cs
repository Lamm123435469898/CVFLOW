using CVFlow.Application.AI;
using CVFlow.Application.Auth;
using CVFlow.Application.Copilot.Models;
using CVFlow.Application.Copilot.Services;
using CVFlow.Application.Copilot.Validation;
using CVFlow.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace CVFlow.Application.Tests.Copilot;

public sealed class CopilotLogPrivacyTests
{
    private sealed class Capture : ILogger<RecruiterCopilotService>
    {
        internal readonly List<string> Text = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> format) =>
            Text.Add(format(state, error) + error?.ToString());
    }
    [Fact]
    public async Task MaliciousProviderReference_IsRejectedWithoutEchoingItsContentsToLogs()
    {
        const string sentinel = "SYNTHETIC_PRIVATE_REFERENCE\nforged-log-entry";
        var req = Guid.NewGuid();
        var context = new CopilotPromptContext(Guid.NewGuid(), Guid.NewGuid(), 1,
            new(Guid.NewGuid(), "Synthetic", "Synthetic C# API evidence"),
            new[] { new CopilotRequirementContext(req, "Skills", "C# API", false, null, new(80, "C# API evidence", "approved-source")) });
        var query = new Mock<ICopilotContextQueryService>();
        query.Setup(q => q.GetContextAsync(context.RunId, context.Candidate.CandidateId, It.IsAny<CancellationToken>())).ReturnsAsync(context);
        var ai = new Mock<IAIService>();
        ai.Setup(a => a.GenerateCopilotResponseAsync(context, null, It.IsAny<CancellationToken>())).ReturnsAsync(
            new CopilotAnalysisResult("untrusted answer", Array.Empty<string>(), Array.Empty<string>(),
                new[] { new CopilotCitationDto(req, "C# API evidence", sentinel) }, Array.Empty<string>(), "Standard"));
        var log = new Capture();
        var service = new RecruiterCopilotService(query.Object, ai.Object, new CopilotCitationValidator(), Mock.Of<IJobAccessAuthorizer>(), log);
        var result = await service.AskAsync(context.RunId, context.Candidate.CandidateId, null);
        Assert.Equal("Fallback", result.ContextCoverage); Assert.Empty(result.Citations);
        Assert.Single(log.Text);
        Assert.True(!log.Text[0].Contains(sentinel) && !log.Text[0].Contains("forged-log-entry"), "Untrusted reference leaked to logs");
    }
}

using System.Text.Json;
using CVFlow.Api.Controllers;
using CVFlow.Application.AI.Exceptions;
using CVFlow.Application.Copilot.Services;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Controllers;

public sealed class CopilotFailurePrivacyTests
{
    private sealed class Capture : ILogger<ScreeningRunsController>
    {
        internal readonly List<string> Text = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> format) =>
            Text.Add(format(state, error) + error?.ToString());
    }
    [Theory]
    [InlineData("argument", 400)]
    [InlineData("missing", 404)]
    [InlineData("context", 409)]
    [InlineData("configuration", 503)]
    [InlineData("provider", 503)]
    [InlineData("format", 502)]
    [InlineData("budget", 503)]
    public async Task ErrorResponsesAndApplicationLogs_DoNotEchoExceptionMaterial(string kind, int status)
    {
        const string sentinel = "SYNTHETIC_PRIVATE_ERROR_MATERIAL";
        Exception error = kind switch
        {
            "argument" => new ArgumentException(sentinel), "missing" => new KeyNotFoundException(sentinel),
            "context" => new CopilotContextValidationException(sentinel), "configuration" => new AIConfigurationException(sentinel),
            "provider" => new AIEngineException(sentinel, new IOException(sentinel), isTransient: true),
            "budget" => new AIRequestBudgetException(unconfirmed: true), _ => new FormatException(sentinel)
        };
        var service = new Mock<IRecruiterCopilotService>();
        service.Setup(s => s.AskAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), null, It.IsAny<CancellationToken>())).ThrowsAsync(error);
        var log = new Capture();
        var controller = new ScreeningRunsController(Mock.Of<IRecruiterReviewQueryService>(), service.Object, log);
        var result = await controller.AskCopilot(Guid.NewGuid(), Guid.NewGuid(), null, default);
        var response = Assert.IsAssignableFrom<ObjectResult>(result.Result);
        Assert.Equal(status, response.StatusCode);
        Assert.True(!JsonSerializer.Serialize(response.Value).Contains(sentinel), "Private material leaked in response");
        Assert.NotEmpty(log.Text);
        Assert.True(log.Text.All(t => !t.Contains(sentinel)), "Private material leaked in application log");
    }
}

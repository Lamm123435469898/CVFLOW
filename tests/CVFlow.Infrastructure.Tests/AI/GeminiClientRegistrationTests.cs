using CVFlow.Application.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Xunit;

namespace CVFlow.Infrastructure.Tests.AI;

public class GeminiClientRegistrationTests
{
    [Theory]
    [InlineData(nameof(IAIService))]
    [InlineData(nameof(IEmbeddingService))]
    public void ActualNamedClient_DisablesRedirectsAndCookies_AndRedactsCredentialHeaders(string name)
    {
        var services = new ServiceCollection(); services.AddLogging();
        // Configuration/build only. No DbContext, connection, SendAsync or provider is invoked.
        services.AddInfrastructure("Host=127.0.0.1;Port=1;Database=synthetic_not_used;Username=synthetic_not_used");
        using var provider = services.BuildServiceProvider();
        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(name);
        while (handler is DelegatingHandler wrapper) handler = wrapper.InnerHandler!;
        var primary = Assert.IsType<HttpClientHandler>(handler);
        Assert.False(primary.AllowAutoRedirect); Assert.False(primary.UseCookies);
        var policy = provider.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>().Get(name).ShouldRedactHeaderValue;
        Assert.True(policy("x-goog-api-key")); Assert.True(policy("Authorization"));
    }
}

using CVFlow.Api.Tests.Helpers;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace CVFlow.Api.Tests.Auth;

public sealed class ProviderBudgetStartupTests : IClassFixture<SafeWebApplicationFactory>
{
    private readonly SafeWebApplicationFactory factory;
    public ProviderBudgetStartupTests(SafeWebApplicationFactory factory) => this.factory = factory;
    [Fact]
    public void ActualBootstrap_RejectsBudgetWithWorkers_BeforeDatabaseOrProviderResolution()
    {
        using var app = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ProviderBudget:Enabled", "true"); b.UseSetting("ProviderBudget:MaxRequestsPerUtcDay", "7");
            b.UseSetting("Workers:Enabled", "true");
            // Deliberately invalid. The rollout guard must win before this is used.
            b.UseSetting("ConnectionStrings:DefaultConnection", "invalid-synthetic-not-a-connection-string");
        });
        var error = Assert.ThrowsAny<Exception>(() => app.CreateClient());
        var found = false;
        for (Exception? current = error; current != null; current = current.InnerException)
            found |= current is InvalidOperationException && current.Message.Contains("Provider budget rollout requires Workers:Enabled=false", StringComparison.Ordinal);
        Assert.True(found, "Expected rollout refusal was not the startup failure");
    }
}

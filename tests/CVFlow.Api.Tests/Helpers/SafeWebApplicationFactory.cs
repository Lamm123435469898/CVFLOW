using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CVFlow.Api.Tests.Helpers;

// Controller/auth tests must not start queue workers or retention against configured databases.
// Worker tests construct and start their specific worker explicitly with fake HTTP.
public class SafeWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Test diagnostics must not require Windows Event Log privileges.
        builder.ConfigureLogging(logging => logging.ClearProviders().AddConsole());
        builder.ConfigureTestServices(services =>
        {
            // These controller fixtures isolate existing JWT/role behavior from the database.
            // AccountBearerValidation is exercised separately with the real validator + fake metadata.
            services.AddSingleton<CVFlow.Application.Auth.IAccountSessionValidator, SyntheticAccountSessionValidator>();
            foreach (var descriptor in services.Where(x => x.ServiceType == typeof(IHostedService)).ToList())
                services.Remove(descriptor);
        });
    }

    private sealed class SyntheticAccountSessionValidator : CVFlow.Application.Auth.IAccountSessionValidator
    {
        public Task<bool> ValidateAsync(Guid id, string role, string version, CancellationToken ct) => Task.FromResult(true);
    }
}

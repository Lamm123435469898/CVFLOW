using CVFlow.Api.Tests.Helpers;
using CVFlow.Application.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace CVFlow.Api.Tests.Auth;

public sealed class ApiSecurityHeadersTests : IClassFixture<SafeWebApplicationFactory>
{
    private readonly SafeWebApplicationFactory factory;
    public ApiSecurityHeadersTests(SafeWebApplicationFactory factory) => this.factory = factory;
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ErrorAndUnavailableResponses_ReceiveHeadersWithoutDatabaseAccess(bool account)
    {
        using var client = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=dummy");
            b.UseSetting("JwtSettings:Secret", JwtTestHelper.TestSecret);
            b.UseSetting("JwtSettings:Issuer", JwtTestHelper.TestIssuer); b.UseSetting("JwtSettings:Audience", JwtTestHelper.TestAudience);
            b.ConfigureServices(s => s.AddSingleton(new AccountActionOptions { Enabled = false }));
        }).CreateClient();
        using var response = account ? await client.PostAsJsonAsync("/api/auth/password-reset/request", new { email = "synthetic@example.invalid" })
            : await client.GetAsync("/api/synthetic-missing-route");
        Assert.Equal(account ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.Contains("default-src 'none'", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
        if (account) Assert.True(response.Headers.CacheControl!.NoStore);
    }
}

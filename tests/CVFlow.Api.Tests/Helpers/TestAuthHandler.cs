using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CVFlow.Api.Tests.Helpers;

public class TestAuthHandlerOptions : AuthenticationSchemeOptions
{
    public Guid UserId { get; set; } = Guid.NewGuid();
    public string Role { get; set; } = "Recruiter";
}

/// <summary>
/// Test-only authentication handler. Used ONLY in tests that need a convenient pre-authenticated
/// principal for unrelated controller logic, NOT for testing JWT Bearer pipeline security.
///
/// Category A: Real-token tests (JwtPipelineTests) use real JWT tokens — no TestAuthHandler.
/// Category B: Controller convenience tests may use TestAuthHandler to avoid real JWT complexity
///             for tests that aren't about authentication itself.
/// </summary>
public class TestAuthHandler : AuthenticationHandler<TestAuthHandlerOptions>
{
    public const string SchemeName = "TestAuth";

    public TestAuthHandler(
        IOptionsMonitor<TestAuthHandlerOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var claims = new List<Claim>
        {
            new Claim("sub", Options.UserId.ToString()),
            new Claim(ClaimTypes.Role, Options.Role)
        };

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

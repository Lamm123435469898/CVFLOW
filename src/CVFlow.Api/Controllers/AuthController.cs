using System.Threading;
using System.Threading.Tasks;
using CVFlow.Api.Models.Auth;
using CVFlow.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.RateLimiting;

namespace CVFlow.Api.Controllers;

[ApiController]
[Route("api/auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(16 * 1024)]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ILogger<AuthController> _logger;

    public AuthController(IAuthService authService, ILogger<AuthController> logger)
    {
        _authService = authService;
        _logger = logger;
    }

    /// <summary>
    /// Authenticates a user with email and password.
    /// Returns a JWT access token on success.
    /// On failure, always returns 401 with a generic message to avoid leaking
    /// whether the email is registered, the password is wrong, or the account is inactive.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting("auth-login")]
    public async Task<ActionResult<LoginResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        // Authentication logs do not need email/password/token or account enumeration data.
        _logger.LogInformation("Login attempt received.");

        var result = await _authService.LoginAsync(request.Email, request.Password, cancellationToken);

        if (!result.Success)
        {
            // Uniform failure — do not distinguish: unknown email / wrong password / inactive user
            return Unauthorized(new { Error = "Invalid email or password." });
        }

        var response = new LoginResponse
        {
            AccessToken = result.Token!,
            ExpiresAt = result.ExpiresAt!.Value,
            UserId = result.User!.Id,
            Role = result.User.Role.ToString()
        };

        return Ok(response);
    }

    [Authorize(Roles = "Recruiter,Admin,Candidate")]
    [HttpPost("logout-all")]
    [EnableRateLimiting("auth-session")]
    public async Task<IActionResult> LogoutAll(
        [FromServices] ICurrentUser actor,
        [FromServices] IAccountSessionStore sessions,
        CancellationToken ct)
    {
        if (!actor.IsAuthenticated || actor.UserId == Guid.Empty) return Unauthorized();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(System.TimeSpan.FromSeconds(10));
        try
        {
            var revoked = await sessions.RevokeAllAsync(actor.UserId, deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
            return revoked ? NoContent() : Unauthorized();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            // A stamp update may already have committed. Do not claim rollback,
            // repeat revocation or tell the client that nothing changed.
            return StatusCode(503, new { error = "Chưa xác nhận được kết quả đăng xuất mọi phiên. Hãy đăng nhập lại; không tự gửi lại thao tác." });
        }
    }
}

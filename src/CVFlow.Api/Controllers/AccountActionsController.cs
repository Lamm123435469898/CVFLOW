using CVFlow.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CVFlow.Api.Controllers;

[ApiController, AllowAnonymous, Route("api/auth"), RequestSizeLimit(16 * 1024)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[EnableRateLimiting("auth-login")]
public sealed class AccountActionsController(AccountActionService actions) : ControllerBase
{
    public sealed class EmailBody { public string Email { get; set; } = ""; }
    public sealed class TokenBody { public string Token { get; set; } = ""; public string? Password { get; set; } }

    [HttpPost("email-verification/request")]
    public Task<IActionResult> RequestVerification(EmailBody body, CancellationToken ct) => RequestAction(body, AccountActionPurpose.VerifyEmail, ct);
    [HttpPost("password-reset/request")]
    public Task<IActionResult> RequestReset(EmailBody body, CancellationToken ct) => RequestAction(body, AccountActionPurpose.ResetPassword, ct);
    [HttpPost("email-verification/confirm")]
    public Task<IActionResult> Verify(TokenBody body, CancellationToken ct) => Confirm(body, AccountActionPurpose.VerifyEmail, ct);
    [HttpPost("password-reset/confirm")]
    public Task<IActionResult> Reset(TokenBody body, CancellationToken ct) => Confirm(body, AccountActionPurpose.ResetPassword, ct);

    private async Task<IActionResult> RequestAction(EmailBody body, AccountActionPurpose purpose, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(10));
        Response.Headers["Referrer-Policy"] = "no-referrer";
        try
        {
            await actions.RequestAsync(body.Email, purpose, deadline.Token);
            return Accepted(new { message = "Yêu cầu đã được tiếp nhận. Phản hồi này không xác nhận tài khoản tồn tại hay email đã được giao." });
        }
        catch (AccountActionUnavailableException) { return StatusCode(503, new { error = "Chức năng tài khoản chưa sẵn sàng." }); }
        catch (AccountActionInputException) { return BadRequest(new { error = "Dữ liệu yêu cầu không hợp lệ." }); }
    }
    private async Task<IActionResult> Confirm(TokenBody body, AccountActionPurpose purpose, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(10));
        Response.Headers["Referrer-Policy"] = "no-referrer";
        try
        {
            return await actions.RedeemAsync(body.Token, purpose, body.Password, deadline.Token)
                ? NoContent() : BadRequest(new { error = "Liên kết không hợp lệ, đã dùng hoặc hết hạn." });
        }
        catch (AccountActionUnavailableException) { return StatusCode(503, new { error = "Chức năng tài khoản chưa sẵn sàng." }); }
        catch (AccountActionInputException) { return BadRequest(new { error = "Dữ liệu yêu cầu không hợp lệ." }); }
    }
}

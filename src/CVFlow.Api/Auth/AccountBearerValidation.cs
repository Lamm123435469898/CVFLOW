using System.Security.Claims;
using CVFlow.Application.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace CVFlow.Api.Auth;

public static class AccountBearerValidation
{
    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        await HttpContextCurrentUser.ValidateBearerIdentityAsync(context);
        if (context.Result?.Failure != null) return;
        var principal = context.Principal!;
        var subjects = principal.FindAll("sub").ToArray();
        var roles = principal.FindAll(ClaimTypes.Role).ToArray();
        var versions = principal.FindAll(AccountSessionVersion.Claim).ToArray();
        if (subjects.Length != 1 || roles.Length != 1 || versions.Length != 1 ||
            !Guid.TryParse(subjects[0].Value, out var userId))
        { context.Fail("Invalid account session."); return; }
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(context.HttpContext.RequestAborted);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            var validator = context.HttpContext.RequestServices.GetRequiredService<IAccountSessionValidator>();
            var valid = await validator.ValidateAsync(userId, roles[0].Value, versions[0].Value, deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
            if (!valid)
                context.Fail("Invalid account session.");
        }
        catch (Exception) when (!context.HttpContext.RequestAborted.IsCancellationRequested)
        {
            // Fail closed on unavailable metadata; never log claims, credentials or DB errors here.
            context.Fail("Account session could not be verified.");
        }
    }
}

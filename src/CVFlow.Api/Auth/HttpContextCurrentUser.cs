using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Threading.Tasks;
using CVFlow.Application.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;

namespace CVFlow.Api.Auth;

/// <summary>
/// API-layer adapter that resolves the current authenticated user from the validated JWT claims
/// in HttpContext.User. Never fabricates or proxies an unauthenticated identity.
///
/// Claim mapping note: By default, Microsoft's JWT Bearer middleware maps the JWT "sub" claim to
/// ClaimTypes.NameIdentifier (the long URN form). This implementation explicitly reads both the
/// canonical JwtRegisteredClaimNames.Sub ("sub") AND the mapped ClaimTypes.NameIdentifier so the
/// resolution is unambiguous regardless of the configured mapping behavior.
/// </summary>
public sealed class HttpContextCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public bool IsAuthenticated
    {
        get
        {
            var principal = _httpContextAccessor.HttpContext?.User;
            if (principal?.Identity?.IsAuthenticated != true)
                return false;

            // Only consider authenticated if we can resolve a valid Guid identity.
            return TryResolveUserId(principal, out _);
        }
    }

    public Guid UserId
    {
        get
        {
            var principal = _httpContextAccessor.HttpContext?.User;
            if (principal?.Identity?.IsAuthenticated != true)
                throw new InvalidOperationException("Cannot access UserId from an unauthenticated request.");

            if (!TryResolveUserId(principal, out var userId))
                throw new InvalidOperationException("Authenticated request is missing a valid UserId claim.");

            return userId;
        }
    }

    public bool IsInRole(string role)
    {
        var principal = _httpContextAccessor.HttpContext?.User;
        return principal?.Identity?.IsAuthenticated == true && TryResolveUserId(principal, out _) &&
            !string.IsNullOrWhiteSpace(role) && principal.IsInRole(role);
    }

    // The bearer hook and request adapter deliberately use the same identity parser.
    public static Task ValidateBearerIdentityAsync(TokenValidatedContext context)
    {
        if (context.Principal?.Identity?.IsAuthenticated != true ||
            !TryResolveUserId(context.Principal, out _))
            context.Fail("Invalid authenticated identity.");

        return Task.CompletedTask;
    }

    /// <summary>
    /// Resolves the canonical UserId from the ClaimsPrincipal.
    /// Checks "sub" (raw JWT claim) first, then ClaimTypes.NameIdentifier (ASP.NET mapping).
    /// Returns false if the value is missing or not a valid Guid — never returns Guid.Empty.
    /// </summary>
    private static bool TryResolveUserId(ClaimsPrincipal principal, out Guid userId)
    {
        userId = Guid.Empty;

        // Primary: raw "sub" claim as set by JwtSecurityTokenHandler when MapInboundClaims = false
        var subValue = principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
                    // Fallback: mapped NameIdentifier (default ASP.NET claim remapping)
                    ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(subValue))
            return false;

        if (!Guid.TryParse(subValue, out var parsed) || parsed == Guid.Empty)
            return false;

        userId = parsed;
        return true;
    }
}

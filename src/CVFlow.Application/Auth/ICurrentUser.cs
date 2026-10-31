using System;

namespace CVFlow.Application.Auth;

/// <summary>
/// Represents the authenticated actor for the current request.
/// Application layer only. Must NOT depend on ASP.NET Core, HttpContext, or ClaimsPrincipal.
/// </summary>
public interface ICurrentUser
{
    /// <summary>The authenticated user's unique identifier.</summary>
    Guid UserId { get; }

    /// <summary>Whether the current request is authenticated.</summary>
    bool IsAuthenticated { get; }

    /// <summary>Evaluates a role against the authenticated server-side identity.</summary>
    bool IsInRole(string role);
}

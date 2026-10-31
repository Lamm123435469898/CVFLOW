using System;

namespace CVFlow.Api.Models.Auth;

/// <summary>
/// Safe login response. Never contains PasswordHash, signing key, or internal EF entities.
/// </summary>
public class LoginResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public Guid UserId { get; set; }
    public string Role { get; set; } = string.Empty;
}

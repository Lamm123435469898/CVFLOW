using CVFlow.Domain.Entities;

namespace CVFlow.Application.Auth;

public class LoginResult
{
    public bool Success { get; }
    public string? Token { get; }
    public DateTime? ExpiresAt { get; }
    public string? ErrorMessage { get; }
    public User? User { get; }

    private LoginResult(bool success, string? token, DateTime? expiresAt, string? errorMessage, User? user)
    {
        Success = success;
        Token = token;
        ExpiresAt = expiresAt;
        ErrorMessage = errorMessage;
        User = user;
    }

    public static LoginResult SuccessResult(string token, DateTime expiresAt, User user) 
        => new(true, token, expiresAt, null, user);

    public static LoginResult Failure(string errorMessage)
        => new(false, null, null, errorMessage, null);
}

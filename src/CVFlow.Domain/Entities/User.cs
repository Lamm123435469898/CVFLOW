using System;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Entities;

public class User
{
    public Guid Id { get; init; }
    public string Email { get; init; } = null!;
    public string PasswordHash { get; init; } = null!;
    public UserRole Role { get; init; }
    public bool IsActive { get; init; } = true;
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

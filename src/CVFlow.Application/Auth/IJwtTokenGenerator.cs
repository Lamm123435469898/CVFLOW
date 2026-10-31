using System;
using CVFlow.Domain.Entities;

namespace CVFlow.Application.Auth;

public interface IJwtTokenGenerator
{
    (string Token, DateTime ExpiresAt) GenerateToken(User user);
}

using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace CVFlow.Api.Tests.Helpers;

/// <summary>
/// Generates real JWT tokens for use in JWT pipeline security tests (Category A).
/// Uses test-only fake secrets — clearly labeled, never committed as real secrets.
/// </summary>
public static class JwtTestHelper
{
    // Clearly fake test-only secret — at least 32 bytes for HMAC-SHA256
    public const string TestSecret = "test-only-fake-secret-not-for-production-use-min-32bytes";
    public const string TestIssuer = "CVFlow";
    public const string TestAudience = "CVFlow";

    public static string GenerateToken(
        Guid userId,
        string role = "Recruiter",
        string? issuer = null,
        string? audience = null,
        string? secret = null,
        DateTime? expires = null)
    {
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(secret ?? TestSecret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(ClaimTypes.Role, role),
            new Claim(CVFlow.Application.Auth.AccountSessionVersion.Claim, "0")
        };

        var token = new JwtSecurityToken(
            issuer: issuer ?? TestIssuer,
            audience: audience ?? TestAudience,
            claims: claims,
            expires: expires ?? DateTime.UtcNow.AddMinutes(60),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>Generates an already-expired token for expiry validation tests.</summary>
    public static string GenerateExpiredToken(Guid userId, string role = "Recruiter")
        => GenerateToken(userId, role, expires: DateTime.UtcNow.AddMinutes(-5));

    /// <summary>Generates a token signed with a different (wrong) key.</summary>
    public static string GenerateWrongSignatureToken(Guid userId, string role = "Recruiter")
        => GenerateToken(userId, role, secret: "completely-different-wrong-secret-for-testing-min-32bytes");
}

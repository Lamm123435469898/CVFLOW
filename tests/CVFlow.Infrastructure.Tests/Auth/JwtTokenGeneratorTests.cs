using System;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using CVFlow.Application.Auth;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Auth;
using Microsoft.Extensions.Options;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Auth;

public class JwtTokenGeneratorTests
{
    [Fact]
    public void GenerateToken_ShouldCreateValidJwtTokenWithCorrectClaims()
    {
        var settings = new JwtSettings
        {
            Secret = "ThisIsAVerySecureSuperSecretKeyThatIsAtLeast32BytesLong!",
            Issuer = "CVFlowIssuer",
            Audience = "CVFlowAudience",
            ExpirationMinutes = 60
        };
        var options = Options.Create(settings);
        var sut = new JwtTokenGenerator(options);

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "recruiter@example.com",
            Role = UserRole.Recruiter
        };

        var (tokenString, expiresAt) = sut.GenerateToken(user);

        Assert.NotNull(tokenString);
        Assert.NotEqual(default, expiresAt);

        var handler = new JwtSecurityTokenHandler();
        var token = handler.ReadJwtToken(tokenString);

        Assert.Equal("CVFlowIssuer", token.Issuer);
        Assert.Contains(token.Audiences, a => a == "CVFlowAudience");

        var subClaim = token.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Sub);
        Assert.NotNull(subClaim);
        Assert.Equal(user.Id.ToString(), subClaim.Value);

        var roleClaim = token.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Role || c.Type == "role");
        Assert.NotNull(roleClaim);
        Assert.Equal(UserRole.Recruiter.ToString(), roleClaim.Value);
        Assert.Equal(AccountSessionVersion.From(user.UpdatedAt), token.Claims.Single(c => c.Type == AccountSessionVersion.Claim).Value);
    }

    [Fact]
    public void Constructor_WithEmptySecret_ShouldThrowArgumentException()
    {
        var settings = new JwtSettings { Secret = "" };
        var options = Options.Create(settings);
        
        var ex = Assert.Throws<ArgumentException>(() => new JwtTokenGenerator(options));
        Assert.Equal("JWT Secret is missing.", ex.Message);
    }

    [Fact]
    public void Constructor_WithShortSecret_ShouldThrowArgumentException()
    {
        var settings = new JwtSettings { Secret = "TooShort!" };
        var options = Options.Create(settings);
        
        var ex = Assert.Throws<ArgumentException>(() => new JwtTokenGenerator(options));
        Assert.Equal("JWT Secret must be at least 32 bytes long for HMAC-SHA256.", ex.Message);
    }
}

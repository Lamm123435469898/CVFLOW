using CVFlow.Infrastructure.Auth;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Auth;

public class PasswordHasherTests
{
    private readonly PasswordHasher _sut;

    public PasswordHasherTests()
    {
        _sut = new PasswordHasher();
    }

    [Fact]
    public void HashPassword_ShouldReturnHashedString()
    {
        var password = "SuperSecretPassword123!";
        var hash = _sut.HashPassword(password);
        
        Assert.NotNull(hash);
        Assert.NotEqual(password, hash);
        Assert.StartsWith("$2", hash);
    }

    [Fact]
    public void VerifyHashedPassword_WithCorrectPassword_ShouldReturnTrue()
    {
        var password = "SuperSecretPassword123!";
        var hash = _sut.HashPassword(password);
        
        var result = _sut.VerifyHashedPassword(hash, password);
        
        Assert.True(result);
    }

    [Fact]
    public void VerifyHashedPassword_WithIncorrectPassword_ShouldReturnFalse()
    {
        var password = "SuperSecretPassword123!";
        var hash = _sut.HashPassword(password);
        
        var result = _sut.VerifyHashedPassword(hash, "WrongPassword!");
        
        Assert.False(result);
    }
}

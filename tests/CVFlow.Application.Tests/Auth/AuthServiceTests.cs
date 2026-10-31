using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Moq;
using Xunit;

namespace CVFlow.Application.Tests.Auth;

public class AuthServiceTests
{
    private readonly Mock<IUserPersistence> _userPersistenceMock;
    private readonly Mock<IPasswordHasher> _passwordHasherMock;
    private readonly Mock<IJwtTokenGenerator> _jwtTokenGeneratorMock;
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _userPersistenceMock = new Mock<IUserPersistence>();
        _passwordHasherMock = new Mock<IPasswordHasher>();
        _jwtTokenGeneratorMock = new Mock<IJwtTokenGenerator>();
        _sut = new AuthService(_userPersistenceMock.Object, _passwordHasherMock.Object, _jwtTokenGeneratorMock.Object);
    }

    [Fact]
    public async Task LoginAsync_WhenUserNotFound_ShouldReturnFailure()
    {
        _userPersistenceMock.Setup(x => x.GetUserByEmailAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        var result = await _sut.LoginAsync("test@example.com", "password");

        Assert.False(result.Success);
        Assert.Equal("Invalid email or password.", result.ErrorMessage);
        Assert.Null(result.Token);

        _passwordHasherMock.Verify(x => x.VerifyHashedPassword(It.IsAny<string>(), "password"), Times.Once);
    }

    [Fact]
    public async Task LoginAsync_WhenUserIsInactive_ShouldReturnFailure()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "test@example.com", IsActive = false };
        _userPersistenceMock.Setup(x => x.GetUserByEmailAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var result = await _sut.LoginAsync("test@example.com", "password");

        Assert.False(result.Success);
        Assert.Equal("Invalid email or password.", result.ErrorMessage);

        _passwordHasherMock.Verify(x => x.VerifyHashedPassword(It.IsAny<string>(), "password"), Times.Once);
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordIsIncorrect_ShouldReturnFailure()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "test@example.com", PasswordHash = "hash", IsActive = true };
        _userPersistenceMock.Setup(x => x.GetUserByEmailAsync("test@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        _passwordHasherMock.Setup(x => x.VerifyHashedPassword("hash", "wrongpassword"))
            .Returns(false);

        var result = await _sut.LoginAsync("test@example.com", "wrongpassword");

        Assert.False(result.Success);
        Assert.Equal("Invalid email or password.", result.ErrorMessage);
    }

    [Fact]
    public async Task LoginAsync_WhenValidCredentials_ShouldReturnSuccessWithToken()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "test@example.com", PasswordHash = "hash", IsActive = true, Role = UserRole.Recruiter };
        _userPersistenceMock.Setup(x => x.GetUserByEmailAsync("test@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        _passwordHasherMock.Setup(x => x.VerifyHashedPassword("hash", "correctpassword"))
            .Returns(true);

        var mockExpiresAt = DateTime.UtcNow.AddMinutes(60);
        _jwtTokenGeneratorMock.Setup(x => x.GenerateToken(user))
            .Returns(("jwt.token.string", mockExpiresAt));

        var result = await _sut.LoginAsync("test@example.com", "correctpassword");

        Assert.True(result.Success);
        Assert.Equal("jwt.token.string", result.Token);
        Assert.Equal(mockExpiresAt, result.ExpiresAt);
        Assert.Equal(user, result.User);
        Assert.Null(result.ErrorMessage);
    }

    [Theory]
    [InlineData("", "password")]
    [InlineData(" ", "password")]
    [InlineData("test@example.com", "")]
    [InlineData("test@example.com", " ")]
    public async Task LoginAsync_WhenEmailOrPasswordIsNullOrWhiteSpace_ShouldReturnFailure(string email, string password)
    {
        var result = await _sut.LoginAsync(email, password);

        Assert.False(result.Success);
        Assert.Equal("Invalid email or password.", result.ErrorMessage);
        
        // Ensure dummy verification was called
        _passwordHasherMock.Verify(x => x.VerifyHashedPassword(It.IsAny<string>(), password ?? "dummy"), Times.Once);
    }
}

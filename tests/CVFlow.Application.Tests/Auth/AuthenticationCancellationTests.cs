using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Moq;
using Xunit;

namespace CVFlow.Application.Tests.Auth;

public sealed class AuthenticationCancellationTests
{
    [Theory]
    [InlineData("before")]
    [InlineData("lookup")]
    [InlineData("hash")]
    [InlineData("verification")]
    public async Task CanceledLogin_DoesNotMintJwtEvenIfDependencyReturnsSuccess(string boundary)
    {
        using var cancel = new CancellationTokenSource();
        var user = new User { Id = Guid.NewGuid(), Email = "synthetic@example.invalid", PasswordHash = "synthetic-unusable",
            Role = UserRole.Candidate, IsActive = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
        var users = new Mock<IUserPersistence>();
        users.Setup(x => x.GetUserByEmailAsync(user.Email, It.IsAny<CancellationToken>())).Returns(() =>
        { if (boundary == "lookup") cancel.Cancel(); return Task.FromResult<User?>(user); });
        var hasher = new Mock<IPasswordHasher>();
        hasher.Setup(x => x.VerifyHashedPassword(It.IsAny<string>(), It.IsAny<string>())).Returns(() =>
        { if (boundary == "hash") cancel.Cancel(); return true; });
        var actions = new Mock<IAccountActionStore>();
        actions.Setup(x => x.MayLoginAsync(user.Id, It.IsAny<CancellationToken>())).Returns(() =>
        { if (boundary == "verification") cancel.Cancel(); return Task.FromResult(true); });
        var jwt = new Mock<IJwtTokenGenerator>();
        jwt.Setup(x => x.GenerateToken(user)).Returns(("synthetic-never-return-token", DateTime.UtcNow.AddMinutes(1)));
        if (boundary == "before") cancel.Cancel();
        var service = new AuthService(users.Object, hasher.Object, jwt.Object,
            new() { Enabled = boundary == "verification" }, actions.Object);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.LoginAsync(user.Email, "synthetic-only-password", cancel.Token));
        jwt.Verify(x => x.GenerateToken(It.IsAny<User>()), Times.Never);
        if (boundary == "before") { users.VerifyNoOtherCalls(); hasher.VerifyNoOtherCalls(); }
    }

    [Theory]
    [InlineData("before")]
    [InlineData("metadata")]
    [InlineData("verification")]
    public async Task CanceledSessionAssessment_DoesNotAcceptLateMetadata(string boundary)
    {
        using var cancel = new CancellationTokenSource(); var id = Guid.NewGuid();
        var state = new AccountSessionState(true, "Candidate", DateTime.UtcNow);
        var sessions = new Mock<IAccountSessionStore>();
        sessions.Setup(x => x.ReadAsync(id, It.IsAny<CancellationToken>())).Returns(() =>
        { if (boundary == "metadata") cancel.Cancel(); return Task.FromResult<AccountSessionState?>(state); });
        var actions = new Mock<IAccountActionStore>();
        actions.Setup(x => x.MayLoginAsync(id, It.IsAny<CancellationToken>())).Returns(() =>
        { if (boundary == "verification") cancel.Cancel(); return Task.FromResult(true); });
        if (boundary == "before") cancel.Cancel();
        var validator = new AccountSessionValidator(sessions.Object, new() { Enabled = boundary == "verification" }, actions.Object);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => validator.ValidateAsync(id, "Candidate", AccountSessionVersion.From(state.UpdatedAt), cancel.Token));
        if (boundary == "before") sessions.VerifyNoOtherCalls();
    }
}

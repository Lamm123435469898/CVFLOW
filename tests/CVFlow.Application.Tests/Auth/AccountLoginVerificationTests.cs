using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Moq;
using Xunit;

namespace CVFlow.Application.Tests.Auth;

public sealed class AccountLoginVerificationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PendingOrUnavailableVerification_NeverIssuesJwt(bool unavailable)
    {
        var user = new User { Id = Guid.NewGuid(), Email = "synthetic@example.invalid", PasswordHash = "synthetic",
            Role = UserRole.Candidate, IsActive = true, UpdatedAt = DateTime.UtcNow, CreatedAt = DateTime.UtcNow };
        var users = new Mock<IUserPersistence>(); users.Setup(s => s.GetUserByEmailAsync(user.Email, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        var hasher = new Mock<IPasswordHasher>(); hasher.Setup(h => h.VerifyHashedPassword("synthetic", It.IsAny<string>())).Returns(true);
        var jwt = new Mock<IJwtTokenGenerator>(MockBehavior.Strict); var actions = new Mock<IAccountActionStore>(MockBehavior.Strict);
        if (unavailable) actions.Setup(a => a.MayLoginAsync(user.Id, It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("synthetic"));
        else actions.Setup(a => a.MayLoginAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var result = await new AuthService(users.Object, hasher.Object, jwt.Object, new() { Enabled = true }, actions.Object)
            .LoginAsync(user.Email, "synthetic-password-only");
        Assert.False(result.Success); Assert.Null(result.Token); jwt.VerifyNoOtherCalls();
    }
    [Fact]
    public async Task PendingVerification_DeniesEvenAnOtherwiseValidSession()
    {
        var id = Guid.NewGuid(); var state = new AccountSessionState(true, "Candidate", DateTime.UtcNow);
        var sessions = new Mock<IAccountSessionStore>(); sessions.Setup(s => s.ReadAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(state);
        var actions = new Mock<IAccountActionStore>(); actions.Setup(s => s.MayLoginAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        Assert.False(await new AccountSessionValidator(sessions.Object, new() { Enabled = true }, actions.Object)
            .ValidateAsync(id, "Candidate", AccountSessionVersion.From(state.UpdatedAt), default));
    }
    [Fact]
    public async Task DisabledRollout_DoesNotReadUninstalledVerificationSchema()
    {
        var id = Guid.NewGuid(); var state = new AccountSessionState(true, "Recruiter", DateTime.UtcNow);
        var sessions = new Mock<IAccountSessionStore>(); sessions.Setup(s => s.ReadAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(state);
        var actions = new Mock<IAccountActionStore>(MockBehavior.Strict);
        Assert.True(await new AccountSessionValidator(sessions.Object, new() { Enabled = false }, actions.Object)
            .ValidateAsync(id, "Recruiter", AccountSessionVersion.From(state.UpdatedAt), default)); actions.VerifyNoOtherCalls();
    }
}

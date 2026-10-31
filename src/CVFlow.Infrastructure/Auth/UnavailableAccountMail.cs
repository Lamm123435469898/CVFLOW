using CVFlow.Application.Auth;

namespace CVFlow.Infrastructure.Auth;

// Production default. No transport, SMTP client, OAuth or secret lookup.
public sealed class UnavailableAccountMail : IAccountActionMail
{
    public bool IsAvailable => false;
    public Task SendAsync(AccountActionMail mail, CancellationToken ct) =>
        throw new AccountActionUnavailableException();
}

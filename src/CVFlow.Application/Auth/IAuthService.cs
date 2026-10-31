using System.Threading;
using System.Threading.Tasks;

namespace CVFlow.Application.Auth;

public interface IAuthService
{
    Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default);
}

using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Interfaces;

namespace CVFlow.Application.Auth;

public class AuthService : IAuthService
{
    private readonly IUserPersistence _userPersistence;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;
    private readonly AccountActionOptions _actions;
    private readonly IAccountActionStore? _actionStore;

    public AuthService(
        IUserPersistence userPersistence,
        IPasswordHasher passwordHasher,
        IJwtTokenGenerator jwtTokenGenerator, AccountActionOptions? actions = null, IAccountActionStore? actionStore = null)
    {
        _userPersistence = userPersistence;
        _passwordHasher = passwordHasher;
        _jwtTokenGenerator = jwtTokenGenerator;
        _actions = actions ?? new(); _actionStore = actionStore;
    }

    public async Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            // Dummy check for timing consistency even on null input
            _passwordHasher.VerifyHashedPassword("$2a$11$6FBoGhFYS00QgmvwZ/hM0u568Oqu0j63Q3xKzmhdhrmMdxcHUZEC.", password ?? "dummy");
            return LoginResult.Failure("Invalid email or password.");
        }

        var user = await _userPersistence.GetUserByEmailAsync(email.Trim().ToLowerInvariant(), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        
        bool isPasswordValid = false;
        if (user != null)
        {
            isPasswordValid = _passwordHasher.VerifyHashedPassword(user.PasswordHash, password);
        }
        else
        {
            // Dummy BCrypt hash verification to mitigate timing attacks for unknown emails
            _passwordHasher.VerifyHashedPassword("$2a$11$6FBoGhFYS00QgmvwZ/hM0u568Oqu0j63Q3xKzmhdhrmMdxcHUZEC.", password);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (user == null || !user.IsActive || !isPasswordValid)
        {
            return LoginResult.Failure("Invalid email or password.");
        }

        if (_actions.Enabled)
        {
            try
            {
                var allowed = _actionStore != null && await _actionStore.MayLoginAsync(user.Id, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (!allowed)
                    return LoginResult.Failure("Invalid email or password.");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception) { return LoginResult.Failure("Invalid email or password."); }
        }
        cancellationToken.ThrowIfCancellationRequested();
        var (token, expiresAt) = _jwtTokenGenerator.GenerateToken(user);
        return LoginResult.SuccessResult(token, expiresAt, user);
    }
}

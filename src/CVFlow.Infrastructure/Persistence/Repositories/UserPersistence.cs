using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Persistence.Repositories;

public class UserPersistence : IUserPersistence
{
    private readonly CVFlowDbContext _context;

    public UserPersistence(CVFlowDbContext context)
    {
        _context = context;
    }

    public async Task<User?> GetUserByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var normalized = email.Trim().ToLowerInvariant();
        // Preserve legacy records without bulk mutation. Case-colliding legacy accounts
        // fail closed rather than selecting an arbitrary identity or throwing a 500.
        var matches = await _context.Users.AsNoTracking().Where(u => u.Email.ToLower() == normalized)
            .OrderBy(u => u.Id).Take(2).ToListAsync(cancellationToken);
        return matches.Count == 1 ? matches[0] : null;
    }

    public async Task<User?> GetUserByIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await _context.Users.FindAsync(new object[] { userId }, cancellationToken);
    }
}

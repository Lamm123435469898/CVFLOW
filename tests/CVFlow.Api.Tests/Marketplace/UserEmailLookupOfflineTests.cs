using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CVFlow.Api.Tests.Marketplace;

public class UserEmailLookupOfflineTests
{
    [Fact] public async Task LegacyMixedCaseEmail_IsFoundUsingNormalizedInput()
    {
        using var db = Context(); var id = Guid.NewGuid();
        db.Users.Add(User(id, "Recruiter@Example.Invalid")); await db.SaveChangesAsync();
        var actual = await new UserPersistence(db).GetUserByEmailAsync("  RECRUITER@example.invalid ", default);
        Assert.Equal(id, actual!.Id);
    }
    [Fact] public async Task CaseCollidingLegacyUsers_FailClosedWithoutModifyingEither()
    {
        using var db = Context();
        db.Users.AddRange(User(Guid.NewGuid(), "Recruiter@Example.Invalid"), User(Guid.NewGuid(), "recruiter@example.invalid"));
        await db.SaveChangesAsync();
        Assert.Null(await new UserPersistence(db).GetUserByEmailAsync("recruiter@example.invalid", default));
        Assert.Equal(2, await db.Users.CountAsync());
    }
    private static User User(Guid id, string email) => new()
    { Id = id, Email = email, PasswordHash = "synthetic-unused", Role = UserRole.Recruiter, IsActive = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
    private static CVFlowDbContext Context() => new EmailContext(new DbContextOptionsBuilder<CVFlowDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private sealed class EmailContext(DbContextOptions<CVFlowDbContext> options) : CVFlowDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            foreach (var entity in model.Model.GetEntityTypes().ToArray()) if (entity.ClrType != typeof(User)) model.Ignore(entity.ClrType);
            model.ApplyConfiguration(new CVFlow.Infrastructure.Persistence.Configurations.UserConfiguration());
        }
    }
}

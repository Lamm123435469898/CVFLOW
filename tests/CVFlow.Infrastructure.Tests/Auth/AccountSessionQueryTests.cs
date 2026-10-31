using CVFlow.Infrastructure.Auth;
using CVFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Auth;

public sealed class AccountSessionQueryTests
{
    [Fact]
    public void MetadataSql_IsParameterized_PinsPublicUsers_AndDoesNotSelectSecrets()
    {
        // Query translation only; no Open/Execute/EnsureCreated/connection probe.
        using var db = new CVFlowDbContext(new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=synthetic;Username=synthetic", o => o.UseVector()).Options);
        var query = new AccountSessionStore(db).MetadataQuery(Guid.NewGuid());
        var sql = query.ToQueryString();
        Assert.Contains("FROM public.users WHERE id = @p0", sql);
        Assert.Contains("is_active", sql); Assert.Contains("updated_at", sql); Assert.Contains("role", sql);
        Assert.DoesNotContain("password", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("email", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SELECT *", sql, StringComparison.OrdinalIgnoreCase);
    }
}

using CVFlow.Api.Configuration;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Xunit;

namespace CVFlow.Api.Tests.Configuration;

public class DatabaseConnectionStringResolverTests
{
    [Fact]
    public void Resolve_PrefersExplicitConnectionString()
    {
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=cvflow"
        });

        Assert.Equal("Host=localhost;Database=cvflow", DatabaseConnectionStringResolver.Resolve(configuration));
    }

    [Fact]
    public void Resolve_ConvertsPostgresUrlAndRequiresSsl()
    {
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            ["DATABASE_URL"] = "postgresql://stage%40user:p%40ss%3Aword@db.example.test:5433/cvflow_stage"
        });

        var result = new NpgsqlConnectionStringBuilder(DatabaseConnectionStringResolver.Resolve(configuration));

        Assert.Equal("db.example.test", result.Host);
        Assert.Equal(5433, result.Port);
        Assert.Equal("cvflow_stage", result.Database);
        Assert.Equal("stage@user", result.Username);
        Assert.Equal("p@ss:word", result.Password);
        Assert.Equal(SslMode.Require, result.SslMode);
    }

    [Theory]
    [InlineData("https://user:pass@db.example.test/cvflow")]
    [InlineData("postgres://user:pass@db.example.test")]
    [InlineData("postgres://user@db.example.test/cvflow")]
    [InlineData("postgres://user:pass@db.example.test/cvflow?sslmode=disable")]
    [InlineData("postgres://user:pass@db.example.test/cvflow#fragment")]
    public void Resolve_RejectsMalformedOrUnsafeDatabaseUrls(string databaseUrl)
    {
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            ["DATABASE_URL"] = databaseUrl
        });

        Assert.Throws<InvalidOperationException>(() => DatabaseConnectionStringResolver.Resolve(configuration));
    }

    private static IConfiguration BuildConfiguration(IDictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}

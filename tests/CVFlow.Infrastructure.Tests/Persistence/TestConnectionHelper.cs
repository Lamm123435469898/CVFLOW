using System;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CVFlow.Infrastructure.Tests.Persistence;

/// <summary>
/// Shared test connection infrastructure.
///
/// One NpgsqlDataSource per test process, created lazily on first access.
/// EnableDynamicJson() is configured once.
/// All DbContext instances in tests reuse this source (Npgsql handles connection pooling).
///
/// PASSWORD INJECTION:
/// Set CVFLOW_TEST_PASSWORD (preferred) or PGPASSWORD before running tests.
///   $env:CVFLOW_TEST_PASSWORD = "your-password"; dotnet test ...
///
/// ManyServiceProvidersCreatedWarning is eliminated because all DbContext
/// instances share the same NpgsqlDataSource and therefore the same EF
/// internal service provider.
/// </summary>
public static class TestConnectionHelper
{
    /// <summary>
    /// Shared data source — created once per test-runner process on first access.
    /// Lazy<T> ensures env vars are read after the process environment is fully set.
    /// </summary>
    private static readonly Lazy<NpgsqlDataSource> _sharedDataSource =
        new Lazy<NpgsqlDataSource>(BuildSharedDataSource);

    public static NpgsqlDataSource SharedDataSource => _sharedDataSource.Value;

    private static NpgsqlDataSource BuildSharedDataSource()
    {
        var connStr = GetConnectionString();
        var builder = new NpgsqlDataSourceBuilder(connStr);
        builder.EnableDynamicJson();
        builder.UseVector();
        return builder.Build();
    }

    public static string GetConnectionString()
    {
        var password = Environment.GetEnvironmentVariable("CVFLOW_TEST_PASSWORD");
        if (string.IsNullOrEmpty(password)) password = Environment.GetEnvironmentVariable("PGPASSWORD");
        if (string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Set CVFLOW_TEST_PASSWORD or PGPASSWORD explicitly before database tests.");

        var host = Environment.GetEnvironmentVariable("CVFLOW_TEST_HOST") ?? "127.0.0.1";
        var port = Environment.GetEnvironmentVariable("CVFLOW_TEST_PORT") ?? "55432";
        var db = Environment.GetEnvironmentVariable("CVFLOW_TEST_DATABASE") ?? "cvflow_test";
        var user = Environment.GetEnvironmentVariable("CVFLOW_TEST_USERNAME") ?? "cvflow_test_user";

        if (!int.TryParse(port, out var parsedPort) || parsedPort is < 1 or > 65535)
            throw new InvalidOperationException("Invalid explicit test port.");
        return new NpgsqlConnectionStringBuilder
        { Host = host, Port = parsedPort, Database = db, Username = user, Password = password,
            Pooling = true, Timeout = 30, CommandTimeout = 60, IncludeErrorDetail = false }.ConnectionString;
    }

    /// <summary>
    /// Create a new DbContext that reuses the shared NpgsqlDataSource.
    /// Each call returns a distinct DbContext with its own change tracker.
    /// Connections are pooled transparently by Npgsql.
    /// </summary>
    public static CVFlow.Infrastructure.Persistence.CVFlowDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CVFlow.Infrastructure.Persistence.CVFlowDbContext>()
            .UseNpgsql(SharedDataSource, o => o.UseVector())
            .Options;
        return new CVFlow.Infrastructure.Persistence.CVFlowDbContext(options);
    }
}

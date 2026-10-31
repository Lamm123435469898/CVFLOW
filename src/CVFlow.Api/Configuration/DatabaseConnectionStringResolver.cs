using Npgsql;

namespace CVFlow.Api.Configuration;

internal static class DatabaseConnectionStringResolver
{
    public static string Resolve(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(connectionString))
            return connectionString;

        var databaseUrl = configuration["DATABASE_URL"];
        if (string.IsNullOrWhiteSpace(databaseUrl) ||
            !Uri.TryCreate(databaseUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != "postgres" && uri.Scheme != "postgresql") ||
            string.IsNullOrWhiteSpace(uri.Host) ||
            string.IsNullOrWhiteSpace(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Fragment) ||
            !string.IsNullOrEmpty(uri.Query))
        {
            throw new InvalidOperationException(
                "Database connection is not configured. Set ConnectionStrings:DefaultConnection or a valid PostgreSQL DATABASE_URL.");
        }

        var credentials = uri.UserInfo.Split(':', 2);
        var database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/'));
        if (credentials.Length != 2 ||
            string.IsNullOrWhiteSpace(credentials[0]) ||
            string.IsNullOrWhiteSpace(credentials[1]) ||
            string.IsNullOrWhiteSpace(database) ||
            database.Contains('/'))
        {
            throw new InvalidOperationException("DATABASE_URL must include a database name and URL-encoded credentials.");
        }

        try
        {
            return new NpgsqlConnectionStringBuilder
            {
                Host = uri.Host,
                Port = uri.IsDefaultPort ? 5432 : uri.Port,
                Database = database,
                Username = Uri.UnescapeDataString(credentials[0]),
                Password = Uri.UnescapeDataString(credentials[1]),
                SslMode = SslMode.Require
            }.ConnectionString;
        }
        catch (ArgumentException ex)
        {
            throw new InvalidOperationException("DATABASE_URL contains invalid PostgreSQL connection settings.", ex);
        }
    }
}

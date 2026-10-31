using Npgsql;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence;

public class VerificationTargetGuardTests
{
    [Theory]
    [InlineData("cvflow_dev", "127.0.0.1", 55432, "cvflow_dev_app", false)]
    [InlineData("cvflow_test", "127.0.0.1", 55432, "cvflow_dev_app", false)]
    [InlineData("cvflow_verify_mp_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "localhost", 55432, "cvflow_dev_app", false)]
    [InlineData("cvflow_verify_mp_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "127.0.0.1", 5432, "cvflow_dev_app", false)]
    [InlineData("cvflow_verify_mp_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "127.0.0.1", 55432, "postgres", false)]
    [InlineData("cvflow_verify_mp_bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", "127.0.0.1", 55432, "cvflow_dev_app", false)]
    [InlineData("cvflow_verify_mp_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "127.0.0.1", 55432, "cvflow_dev_app", true)]
    public void DisposableResetTarget_RequiresExactTupleAndSession(string database, string host, int port, string user, bool expected)
    {
        var connection = new NpgsqlConnectionStringBuilder { Database = database, Host = host, Port = port, Username = user };
        Assert.Equal(expected, PostgreSqlTestDatabase.IsOwnedVerificationTarget(connection, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"));
    }
}

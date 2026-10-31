using Npgsql;

namespace CVFlow.SchemaInspector;

internal static class AuthenticationGate
{
    internal static void ApplyApprovedQ0Password(NpgsqlConnectionStringBuilder settings)
    {
        var password = Environment.GetEnvironmentVariable("CVFLOW_TEST_PASSWORD");
        if (string.IsNullOrEmpty(password))
            password = Environment.GetEnvironmentVariable("PGPASSWORD");
        if (string.IsNullOrEmpty(password))
            throw new UnverifiedException("TEST_PASSWORD_ENVIRONMENT_SOURCE_MISSING");

        settings.Password = password;
    }

    internal static void ApplyApprovedMechanism(NpgsqlConnectionStringBuilder settings)
    {
        // Deliberate closed boundary: no approved credential/trust mechanism exists.
        // No CLI switch, environment, passfile, callback, or passwordless attempt can
        // authorize opening. Implementing a mechanism needs separate source approval.
        // Do not remove this denial merely to exercise catalog code.
        throw new UnverifiedException("AUTHENTICATION_MECHANISM_NOT_APPROVED");
    }
}

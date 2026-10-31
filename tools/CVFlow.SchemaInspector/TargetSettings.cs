using System.Globalization;
using System.Text.RegularExpressions;

namespace CVFlow.SchemaInspector;

internal sealed record TargetSettings(string Database, int MajorVersion, string Schema,
    string LoginRole, string EffectiveRole, string EvaluatedRole)
{
    internal const string SocketDirectory = "/var/run/postgresql";
    internal const int Port = 55432;

    internal static TargetSettings Parse(string[] args)
    {
        string[] required = ["--database", "--major", "--schema", "--login-role", "--effective-role", "--evaluated-role"];
        if (args.Length != required.Length * 2) throw new InvalidTargetException();
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index < args.Length; index += 2)
        {
            if (!required.Contains(args[index], StringComparer.Ordinal)
                || !values.TryAdd(args[index], args[index + 1])) throw new InvalidTargetException();
        }
        if (values.Count != required.Length) throw new InvalidTargetException();
        foreach (var key in required.Where(key => key != "--major"))
        {
            // Narrow non-secret identifier input; values are never interpolated into SQL.
            if (!Regex.IsMatch(values[key], "\\A[a-z_][a-z0-9_]{0,62}\\z", RegexOptions.CultureInvariant))
                throw new InvalidTargetException();
        }
        if (!int.TryParse(values["--major"], NumberStyles.None, CultureInfo.InvariantCulture, out var major)
            || major != 16) throw new InvalidTargetException();
        if (values["--login-role"] == "postgres" || values["--effective-role"] == "postgres"
            || values["--evaluated-role"] == "postgres") throw new InvalidTargetException();
        return new(values["--database"], major, values["--schema"], values["--login-role"],
            values["--effective-role"], values["--evaluated-role"]);
    }
}

internal sealed class InvalidTargetException : Exception { }
internal sealed class UnverifiedException(string category) : Exception
{
    internal string Category { get; } = category;
}
internal sealed class ExpectationMismatchException(string category) : Exception
{
    internal string Category { get; } = category;
}

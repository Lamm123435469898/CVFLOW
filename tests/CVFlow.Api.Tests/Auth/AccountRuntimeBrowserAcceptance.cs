using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Xunit;

namespace CVFlow.Api.Tests.Auth;

internal static class AccountRuntimeBrowserAcceptance
{
    internal static async Task Run(AccountRuntimePostgresTests.Host host)
    {
        using var client = host.Client();
        var email = "synthetic-browser-account-" + Guid.NewGuid().ToString("N") + "@example.invalid";
        const string original = "synthetic-browser-original-password";
        const string replacement = "synthetic-browser-replacement-password";
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/auth/register-candidate", new { email, password = original })).StatusCode);
        await Browser(host.Origin, "verify-email", AccountRuntimePostgresTests.Token(host.Mail.Take(email)), email, original);
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = original });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        using var oldSession = host.Client(json.RootElement.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/auth/password-reset/request", new { email })).StatusCode);
        await Browser(host.Origin, "reset-password", AccountRuntimePostgresTests.Token(host.Mail.Take(email)), email, replacement);
        Assert.Equal(HttpStatusCode.Unauthorized, (await oldSession.GetAsync("/api/candidate/checks")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = original })).StatusCode);
    }

    private static async Task Browser(string origin, string action, string token, string email, string password)
    {
        Assert.StartsWith("http://127.0.0.1:", origin);
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var start = new ProcessStartInfo("D:\\node.exe") { UseShellExecute = false, CreateNoWindow = true,
            WorkingDirectory = "D:\\CVFlow\\frontend", RedirectStandardInput = true,
            RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("D:\\CVFlow\\frontend\\tests\\account-postgres-acceptance.mjs");
        start.Environment.Clear();
        foreach (var name in new[] { "SystemRoot", "TEMP", "TMP", "LOCALAPPDATA", "USERPROFILE" })
            if (Environment.GetEnvironmentVariable(name) is { } value) start.Environment[name] = value;
        using var process = new Process { StartInfo = start };
        Assert.True(process.Start());
        var stdout = Bounded(process.StandardOutput, deadline.Token);
        var stderr = Bounded(process.StandardError, deadline.Token);
        try
        {
            await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new { origin, action, token, email, password }));
            process.StandardInput.Close();
            await process.WaitForExitAsync(deadline.Token);
            var output = await stdout; _ = await stderr;
            using var result = JsonDocument.Parse(output);
            Assert.True(process.ExitCode == 0, "Account browser failed at " + result.RootElement.GetProperty("stage").GetString());
            Assert.Equal(1, result.RootElement.GetProperty("passed").GetInt32());
            var directory = "D:\\CVFlow\\scratch\\account-release-acceptance\\evidence";
            Directory.CreateDirectory(directory);
            await File.WriteAllTextAsync(Path.Combine(directory, "browser-" + action + "-" + Guid.NewGuid().ToString("N") + ".json"), output, deadline.Token);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await process.WaitForExitAsync(stop.Token);
            }
            // Both streams are observed; neither is echoed on failure.
            try { await Task.WhenAll(stdout, stderr); } catch (OperationCanceledException) when (deadline.IsCancellationRequested) { }
            start.Environment.Clear();
        }
    }

    private static async Task<string> Bounded(StreamReader stream, CancellationToken ct)
    {
        var result = new StringBuilder(); var buffer = new char[1024]; int length;
        while ((length = await stream.ReadAsync(buffer.AsMemory(), ct)) != 0)
        {
            if (result.Length + length > 8192) throw new InvalidOperationException("Synthetic browser output overflow");
            result.Append(buffer, 0, length);
        }
        return result.ToString();
    }
}

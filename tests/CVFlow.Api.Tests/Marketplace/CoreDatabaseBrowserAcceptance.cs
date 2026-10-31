using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.Json;
using CVFlow.Api.Workers;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CVFlow.Api.Tests.PostgresAcceptance;

internal static class CoreDatabaseBrowserAcceptance
{
    internal static async Task RunAsync(IWebHost host, OwnedQueueScope owned, string fixture, string password, byte[] docx)
    {
        using var budget = new CancellationTokenSource(TimeSpan.FromMinutes(4));
        var origin = host.ServerFeatures.Get<IServerAddressesFeature>()!.Addresses.Single();
        Assert.StartsWith("http://127.0.0.1:", origin);
        var title = "Browser synthetic " + fixture;
        var owner = "owner-" + fixture + "@example.invalid";
        var directory = Path.Combine("D:\\CVFlow\\scratch\\core-db-acceptance-evidence", "browser-" + fixture);
        Directory.CreateDirectory(directory);
        var start = new ProcessStartInfo("D:\\node.exe")
        {
            WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add("D:\\CVFlow\\frontend\\tests\\core-database-acceptance.mjs");
        start.Environment.Clear();
        foreach (var name in new[] { "SystemRoot", "TEMP", "TMP", "LOCALAPPDATA", "USERPROFILE" })
            if (Environment.GetEnvironmentVariable(name) is { } value) start.Environment[name] = value;
        // Neither database nor provider credentials are handed to Node/Edge.
        using var process = new Process { StartInfo = start };
        Assert.True(process.Start());
        var stdout = ReadBounded(process.StandardOutput, budget.Token);
        var stderr = ReadBounded(process.StandardError, budget.Token);
        var pump = Pump(host.Services, owned, owner, title, budget.Token);
        try
        {
            await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new
            {
                origin, password, docx = Convert.ToBase64String(docx), title, owner,
                candidate = "candidate-" + fixture + "@example.invalid",
                candidateB = "candidate-b-" + fixture + "@example.invalid"
            }));
            process.StandardInput.Close();
            var exit = process.WaitForExitAsync(budget.Token);
            if (await Task.WhenAny(exit, pump) == pump) await pump;
            await exit;
            var output = await stdout; _ = await stderr;
            using var json = JsonDocument.Parse(output);
            Assert.True(process.ExitCode == 0, "Browser failed at " + json.RootElement.GetProperty("stage").GetString());
            Assert.Equal(1, json.RootElement.GetProperty("passed").GetInt32());
            Assert.True(json.RootElement.GetProperty("actualApiResponses").GetInt32() >= 20);
            using var scope = host.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CVFlowDbContext>();
            var job = await db.Jobs.AsNoTracking().SingleAsync(x => x.Id == owned.JobId, budget.Token);
            Assert.Equal(title, job.Title); Assert.Equal(JobStatus.Closed, job.Status);
            var publication = await db.JobPublications.AsNoTracking().SingleAsync(x => x.JobId == job.Id, budget.Token);
            Assert.Contains("PRIVATE_UNPUBLISHED_SENTINEL", job.Description);
            Assert.DoesNotContain("PRIVATE_UNPUBLISHED_SENTINEL", publication.SnapshotJson);
            Assert.Equal(1, await db.JobApplications.CountAsync(x => x.JobId == job.Id, budget.Token));
            Assert.Equal(2, await db.PrivateCvChecks.CountAsync(x => x.JobId == job.Id, budget.Token));
            Assert.Equal(1, await db.ScreeningRuns.CountAsync(x => x.JobId == job.Id && x.Status == ScreeningRunStatus.Completed, budget.Token));
            Assert.Equal(1, await db.CandidateDecisions.CountAsync(x => x.JobId == job.Id, budget.Token));
        }
        finally
        {
            budget.Cancel();
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await process.WaitForExitAsync(stop.Token);
            }
            try { await pump; } catch (OperationCanceledException) when (budget.IsCancellationRequested) { }
            try { await Task.WhenAll(stdout, stderr); } catch (OperationCanceledException) when (budget.IsCancellationRequested) { }
        }
    }

    private static async Task<string> ReadBounded(StreamReader reader, CancellationToken ct)
    {
        var output = new StringBuilder(); var buffer = new char[1024];
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory(), ct)) != 0)
        {
            if (output.Length + count > 16384) throw new InvalidOperationException("Bounded browser output exceeded");
            output.Append(buffer, 0, count);
        }
        return output.ToString();
    }

    private static async Task Pump(IServiceProvider services, OwnedQueueScope owned, string ownerEmail, string title, CancellationToken ct)
    {
        owned.JobId = Guid.Empty;
        var workers = new[] { typeof(AIProcessingWorker), typeof(ResumeProcessingWorker), typeof(ScreeningProcessingWorker) }
            .Select(t => ActivatorUtilities.CreateInstance(services, t)).ToArray();
        try
        {
            for (var i = 0; i < 900; i++)
            {
                ct.ThrowIfCancellationRequested();
                if (owned.JobId == Guid.Empty)
                {
                    using var scope = services.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<CVFlowDbContext>();
                    // Only the unique fixture account's newly created browser job can enable claims.
                    owned.JobId = await db.Jobs.Where(j => j.Title == title && db.Users.Any(u => u.Id == j.CreatedBy && u.Email == ownerEmail))
                        .Select(j => j.Id).SingleOrDefaultAsync(ct);
                }
                if (owned.JobId != Guid.Empty)
                    foreach (var worker in workers)
                    {
                        var method = worker.GetType().GetMethod("TryProcessNextJobAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
                        await (Task<bool>)method.Invoke(worker, new object[] { ct })!;
                    }
                await Task.Delay(250, ct);
            }
            throw new TimeoutException("Owned browser worker budget exhausted");
        }
        finally { foreach (var worker in workers) ((IDisposable)worker).Dispose(); }
    }
}

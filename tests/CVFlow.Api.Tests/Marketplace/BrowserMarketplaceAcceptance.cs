using System.Diagnostics;
using System.Reflection;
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

// Only called after the enclosing fixture has validated/reset its session-owned database.
// Never registered in the API or Development launcher.
internal static class BrowserMarketplaceAcceptance
{
    internal static async Task RunAsync(IWebHost host, string syntheticPassword, byte[] syntheticDocx)
    {
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        await SeedPagingAsync(host.Services, budget.Token);
        var origin = host.ServerFeatures.Get<IServerAddressesFeature>()!.Addresses.Single();
        Assert.StartsWith("http://127.0.0.1:", origin);
        var start = new ProcessStartInfo("D:\\node.exe")
        {
            WorkingDirectory = "D:\\CVFlow\\frontend", UseShellExecute = false,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            CreateNoWindow = true
        };
        start.ArgumentList.Add("tests/marketplace-golden.mjs");
        // Browser process needs no DB credentials, provider keys or real user environment secrets.
        start.Environment.Clear();
        foreach (var name in new[] { "SystemRoot", "WINDIR", "TEMP", "TMP", "LOCALAPPDATA", "USERPROFILE", "PATH" })
            if (Environment.GetEnvironmentVariable(name) is { } value) start.Environment[name] = value;
        using var process = new Process { StartInfo = start };
        Assert.True(process.Start());
        var output = ReadBoundedAsync(process.StandardOutput, budget.Token);
        var errors = ReadBoundedAsync(process.StandardError, budget.Token);
        var pump = PumpAsync(host.Services, budget.Token);
        try
        {
            await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new
            {
                origin, password = syntheticPassword, docx = Convert.ToBase64String(syntheticDocx)
            }));
            process.StandardInput.Close();
            await process.WaitForExitAsync(budget.Token);
            var text = await output; _ = await errors;
            using var result = JsonDocument.Parse(text);
            var root = result.RootElement;
            Assert.True(process.ExitCode == 0,
                "Browser acceptance failed at " + root.GetProperty("stage").GetString() +
                (root.TryGetProperty("category", out var category) ? " (" + category.GetString() + ")" : ""));
            Assert.Equal(1, root.GetProperty("passed").GetInt32());
            Assert.True(root.GetProperty("actualApiResponses").GetInt32() >= 15);

            using var scope = host.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CVFlowDbContext>();
            var job = await db.Jobs.AsNoTracking().SingleAsync(j => j.Title == "Browser synthetic role", budget.Token);
            Assert.Equal(JobStatus.Closed, job.Status);
            Assert.Contains("PRIVATE_UNPUBLISHED_SENTINEL", job.Description);
            var publication = await db.JobPublications.AsNoTracking().SingleAsync(p => p.JobId == job.Id, budget.Token);
            Assert.DoesNotContain("PRIVATE_UNPUBLISHED_SENTINEL", publication.SnapshotJson);
            Assert.Equal(1, await db.JobApplications.CountAsync(a => a.JobId == job.Id, budget.Token));
            Assert.Equal(2, await db.PrivateCvChecks.CountAsync(c => c.JobId == job.Id, budget.Token));
            Assert.Equal(1, await db.ScreeningRuns.CountAsync(r => r.JobId == job.Id && r.Status == ScreeningRunStatus.Completed, budget.Token));
            Assert.Equal(1, await db.CandidateDecisions.CountAsync(d => d.JobId == job.Id, budget.Token));
        }
        finally
        {
            budget.Cancel();
            if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); }
            try { await pump; } catch (OperationCanceledException) when (budget.IsCancellationRequested) { }
            // Observe both stream tasks even when the scenario exits early; never print captured data.
            try { await Task.WhenAll(output, errors); } catch (OperationCanceledException) when (budget.IsCancellationRequested) { }
        }
    }

    private static async Task SeedPagingAsync(IServiceProvider services, CancellationToken ct)
    {
        using var scope = services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<CVFlowDbContext>();
        var job = await db.Jobs.AsNoTracking().SingleAsync(j => j.Title == "Synthetic C# role", ct);
        var check = await db.PrivateCvChecks.AsNoTracking().SingleAsync(ct);
        for (var i = 0; i < 21; i++)
        {
            // Metadata-only paging fixtures. They are not queued or presented as verified physical files.
            db.Resumes.Add(new CVFlow.Domain.Entities.Resume(Guid.NewGuid(), job.Id, null, "paging-synthetic-" + i + ".docx",
                "paging-metadata-only-" + i, i.ToString("x64")) { ParsingStatus = ResumeParsingStatus.Parsed });
            db.ScreeningRuns.Add(new CVFlow.Domain.Entities.ScreeningRun(Guid.NewGuid(), job.Id, 1) { Status = ScreeningRunStatus.Completed });
            db.PrivateCvChecks.Add(new CVFlow.Domain.Entities.PrivateCvCheck { Id = Guid.NewGuid(), JobId = job.Id,
                UserId = check.UserId, PublicationRevision = check.PublicationRevision, FileName = "paging-synthetic-" + i + ".docx",
                StorageKey = check.StorageKey, FileHash = check.FileHash, ResultJson = check.ResultJson, CreatedAt = check.CreatedAt.AddMinutes(-i - 1) });
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task<string> ReadBoundedAsync(StreamReader reader, CancellationToken ct)
    {
        var text = new System.Text.StringBuilder(); var buffer = new char[1024];
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory(), ct)) != 0)
        {
            if (text.Length + count > 16384) throw new InvalidOperationException("Browser output exceeded fixture limit");
            text.Append(buffer, 0, count);
        }
        return text.ToString();
    }

    private static async Task PumpAsync(IServiceProvider services, CancellationToken ct)
    {
        // Bounded test-owned iterations only; synthetic providers and isolated DB are mandatory upstream.
        var workers = new[] { typeof(AIProcessingWorker), typeof(ResumeProcessingWorker), typeof(ScreeningProcessingWorker) }
            .Select(t => ActivatorUtilities.CreateInstance(services, t)).ToArray();
        try
        {
            for (var iteration = 0; iteration < 240; iteration++)
            {
                ct.ThrowIfCancellationRequested();
                foreach (var worker in workers)
                {
                    var method = worker.GetType().GetMethod("TryProcessNextJobAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    await (Task<bool>)method.Invoke(worker, new object[] { ct })!;
                }
                await Task.Delay(250, ct);
            }
            throw new TimeoutException("Synthetic worker iteration budget exhausted");
        }
        finally { foreach (var worker in workers) ((IDisposable)worker).Dispose(); }
    }
}

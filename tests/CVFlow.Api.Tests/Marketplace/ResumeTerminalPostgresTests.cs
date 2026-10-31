using System.Data.Common;
using System.Reflection;
using CVFlow.Api.Workers;
using CVFlow.Domain.Constants;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Tests.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace CVFlow.Api.Tests.PostgresAcceptance;

public class ResumeTerminalPostgresTests
{
    [Theory]
    [InlineData("old-generation", false)]
    [InlineData("current-generation", false)]
    [InlineData("current-generation", true)]
    public async Task TerminalFailure_IsClaimFencedAndAtomic(string token, bool injectFailure)
    {
        Assert.True(PostgreSqlTestDatabase.IsOwnedVerificationTarget(new NpgsqlConnectionStringBuilder(TestConnectionHelper.GetConnectionString()), Environment.GetEnvironmentVariable("CVFLOW_TEST_SESSION")));
        await PostgreSqlTestDatabase.ResetAsync();
        var jobId = Guid.NewGuid(); var resumeId = Guid.NewGuid(); var queueId = Guid.NewGuid();
        await using (var setup = TestConnectionHelper.CreateContext())
        {
            setup.Jobs.Add(new Job(jobId, "Synthetic terminal"));
            setup.Resumes.Add(new Resume(resumeId, jobId, null, "synthetic.pdf", "synthetic-unused.pdf", "synthetic-hash") { ParsingStatus = ResumeParsingStatus.Processing });
            setup.AIProcessingJobs.Add(new AIProcessingJob(queueId, AIProcessingEntityType.Resume, resumeId, AIJobTypes.ProcessResume, "{}")
            { Status = AIProcessingJobStatus.Processing, ClaimToken = "current-generation", ClaimedAt = DateTimeOffset.UtcNow });
            await setup.SaveChangesAsync();
        }
        var options = new DbContextOptionsBuilder<CVFlowDbContext>().UseNpgsql(TestConnectionHelper.SharedDataSource, o => o.UseVector());
        if (injectFailure) options.AddInterceptors(new FailDependentUpdate());
        using (var db = new CVFlowDbContext(options.Options))
        using (var provider = new ServiceCollection().AddSingleton(db).BuildServiceProvider())
        using (var scope = provider.CreateScope())
        using (var worker = new ResumeProcessingWorker(provider, NullLogger<ResumeProcessingWorker>.Instance))
        {
            var method = typeof(ResumeProcessingWorker).GetMethod("SetTerminalFailureAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var task = (Task)method.Invoke(worker, new object[] { scope, queueId, token, "Synthetic configuration failure", CancellationToken.None })!;
            if (injectFailure) await Assert.ThrowsAsync<InvalidOperationException>(() => task); else await task;
        }
        await using var verify = TestConnectionHelper.CreateContext();
        var queue = await verify.AIProcessingJobs.SingleAsync(j => j.Id == queueId); var resume = await verify.Resumes.SingleAsync(r => r.Id == resumeId);
        var completedFailure = token == "current-generation" && !injectFailure;
        Assert.Equal(completedFailure ? AIProcessingJobStatus.Failed : AIProcessingJobStatus.Processing, queue.Status);
        Assert.Equal(completedFailure ? ResumeParsingStatus.Failed : ResumeParsingStatus.Processing, resume.ParsingStatus);
        Assert.Equal(completedFailure ? null : "current-generation", queue.ClaimToken);
    }

    private sealed class FailDependentUpdate : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (command.CommandText.StartsWith("UPDATE resumes", StringComparison.Ordinal)) throw new InvalidOperationException("Synthetic dependent update fault");
            return ValueTask.FromResult(result);
        }
    }
}

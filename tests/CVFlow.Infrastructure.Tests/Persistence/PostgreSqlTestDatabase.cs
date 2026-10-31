using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using CVFlow.Infrastructure.Persistence;

[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]

namespace CVFlow.Infrastructure.Tests.Persistence;

/// <summary>
/// Provides a complete, safe database reset for CVFlow integration tests.
///
/// Deletes all application rows from cvflow_test in FK-safe child-to-parent
/// order, derived directly from DDL.sql v3.1.2 FK graph.
///
/// Schema (tables, indexes, constraints, extensions) is preserved.
/// Only row data is removed.
///
/// Idempotent: safe to call before every test even on an empty database.
/// Errors propagate — a cleanup failure immediately fails the test.
/// </summary>
public static class PostgreSqlTestDatabase
{
    private static readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);

    /// <summary>
    /// FK-safe DELETE order derived from DDL.sql v3.1.2.
    ///
    /// Deletion is leaf-to-root:
    ///
    ///   match_evidence                (RESTRICT on job_requirements → must go before it)
    ///   candidate_screening_results   (CASCADE from screening_runs, RESTRICT on candidates)
    ///   interview_slots               (CASCADE from interviews)
    ///   candidate_decisions           (RESTRICT on candidates + jobs)
    ///   interviews                    (RESTRICT on candidates + jobs)
    ///   screening_runs                (RESTRICT on jobs)
    ///   resume_embeddings             (CASCADE from resumes)
    ///   ai_processing_jobs            (no FK — safe at any point)
    ///   resumes                       (RESTRICT on jobs + candidates)
    ///   job_requirements              (RESTRICT on jobs)
    ///   candidates                    (root — no incoming RESTRICT after above)
    ///   jobs                          (root)
    ///   processed_webhook_events      (no FK)
    ///   audit_logs                    (no FK)
    /// </summary>
    private static readonly string[] DeleteOrder = new[]
    {
        "job_applications",
        "private_cv_checks",
        "job_publications",
        "candidate_requirement_evaluations",
        "match_evidence",
        "candidate_screening_results",
        "interview_slots",
        "interview_outbox",
        "candidate_decisions",
        "interviews",
        "screening_runs",
        "resume_embeddings",
        "ai_processing_jobs",
        "resumes",
        "job_requirements",
        "candidates",
        "jobs",
        "users",
        "processed_webhook_events",
        "audit_logs",
    };

    /// <summary>
    /// Deletes all application data from cvflow_test in FK-safe order.
    /// Uses the shared NpgsqlDataSource — no new data source is created.
    /// All DELETEs run in one transaction for atomicity.
    /// Errors are not suppressed — a cleanup failure immediately fails the test.
    /// </summary>
    public static async Task ResetAsync()
    {
        using var context = TestConnectionHelper.CreateContext();
        // Fail closed before any test data deletion if pointed at another database.
        var connection = new Npgsql.NpgsqlConnectionStringBuilder(TestConnectionHelper.GetConnectionString());
        var disposable = IsOwnedVerificationTarget(connection, System.Environment.GetEnvironmentVariable("CVFLOW_TEST_SESSION"));
        if (connection.Database != "cvflow_test" && !disposable)
            throw new System.InvalidOperationException("Integration reset is restricted to cvflow_test.");
        if (disposable)
        {
            using var deadline = new CancellationTokenSource(System.TimeSpan.FromSeconds(10));
            await context.Database.OpenConnectionAsync(deadline.Token);
            using var guard = context.Database.GetDbConnection().CreateCommand();
            guard.CommandText = @"SELECT shobj_description(oid,'pg_database') FROM pg_database
                WHERE datname=current_database() AND datname=@database AND current_user=@role
                AND pg_get_userbyid(datdba)='postgres' AND current_setting('server_version_num')::int/10000=16";
            var database = guard.CreateParameter(); database.ParameterName = "database"; database.Value = connection.Database; guard.Parameters.Add(database);
            var role = guard.CreateParameter(); role.ParameterName = "role"; role.Value = connection.Username; guard.Parameters.Add(role);
            var marker = await guard.ExecuteScalarAsync(deadline.Token);
            if (!string.Equals(marker as string, "cvflow-verify-session:" + System.Environment.GetEnvironmentVariable("CVFLOW_TEST_SESSION"), System.StringComparison.Ordinal))
                throw new System.InvalidOperationException("Owned disposable database marker/identity mismatch; no deletion performed.");
        }
        // Use EF transaction API rather than raw BEGIN/COMMIT strings
        using var transaction = await context.Database.BeginTransactionAsync();
        try
        {
            foreach (var table in DeleteOrder)
            {
                // The historical database has no Marketplace extension; this run never targets it.
                if (!disposable && (table == "job_applications" || table == "private_cv_checks" || table == "job_publications")) continue;
                // Table names are compile-time constants in DeleteOrder above — not user input.
                // Using string concatenation (not interpolation) avoids EF1002 false positive.
                await context.Database.ExecuteSqlRawAsync("DELETE FROM " + table);
            }
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public static bool IsOwnedVerificationTarget(Npgsql.NpgsqlConnectionStringBuilder connection, string? session) =>
        session != null && System.Text.RegularExpressions.Regex.IsMatch(session, "\\A[a-f0-9]{32}\\z")
        && connection.Database == "cvflow_verify_mp_" + session
        && connection.Host == "127.0.0.1" && connection.Port == 55432 && connection.Username == "cvflow_dev_app";
}

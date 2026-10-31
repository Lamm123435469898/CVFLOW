using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Npgsql;
using NpgsqlTypes;

namespace CVFlow.SchemaInspector;

internal sealed record InspectionResult(string Status, string Category,
    Dictionary<string, List<Dictionary<string, object?>>> Metadata,
    Dictionary<string, string> ExpectationChecks,
    string WorkOutcome, bool WorkDeadlineReached, bool TerminalCleanupFailure,
    ProviderOperationEvidence LastOwnedOperation,
    string Rollback, string ConnectionDisposal, string ResourceDisposal,
    ResolutionEvidence Resolution, string SchemaCompatibility, string InheritanceCoverage,
    string ApplicationAuthorization, string BackendTermination);

internal sealed record ProviderOperationEvidence(string Name, string State, string Observation);
internal sealed record ResolutionEvidence(string ExactCatalogRelation,
    bool? VisibleInInspectionSession, string ApplicationEfCoreEquivalence);

internal enum CatalogQuery { Q0, Q1, Q1I, Q2, Q3, Q3IdDefaultIdentity, Q4, Q4ConstraintDetails, Q5Role, Q5Privileges }

internal static class CatalogInspector
{
    private const string ApprovedTestHost = "127.0.0.1";
    private const int ApprovedTestPort = 55432;
    private const string ApprovedTestDatabase = "cvflow_test";
    private const int ApprovedPostgreSqlMajor = 16;
    private const string ApprovedTestRole = "cvflow_test_user";
    private const string ApprovedTestSchema = "public";

    [DllImport("libc", EntryPoint = "geteuid")]
    private static extern uint GetEffectiveUid();

    internal static async Task<InspectionResult> InspectAsync(TargetSettings target)
    {
        if (!OperatingSystem.IsLinux() || GetEffectiveUid() != 1000)
            throw new UnverifiedException("APPROVED_ORDINARY_LINUX_CONTEXT_REQUIRED");

        var settings = new NpgsqlConnectionStringBuilder
        {
            Host = TargetSettings.SocketDirectory, Port = TargetSettings.Port,
            Database = target.Database, Username = target.LoginRole,
            Pooling = false, Multiplexing = false, Timeout = 5,
            CommandTimeout = 5, CancellationTimeout = 1000,
            PersistSecurityInfo = false, IncludeErrorDetail = false
        };
        // Mandatory BEFORE constructing/opening the connection. There is no enabled
        // authentication mechanism in Step 09, including no implicit trust attempt.
        AuthenticationGate.ApplyApprovedMechanism(settings);

        var owned = new OwnedSession(new NpgsqlConnection(settings.ConnectionString));
        return await owned.RunAsync(target);
    }

    internal static async Task<InspectionResult> InspectApprovedTestQ0Async()
        => await InspectApprovedTestAsync(q0Only: true);

    internal static async Task<InspectionResult> InspectApprovedTestQ1ToQ5Async()
        => await InspectApprovedTestAsync(q0Only: false);

    internal static async Task<InspectionResult> InspectApprovedTestQ4ConstraintDetailsAsync()
        => await InspectApprovedTestAsync(q0Only: false, q4DetailsOnly: true);

    internal static async Task<InspectionResult> InspectApprovedTestQ1IAsync()
        => await InspectApprovedTestAsync(q0Only: false, q1iOnly: true);

    internal static async Task<InspectionResult> InspectApprovedTestIdDefaultAsync()
        => await InspectApprovedTestAsync(q0Only: false, idDefaultOnly: true);

    private static async Task<InspectionResult> InspectApprovedTestAsync(bool q0Only,
        bool q4DetailsOnly = false, bool q1iOnly = false, bool idDefaultOnly = false)
    {
        if (!OperatingSystem.IsWindows())
            throw new UnverifiedException("APPROVED_WINDOWS_TEST_CONTEXT_REQUIRED");

        var settings = new NpgsqlConnectionStringBuilder
        {
            Host = ApprovedTestHost,
            Port = ApprovedTestPort,
            Database = ApprovedTestDatabase,
            Username = ApprovedTestRole,
            Pooling = false,
            Multiplexing = false,
            Timeout = 5,
            CommandTimeout = 5,
            CancellationTimeout = 1000,
            PersistSecurityInfo = false,
            IncludeErrorDetail = false
        };
        AuthenticationGate.ApplyApprovedQ0Password(settings);

        var target = new TargetSettings(ApprovedTestDatabase, ApprovedPostgreSqlMajor,
            q0Only ? string.Empty : ApprovedTestSchema,
            ApprovedTestRole, ApprovedTestRole, ApprovedTestRole);
        var owned = new OwnedSession(new NpgsqlConnection(settings.ConnectionString), allowQ1I: q1iOnly);
        return await owned.RunAsync(target, q0Only, q4DetailsOnly, q1iOnly, idDefaultOnly);
    }

    private sealed class OwnedSession(NpgsqlConnection connection, bool allowQ1I = false)
    {
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly CancellationTokenSource work = new(TimeSpan.FromSeconds(50));
        private readonly Dictionary<string, List<Dictionary<string, object?>>> metadata = [];
        private readonly Dictionary<string, string> checks = [];
        private NpgsqlTransaction? transaction;
        private NpgsqlCommand? command;
        private NpgsqlDataReader? reader;
        private Task? activeOperation;
        private string operationName = "NONE";
        private bool operationStartFailed;
        private bool operationObserved;
        private bool operationObservationAbandoned;
        private bool rollbackAcknowledged;
        private bool cleanupUncertain;
        private bool terminalCleanupFailure;
        private bool workDeadlineReached;
        private string workOutcome = "NOT_COMPLETED";
        private ResolutionEvidence resolution = new("UNVERIFIED", null, "UNVERIFIED");

        internal async Task<InspectionResult> RunAsync(TargetSettings target, bool q0Only = false,
            bool q4DetailsOnly = false, bool q1iOnly = false, bool idDefaultOnly = false)
        {
            var status = "UNVERIFIED";
            var category = "METADATA_IS_NOT_PERSISTENCE_OR_AUTHENTICATION_PROOF";
            try
            {
                await ObserveWorkAsync("CONNECTION_OPEN", () => connection.OpenAsync(work.Token));
                transaction = await ObserveWorkAsync("TRANSACTION_BEGIN", () => connection.BeginTransactionAsync(
                    IsolationLevel.RepeatableRead, work.Token).AsTask());
                await ControlAsync(CatalogSql.ReadOnly, work.Token, cleanup: false);
                await ControlAsync(CatalogSql.StatementTimeout, work.Token, cleanup: false);
                await ControlAsync(CatalogSql.LockTimeout, work.Token, cleanup: false);
                await ControlAsync(CatalogSql.IdleTimeout, work.Token, cleanup: false);

                var q0 = Single(await QueryAsync(CatalogQuery.Q0, target));
                Require(Text(q0, "database_name") == target.Database
                    && Text(q0, "inspection_login") == target.LoginRole
                    && Text(q0, "inspection_effective_role") == target.EffectiveRole
                    && int.Parse(Text(q0, "server_version_num"), CultureInfo.InvariantCulture) / 10000 == target.MajorVersion
                    && Text(q0, "transaction_read_only") == "on"
                    && Text(q0, "transaction_isolation") == "repeatable read", "Q0_IDENTITY_OR_SAFEGUARD_MISMATCH");
                checks["Q0"] = "EXPECTATION MATCHED";
                if (q0Only)
                {
                    status = "Q0 IDENTITY OBSERVED";
                    category = "AUTHENTICATION_METHOD_NOT_PROVEN_BY_Q0";
                    workOutcome = "Q0_COMPLETED";
                }
                else if (q1iOnly)
                {
                    var relation = Single(await QueryAsync(CatalogQuery.Q1, target));
                    Require(Text(relation, "schema_name") == target.Schema
                        && Text(relation, "relation_name") == "jobs"
                        && Text(relation, "relkind") == "r", "Q1_RELATION_MISMATCH");
                    var relationOid = Convert.ToUInt32(relation["relation_oid"], CultureInfo.InvariantCulture);
                    checks["Q1"] = "EXPECTATION MATCHED";
                    resolution = new("EXPECTATION MATCHED",
                        relation["visible_in_inspection_search_path"] as bool?, "UNVERIFIED");

                    var inheritance = Single(await QueryAsync(CatalogQuery.Q1I, target, relationOid));
                    Require(Convert.ToUInt32(inheritance["relation_oid"], CultureInfo.InvariantCulture) == relationOid,
                        "Q1I_OID_MISMATCH");
                    var inherited = Flag(inheritance, "has_parent_relation")
                        || Flag(inheritance, "has_child_relation");
                    checks["Q1I"] = inherited ? "INHERITANCE OBSERVED — REVIEW REQUIRED" : "NO INHERITANCE OBSERVED";
                    category = inherited ? "Q1I_INHERITANCE_REQUIRES_REVIEW" : "NO_INHERITANCE_OBSERVED_IN_CATALOG";
                    status = "Q1-I CATALOG OBSERVED — SCHEMA STILL UNVERIFIED";
                    workOutcome = "WORK_COMPLETED";
                }
                else if (idDefaultOnly)
                {
                    var defaultMetadata = Single(await QueryAsync(CatalogQuery.Q3IdDefaultIdentity, target));
                    Require(Text(defaultMetadata, "column_name") == "id", "Q3_ID_DEFAULT_NOT_FOUND");
                    var expectedFunctionObserved = Text(defaultMetadata, "default_function_identity")
                        == "pg_catalog.gen_random_uuid"
                        && Flag(defaultMetadata, "canonical_default_deparse_match")
                        && defaultMetadata["expected_function_oid"] is uint
                        && Text(defaultMetadata, "expected_function_schema") == "pg_catalog"
                        && Text(defaultMetadata, "expected_return_type") == "uuid";
                    checks["Q3_ID_DEFAULT"] = expectedFunctionObserved
                        ? "EXPECTED FUNCTION OBSERVED"
                        : "DEFAULT FUNCTION REVIEW REQUIRED";
                    category = expectedFunctionObserved
                        ? "EXPECTED_PG_CATALOG_GEN_RANDOM_UUID_OBSERVED"
                        : "Q3_ID_DEFAULT_FUNCTION_UNRESOLVED_OR_DIFFERENT";
                    status = "Q3 ID DEFAULT OBSERVED — SCHEMA STILL UNVERIFIED";
                    workOutcome = "WORK_COMPLETED";
                }
                else if (q4DetailsOnly)
                {
                    var triggerDetails = await QueryAsync(CatalogQuery.Q4ConstraintDetails, target);
                    checks["Q4_CONSTRAINT_DETAILS"] = "CATALOG OBSERVED — REVIEW REQUIRED";
                    category = triggerDetails.Count == 0
                        ? "Q4_TRIGGER_SET_CHANGED_OR_NOT_OBSERVED"
                        : "Q4_TRIGGER_BEHAVIOR_REQUIRES_REVIEW";
                    status = triggerDetails.Count == 0
                        ? "UNVERIFIED"
                        : "Q4 CONSTRAINT METADATA OBSERVED — REVIEW REQUIRED";
                    workOutcome = triggerDetails.Count == 0
                        ? "WORK_STOPPED_UNVERIFIED"
                        : "WORK_COMPLETED";
                }
                else
                {
                var q1 = Single(await QueryAsync(CatalogQuery.Q1, target));
                var relationOid = Convert.ToUInt32(q1["relation_oid"], CultureInfo.InvariantCulture);
                Require(Text(q1, "schema_name") == target.Schema && Text(q1, "relation_name") == "jobs", "Q1_RELATION_MISMATCH");
                // Inspection visibility is a separate observed fact. Neither true nor
                // false establishes the application's actual EF/search_path context.
                resolution = new("EXPECTATION MATCHED", q1["visible_in_inspection_search_path"] as bool?, "UNVERIFIED");
                Review(Text(q1, "relkind") != "r" || Flag(q1, "is_partition")
                    || Flag(q1, "row_security_enabled") || Flag(q1, "row_security_forced")
                    || Flag(q1, "has_rewrite_rules"), "Q1_RELATION_BEHAVIOR_REQUIRES_REVIEW");
                checks["Q1"] = "EXPECTATION MATCHED";
                if (CatalogSql.InheritanceSupplementApproved)
                {
                    var inheritance = Single(await QueryAsync(CatalogQuery.Q1I, target, relationOid));
                    Require(Convert.ToUInt32(inheritance["relation_oid"], CultureInfo.InvariantCulture) == relationOid, "Q1I_OID_MISMATCH");
                    Review(Flag(inheritance, "has_parent_relation") || Flag(inheritance, "has_child_relation"), "Q1I_INHERITANCE_REQUIRES_REVIEW");
                    checks["Q1I"] = "EXPECTATION MATCHED";
                }

                var columns = await QueryAsync(CatalogQuery.Q2, target);
                Require(columns.Count == 2 && columns.Select(row => Text(row, "column_name")).ToHashSet()
                    .SetEquals(new[] { "id", "created_by" }), "Q2_COLUMN_ROWS_MISMATCH");
                foreach (var column in columns)
                {
                    var isId = Text(column, "column_name") == "id";
                    Require(Flag(column, "column_exists") && Flag(column, "exact_uuid_type")
                        && Convert.ToUInt32(column["relation_oid"], CultureInfo.InvariantCulture) == relationOid
                        && column["not_null"] is bool notNull && notNull == isId
                        && (!isId || Flag(column, "single_column_primary_key")), "Q2_COLUMN_COMPATIBILITY_MISMATCH");
                    Review(Text(column, "identity_mode") != "" || Text(column, "generated_mode") != "",
                        "Q2_GENERATED_OR_IDENTITY_REQUIRES_REVIEW");
                }
                checks["Q2"] = "EXPECTATION MATCHED";
                await QueryAsync(CatalogQuery.Q3, target);
                var triggers = await QueryAsync(CatalogQuery.Q4, target);
                // Q4 is catalog-only. Record trigger behavior for separate review,
                // but do not suppress the independent catalog-only Q5 privilege reads.
                // Any trigger still keeps the overall schema result unverified.
                var triggerReviewRequired = triggers.Count != 0;
                checks["Q4"] = triggerReviewRequired ? "REVIEW REQUIRED" : "EXPECTATION MATCHED";

                var role = Single(await QueryAsync(CatalogQuery.Q5Role, target));
                Require(Text(role, "application_role") == target.EvaluatedRole, "Q5_EVALUATED_ROLE_MISMATCH");
                var privileges = await QueryAsync(CatalogQuery.Q5Privileges, target);
                Require(privileges.Count == 6 && privileges.All(row =>
                    Text(row, "application_role") == target.EvaluatedRole
                    && Text(row, "schema_name") == target.Schema
                    && Convert.ToUInt32(row["relation_oid"], CultureInfo.InvariantCulture) == relationOid),
                    "Q5_PRIVILEGE_ROWS_MISMATCH");
                var expectedPairs = new HashSet<string>(StringComparer.Ordinal)
                { "id:SELECT", "id:INSERT", "id:UPDATE", "created_by:SELECT", "created_by:INSERT", "created_by:UPDATE" };
                Require(privileges.Select(row => Text(row, "column_name") + ":" + Text(row, "privilege"))
                    .ToHashSet(StringComparer.Ordinal).SetEquals(expectedPairs), "Q5_PRIVILEGE_PAIRS_MISMATCH");
                Review(privileges.Any(row => !Flag(row, "database_connect") || !Flag(row, "schema_usage")
                    || (Text(row, "privilege") != "UPDATE" && !Flag(row, "effective_column_privilege"))),
                    "Q5_REQUIRED_CATALOG_PRIVILEGE_NOT_OBSERVED");

                // Catalog observations never become automatic schema PASS. Missing
                // inheritance approval/default expressions/EF behavior stay unresolved.
                var creator = columns.Single(row => Text(row, "column_name") == "created_by");
                var id = columns.Single(row => Text(row, "column_name") == "id");
                if (triggerReviewRequired)
                    category = "Q4_TRIGGER_BEHAVIOR_REQUIRES_REVIEW";
                else if (Flag(creator, "catalog_has_default") || Flag(creator, "default_or_generation_entry_present")
                    || !Flag(id, "catalog_has_default"))
                    category = "Q2_DEFAULT_DIFFERS_CANONICAL_REQUIRES_REVIEW";
                else if (!CatalogSql.InheritanceSupplementApproved)
                    category = "EXPECTATIONS_OBSERVED_INHERITANCE_AND_DEFAULT_BEHAVIOR_UNVERIFIED";
                else
                    category = "EXPECTATIONS_OBSERVED_DEFAULT_AND_RUNTIME_BEHAVIOR_UNVERIFIED";
                workOutcome = "WORK_COMPLETED";
                status = "Q1-Q5 CATALOG OBSERVED — SCHEMA STILL UNVERIFIED";
                }
            }
            catch (ExpectationMismatchException failure)
            { status = "EXPECTATION MISMATCH"; category = failure.Category; workOutcome = "WORK_STOPPED_EXPECTATION_MISMATCH"; }
            catch (UnverifiedException failure)
            { status = "UNVERIFIED"; category = failure.Category; workOutcome = "WORK_STOPPED_UNVERIFIED"; }
            catch (OperationCanceledException)
            {
                workDeadlineReached |= WorkBudgetExpired;
                status = "EXECUTION FAILED";
                category = workDeadlineReached ? "WORK_DEADLINE_REACHED" : "PROVIDER_CANCELLED";
                workOutcome = workDeadlineReached ? "WORK_DEADLINE_REACHED" : "WORK_CANCELLED";
            }
            catch (TimeoutException)
            {
                workDeadlineReached |= WorkBudgetExpired;
                status = "EXECUTION FAILED"; category = "PROVIDER_OR_OBSERVATION_TIMEOUT";
                workOutcome = workDeadlineReached ? "WORK_DEADLINE_REACHED" : "WORK_FAILED";
            }
            catch
            { status = "EXECUTION FAILED"; category = "SANITIZED_PROVIDER_OR_METADATA_FAILURE"; workOutcome = "WORK_FAILED"; }

            var rollback = "CLEANUP UNVERIFIED";
            var connectionDisposal = "CLEANUP UNVERIFIED";
            var resourceDisposal = "CLEANUP UNVERIFIED";
            try
            {
                // Check completion BEFORE even invoking DisposeAsync or rollback.
                // If pending, retain ownership; do not close resources under that task.
                EnsureNoPendingOperation();
                if (reader is not null)
                {
                    await DisposeObservedAsync("READER_DISPOSE", () => reader.DisposeAsync().AsTask());
                    reader = null;
                }
                if (command is not null)
                {
                    await DisposeObservedAsync("COMMAND_DISPOSE", () => command.DisposeAsync().AsTask());
                    command = null;
                }
                if (connection.State == ConnectionState.Open)
                {
                    // Independent of the expired work token; still within 60s total.
                    using var rollbackToken = new CancellationTokenSource(Remaining(TimeSpan.FromSeconds(5)));
                    if (transaction is not null)
                    {
                        await ObserveOwnedAsync("TRANSACTION_ROLLBACK", () => transaction.RollbackAsync(rollbackToken.Token), rollbackToken.Token);
                        rollbackAcknowledged = true;
                    }
                    else
                        await ControlAsync(CatalogSql.Rollback, rollbackToken.Token, cleanup: true);
                    rollback = "ACKNOWLEDGED";
                }
                else if (transaction is null)
                    rollback = "NOT_REQUIRED_NO_OPEN_TRANSACTION_OBSERVED";
                else
                    throw new UnverifiedException("ROLLBACK_ACKNOWLEDGEMENT_UNAVAILABLE");

                if (transaction is not null)
                {
                    // Only after acknowledged rollback: no implicit concurrent rollback.
                    await DisposeObservedAsync("TRANSACTION_DISPOSE", () => transaction.DisposeAsync().AsTask());
                    transaction = null;
                }
                await DisposeObservedAsync("CONNECTION_DISPOSE", () => connection.DisposeAsync().AsTask());
                connectionDisposal = "ACKNOWLEDGED";
                resourceDisposal = "ACKNOWLEDGED";
            }
            catch
            {
                // A failed/pending cleanup step stops ALL subsequent provider calls.
                // Completed rollback evidence, if any, remains distinguishable.
                cleanupUncertain = true;
            }
            finally
            {
                // This only releases our timer. It does not cancel/kill a provider.
                // No synchronous Cancel callback can block the observation budget.
                work.Dispose();
            }
            if (cleanupUncertain) status = "CLEANUP UNVERIFIED";
            if (rollbackAcknowledged) rollback = "ACKNOWLEDGED";
            return new(status, category, metadata, checks, workOutcome, workDeadlineReached, terminalCleanupFailure,
                OperationEvidence(), rollback, connectionDisposal, resourceDisposal, resolution,
                "UNVERIFIED", CatalogSql.InheritanceSupplementApproved ? "OBSERVED_CATALOG_ONLY" : "UNVERIFIED",
                "UNVERIFIED", "UNVERIFIED");
        }

        private async Task<List<Dictionary<string, object?>>> QueryAsync(CatalogQuery query, TargetSettings target, uint oid = 0)
        {
            EnsureCanStartWork();
            // Callers cannot provide SQL. Q1-I has its own non-optional approval check.
            if (query == CatalogQuery.Q1I && !allowQ1I)
                throw new UnverifiedException("Q1I_EXECUTION_NOT_APPROVED");
            var sql = query switch
            {
                CatalogQuery.Q0 => CatalogSql.Q0, CatalogQuery.Q1 => CatalogSql.Q1,
                CatalogQuery.Q1I => CatalogSql.Q1I, CatalogQuery.Q2 => CatalogSql.Q2,
                CatalogQuery.Q3 => CatalogSql.Q3, CatalogQuery.Q3IdDefaultIdentity => CatalogSql.Q3IdDefaultIdentity,
                CatalogQuery.Q4 => CatalogSql.Q4,
                CatalogQuery.Q4ConstraintDetails => CatalogSql.Q4ConstraintDetails,
                CatalogQuery.Q5Role => CatalogSql.Q5Role, CatalogQuery.Q5Privileges => CatalogSql.Q5Privileges,
                _ => throw new UnverifiedException("UNKNOWN_QUERY")
            };
            command = new NpgsqlCommand(sql, connection, transaction) { CommandTimeout = 5 };
            if (query != CatalogQuery.Q0)
                command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text,
                    Value = query == CatalogQuery.Q5Role ? target.EvaluatedRole : target.Schema });
            if (query == CatalogQuery.Q5Privileges)
                command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = target.EvaluatedRole });
            if (query == CatalogQuery.Q1I)
                command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Oid, Value = oid });
            reader = await ObserveWorkAsync(query + "_EXECUTE", () => command.ExecuteReaderAsync(work.Token));
            var rows = new List<Dictionary<string, object?>>();
            while (await ObserveWorkAsync(query + "_READ", () => reader.ReadAsync(work.Token)))
            {
                if (rows.Count >= 64) throw new UnverifiedException("CATALOG_OUTPUT_LIMIT_REACHED");
                var row = new Dictionary<string, object?>(StringComparer.Ordinal);
                for (var index = 0; index < reader.FieldCount; index++)
                {
                    var value = reader.IsDBNull(index) ? null : reader.GetValue(index);
                    if (value is char character) value = character == '\0' ? "" : character.ToString();
                    if (value is string text && text.Length > 256) throw new UnverifiedException("CATALOG_STRING_LIMIT_REACHED");
                    if (value is not (null or string or bool or short or int or long or uint))
                        throw new UnverifiedException("UNEXPECTED_CATALOG_VALUE_TYPE");
                    row.Add(reader.GetName(index), value);
                }
                rows.Add(row);
            }
            metadata.Add(query.ToString(), rows); // Only fixed query-selected fields.
            await DisposeObservedAsync("READER_DISPOSE", () => reader.DisposeAsync().AsTask(), duringWork: true);
            reader = null;
            await DisposeObservedAsync("COMMAND_DISPOSE", () => command.DisposeAsync().AsTask(), duringWork: true);
            command = null;
            return rows;
        }

        private async Task ControlAsync(string fixedControl, CancellationToken token, bool cleanup)
        {
            if (cleanup) EnsureNoPendingOperation();
            else EnsureCanStartWork();
            if (fixedControl != CatalogSql.ReadOnly && fixedControl != CatalogSql.StatementTimeout
                && fixedControl != CatalogSql.LockTimeout && fixedControl != CatalogSql.IdleTimeout
                && fixedControl != CatalogSql.Rollback) throw new UnverifiedException("UNKNOWN_CONTROL_STATEMENT");
            command = new NpgsqlCommand(fixedControl, connection, transaction) { CommandTimeout = 5 };
            if (cleanup)
            {
                await ObserveOwnedAsync("ROLLBACK_CONTROL", () => command.ExecuteNonQueryAsync(token), token);
                rollbackAcknowledged = true;
            }
            else await ObserveWorkAsync("TRANSACTION_CONTROL", () => command.ExecuteNonQueryAsync(token));
            await DisposeObservedAsync("COMMAND_DISPOSE", () => command.DisposeAsync().AsTask(),
                duringWork: !cleanup, cleanupToken: cleanup ? token : null);
            command = null;
        }

        private async Task ObserveWorkAsync(string name, Func<Task> start)
        {
            EnsureCanStartWork();
            await ObserveOwnedAsync(name, start, work.Token);
        }

        private async Task<T> ObserveWorkAsync<T>(string name, Func<Task<T>> start)
        {
            EnsureCanStartWork();
            var operation = StartOwnedOperation(name, () => start(), work.Token);
            try
            {
                var result = await ((Task<T>)operation).WaitAsync(work.Token);
                operationObserved = true;
                return result;
            }
            catch
            {
                MarkFailedObservation(operation);
                throw;
            }
        }

        private async Task ObserveOwnedAsync(string name, Func<Task> start, CancellationToken token)
        {
            var operation = StartOwnedOperation(name, start, token);
            try
            {
                await operation.WaitAsync(token);
                operationObserved = true;
            }
            catch
            {
                MarkFailedObservation(operation);
                throw;
            }
        }

        private async Task DisposeObservedAsync(string name, Func<Task> start,
            bool duringWork = false, CancellationToken? cleanupToken = null)
        {
            try
            {
                if (duringWork)
                    await ObserveWorkAsync(name, start);
                else if (cleanupToken is CancellationToken token)
                    await ObserveOwnedAsync(name, start, token);
                else
                {
                    // Compute the bound BEFORE invoking the deferred factory.
                    using var disposalToken = new CancellationTokenSource(Remaining(TimeSpan.FromSeconds(5)));
                    await ObserveOwnedAsync(name, start, disposalToken.Token);
                }
            }
            catch
            {
                // Any failed/uncertain disposal is terminal across BOTH phases.
                // Completed disposal faults are not ordinary execution faults.
                terminalCleanupFailure = true;
                cleanupUncertain = true;
                throw;
            }
        }

        private Task StartOwnedOperation(string name, Func<Task> start, CancellationToken token)
        {
            EnsureNoPendingOperation();
            _ = Remaining(TimeSpan.FromSeconds(60));
            token.ThrowIfCancellationRequested();
            operationName = name;
            operationStartFailed = false;
            operationObserved = false;
            try
            {
                activeOperation = start() ?? throw new UnverifiedException("PROVIDER_TASK_NOT_RETURNED");
            }
            catch
            {
                // No Task was returned, so provider lifecycle cannot be established.
                operationStartFailed = true;
                cleanupUncertain = true;
                throw;
            }
            var operation = activeOperation;
            // Passive bounded registration, not a new provider operation. Observe any
            // late exception without waiting forever or performing automatic cleanup.
            // The capture retains this owner/resources until the exact task completes.
            _ = operation.ContinueWith(completed =>
            {
                if (completed.IsFaulted) _ = completed.Exception;
                GC.KeepAlive(this);
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            return operation;
        }

        private void MarkFailedObservation(Task operation)
        {
            // A completed failure/cancellation is evidence of Task completion.
            // A pending Task or success not returned by WaitAsync can leave an
            // unclaimed reader/transaction result. Never infer ownership resolution.
            if (!operation.IsCompleted || operation.IsCompletedSuccessfully)
            {
                operationObservationAbandoned = true;
                cleanupUncertain = true;
            }
            else
                operationObserved = true;
            if (operation.IsFaulted) _ = operation.Exception;
        }

        private void EnsureNoPendingOperation()
        {
            if (terminalCleanupFailure)
            {
                cleanupUncertain = true;
                throw new UnverifiedException("TERMINAL_RESOURCE_DISPOSAL_FAILURE");
            }
            if (operationStartFailed)
            {
                cleanupUncertain = true;
                throw new UnverifiedException("PROVIDER_START_LIFECYCLE_UNVERIFIED");
            }
            if (activeOperation is { IsCompleted: false })
            {
                cleanupUncertain = true;
                throw new UnverifiedException("OWNED_PROVIDER_OPERATION_STILL_PENDING");
            }
            if (operationObservationAbandoned)
            {
                cleanupUncertain = true;
                throw new UnverifiedException("ABANDONED_PROVIDER_RESULT_OWNERSHIP_UNVERIFIED");
            }
            if (activeOperation is { IsFaulted: true }) _ = activeOperation.Exception;
        }

        private bool WorkBudgetExpired => work.IsCancellationRequested || clock.Elapsed >= TimeSpan.FromSeconds(50);

        private void EnsureCanStartWork()
        {
            EnsureNoPendingOperation();
            if (WorkBudgetExpired)
            {
                workDeadlineReached = true;
                throw new OperationCanceledException(work.Token);
            }
        }

        private ProviderOperationEvidence OperationEvidence()
        {
            var state = operationStartFailed ? "START_FAILED"
                : activeOperation is null ? "NONE"
                : !activeOperation.IsCompleted ? "STILL_PENDING"
                : activeOperation.IsFaulted ? "FAULTED"
                : activeOperation.IsCanceled ? "CANCELED"
                : "COMPLETED";
            var observation = operationStartFailed ? "START_LIFECYCLE_UNVERIFIED"
                : operationObservationAbandoned ? "OBSERVATION_ABANDONED_OWNERSHIP_UNVERIFIED"
                : operationObserved ? "COMPLETION_OBSERVED"
                : "UNVERIFIED";
            return new(operationName, state, observation);
        }

        private TimeSpan Remaining(TimeSpan maximum)
        {
            var remaining = TimeSpan.FromSeconds(60) - clock.Elapsed;
            if (remaining <= TimeSpan.Zero) throw new TimeoutException();
            return remaining < maximum ? remaining : maximum;
        }

        private static Dictionary<string, object?> Single(List<Dictionary<string, object?>> rows)
        {
            Require(rows.Count == 1, "SINGLE_CATALOG_ROW_REQUIRED");
            return rows[0];
        }
        private static string Text(Dictionary<string, object?> row, string key) => row[key] as string ?? "";
        private static bool Flag(Dictionary<string, object?> row, string key) => row[key] is true;
        private static void Require(bool condition, string category)
        {
            if (!condition) throw new ExpectationMismatchException(category);
        }
        private static void Review(bool condition, string category)
        {
            if (condition) throw new UnverifiedException(category);
        }
    }
}

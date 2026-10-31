# Schema Gate Step 09 — offline Npgsql catalog inspector source

Date: 2026-10-04, Asia/Bangkok.

**STEP 09 SOURCE CREATED — UNBUILT / UNEXECUTED.** Source is isolated and deliberately unable to open a database connection while authentication remains unapproved. No compilation, dependency restore, tests, client execution, SQL or working-connection evidence is claimed.

Authorization: [Step 09 attachment](<C:/Users/ADMIN/.codex/attachments/e9c92307-95fb-40af-a4b5-4d6ed45a10b7/Pasted text.txt>). Reviewed current Q0–Q5 plan, Steps 06/07/08 and Phase 00 creator-only policy. No policy/query conflict was found. New operator observations of lam/UID 1000, psql pg_wrapper/client 16.15 and .NET/ASP.NET Core 8.0.31 are attributed to the operator; they do not retrospectively verify the Step 08 failed UID check or current authentication/session behavior.

## 1. Exact created files

All six project files are new under `D:\CVFlow\tools\CVFlow.SchemaInspector\`:

| File | Responsibility |
|---|---|
| [CVFlow.SchemaInspector.csproj](D:/CVFlow/tools/CVFlow.SchemaInspector/CVFlow.SchemaInspector.csproj) | Standalone net8 console project; direct existing assembly references only. |
| [Program.cs](D:/CVFlow/tools/CVFlow.SchemaInspector/Program.cs) | Strict argument parsing entry point, categorical JSON and exit codes; no raw exception/argument logging. |
| [TargetSettings.cs](D:/CVFlow/tools/CVFlow.SchemaInspector/TargetSettings.cs) | Six mandatory explicit target settings; no implicit DB/schema/role selection. |
| [AuthenticationGate.cs](D:/CVFlow/tools/CVFlow.SchemaInspector/AuthenticationGate.cs) | Unconditional unresolved-authentication denial before connection construction. |
| [CatalogSql.cs](D:/CVFlow/tools/CVFlow.SchemaInspector/CatalogSql.cs) | Literal reviewed catalog statements/control SQL; separate disabled Q1-I policy. |
| [CatalogInspector.cs](D:/CVFlow/tools/CVFlow.SchemaInspector/CatalogInspector.cs) | Native positional binding, ordered expectation checks, bounded observation/cleanup and conservative result classification. |

The seventh new file is this report: `D:\CVFlow\docs\agent\cvflow_creator_only_schema_gate_step09_offline_inspector.md`. No existing application, project, solution, test, SQL plan, policy or historical report was edited. No project was added to CVFlow.sln.

## 2. Isolation and dependency evidence

Read the existing cached `C:\Users\ADMIN\.nuget\packages\npgsql\8.0.3\npgsql.nuspec` as package metadata. It declares a net8.0 assembly group and Microsoft.Extensions.Logging.Abstractions 8.0.0 as its net8 dependency. That dependency's existing nuspec declares Microsoft.Extensions.DependencyInjection.Abstractions 8.0.0 for net8. File metadata confirms all three existing assemblies:

- `C:\Users\ADMIN\.nuget\packages\npgsql\8.0.3\lib\net8.0\Npgsql.dll`
- `C:\Users\ADMIN\.nuget\packages\microsoft.extensions.logging.abstractions\8.0.0\lib\net8.0\Microsoft.Extensions.Logging.Abstractions.dll`
- `C:\Users\ADMIN\.nuget\packages\microsoft.extensions.dependencyinjection.abstractions\8.0.0\lib\net8.0\Microsoft.Extensions.DependencyInjection.Abstractions.dll`

The project uses direct Reference/HintPath items to these existing files. **No PackageReference, package download, install, assembly copy or dependency restoration occurred.** The two Microsoft assemblies are Npgsql's existing required transitive dependencies, not another client/framework introduced for convenience. An MSBuild pre-reference guard reports missing files rather than fetching replacements.

Windows HintPath root is the existing cache above. The non-Windows root is the same cache proposed through `/mnt/c/Users/ADMIN/.nuget/packages`; Linux mount accessibility is UNVERIFIED, not assumed functional. No NuGet cache/configuration containing credentials was opened. SDK props/targets are imported explicitly after disabling Directory.Build.props/targets imports, so repository application build hooks are not inherited. No EF/API/Infrastructure/test references, hosted services, migrations or fixture startup.

Source reference feasibility is established by manifest/file evidence only. No MSBuild evaluation or SDK availability proof occurred. A future .NET SDK build may require SDK-generated framework/asset bookkeeping even with no PackageReference; **a working no-restore build is not claimed**. If later approval cannot build using existing tooling/files without prohibited restoration/installation, stop; do not fetch or replace anything. The operator's runtime observations do not prove a Linux SDK is installed.

## 3. SQL inventory and binding

| Statement | Native parameters | Behavior |
|---|---|---|
| Q0 | None | Current DB/login/effective-role/version/read-only/isolation/search_path/current-schema/replication-role metadata. |
| Q1 | `$1` schema, Text | Only jobs in the exact supplied schema; OID/kind/RLS/rule/partition/visibility metadata. |
| Q1-I | `$1` schema, Text; `$2` Q1 OID, Oid | Parent/child existence against pg_inherits only; disabled execution. |
| Q2 | `$1` schema, Text | Exactly id/created_by existence, exact UUID, nullable/key/default/generated flags. |
| Q3 | `$1` schema, Text | Default/generated dependency names/flags, never expression/body evaluation. |
| Q4 | `$1` schema, Text | INSERT/UPDATE trigger structural metadata, no bodies/conditions/arguments. |
| Q5 role-only | `$1` evaluated role, Text | Corrected statement-local role binding, no schema argument. |
| Q5 privileges | `$1` schema, Text; `$2` evaluated role, Text | Named role/two-column CONNECT/USAGE/SELECT/INSERT/UPDATE predicate metadata. |

SQL is copied as fixed source literals from the reviewed plan (Q1-I from Step 07). No CLI SQL, interpolated identifier, arbitrary connection string, schema inventory or relation traversal. NpgsqlParameter entries are unnamed, explicitly typed and added in positional order. Schema/role are comparison values against catalogs, not dynamically quoted identifiers. No psql substitution, PREPARE/EXECUTE text workaround or application-data SELECT.

Transaction control is fixed: Npgsql BeginTransactionAsync(REPEATABLE READ), then `SET TRANSACTION READ ONLY`, followed by transaction-local statement/lock/idle timeouts **before Q0**. No catalog query runs before read-only setup. Explicit rollback is the only transaction completion path; no COMMIT method/statement exists.

## 4. Target and authentication safeguards

Required CLI settings are exactly `--database`, `--major`, `--schema`, `--login-role`, `--effective-role`, `--evaluated-role`, each with one value. Missing/duplicate/unknown options fail without echoing supplied values. Non-secret names are narrowly limited to ASCII lower-case PostgreSQL-style identifiers, maximum 63 characters; the current catalog implementation requires explicitly supplied major 16. Other identifier formats/versions need review rather than silently modifying SQL.

No default postgres/public/cvflow_test/current-user role. Explicit postgres role substitution is rejected. Transport cannot be overridden: Unix socket directory `/var/run/postgresql`, port 55432; no host/port/connection-string/password option, TCP/relay selection or retry. Linux-only context and effective UID 1000 are required using the local OS geteuid API, not a subprocess. This verifies UID only; approved username lam/host context still requires operator verification before any future launch.

**AuthenticationGate.ApplyApprovedMechanism always throws UNVERIFIED/AUTHENTICATION_MECHANISM_NOT_APPROVED before NpgsqlConnection construction or OpenAsync.** There is no runtime unlock flag, caller-provided credential mechanism, environment read, password/passfile lookup, implicit trust attempt or fabricated operator approval. The session code is intentionally dormant. It must remain so until separately approved source work implements a reviewed private mechanism and operational session approval is obtained. Do not remove the gate to test connectivity.

Historical socket/TCP trust restoration and fixture SCRAM mismatch remain unresolved. Neither approved test-role text nor successful trust acceptance would prove password correctness. This source does not inspect/change HBA, rotate credentials, substitute privileged identities or diagnose authentication. It must not be marketed as a ready authentication-capable tool.

## 5. Ordered checks and result handling

Q0 requires one row and exact expected DB/login/effective-role/major, transaction_read_only=on and repeatable-read isolation. Only after it matches can Q1–Q5 proceed. Q1 requires intended ordinary jobs and stops for partition/RLS/rewrite concerns. Q2 requires exactly the two expected columns, same Q1 relation OID, exact UUID and canonical id/creator nullability/key/generation properties. Missing columns/rows are mismatch, not success.

Q3 dependency metadata is never a benign-default verdict. Q4 trigger presence stops for review. Q5 role and six column/privilege pairs are checked, CONNECT/USAGE/SELECT/INSERT deficiencies retain review; UPDATE flags are reported without automatic grants or ownership-transfer permission. Canonical creator default discrepancies retain conservative review. No schema compatibility PASS is emitted merely because rows exist.

JSON contains only fields selected by fixed catalog queries, fixed categories, per-check EXPECTATION MATCHED observations and cleanup statuses. Output is capped at 64 rows per query and 256 characters per string; exceeding bounds stops without dumping excess data. Error paths suppress exception messages, stack traces, SQL, input arguments, connection strings and provider details. IncludeErrorDetail=false and PersistSecurityInfo=false are explicit; no logger/provider transcript is created by this source. Host/EDR/server logging is not proven absent.

Result categories distinguish EXPECTATION MISMATCH, UNVERIFIED, EXECUTION FAILED and CLEANUP UNVERIFIED. Individual successful identity/column checks are marked EXPECTATION MATCHED; overall compatibility deliberately stays UNVERIFIED while inheritance/default/EF/security behavior is not established. No app rows, candidate PII, verifiers, function/trigger bodies or unrelated inventory are selected.

## 6. Timeouts and cleanup design

If a separately approved authentication implementation eventually enables the session:

- Exactly one owned NpgsqlConnection; Pooling=false, Multiplexing=false, connection and command timeouts 5s, bounded CancellationTimeout 1000ms; no shared data source/retry.
- Work cancellation fires at 50s. Shared Stopwatch limits cleanup observations to 60s total, reserving cleanup time instead of adding an unbounded phase after the deadline.
- Transaction-local statement_timeout=5s, lock_timeout=1s, idle_in_transaction_session_timeout=30s before Q0. Open/begin/setup/reader/command disposal all carry work observation bounds.
- Active provider task is tracked. If an observation times out while work is still pending, no concurrent rollback command is issued; cleanup remains UNVERIFIED.
- Otherwise explicit rollback uses a fresh, independently bounded token (up to 5s within the remaining total budget). Readers/commands are disposed; transaction/connection disposal is observed with bounded remaining waits. If uncertain transaction disposal could imply a concurrent rollback, it is not treated as verified completion; owned connection closure is attempted and uncertainty retained.
- There is no global/session/process enumeration or kill, WSL shutdown or service action. No database client child or relay is spawned.

**Deadlines bound observation, not guaranteed provider/backend termination.** A timed-out async operation/disposal may continue. Client rollback/disposal acknowledgements are not independent proof of backend disappearance; the output always labels that proof UNVERIFIED. Missing rollback/disposal completion changes result to CLEANUP UNVERIFIED rather than a false success. No cleanup method executed in Step 09, because no code ran.

## 7. Q1-I remains disabled

`CatalogSql.InheritanceSupplementApproved` is an unconditional false property, not an option/environment input. Both orchestration and QueryAsync enforce it. Q1-I cannot run through the supported inspector path; separately approved source change and session approval are required to enable it. Existing Q0–Q5 still collect partial evidence with an explicit inheritance gap.

If later enabled, same Q1 OID/schema and false parent/child flags are required; relationships cause review, not recursion. No existing query plan or approval record was altered by adding its dormant source.

## 8. Static evidence versus unverified behavior

Performed file/manifest/XML-documentation reads and source inspection only. Cached Npgsql XML confirms ValueTask transaction API and documented timeout/error-detail/multiplexing controls used in the source. Corrected an empty exception declaration and added explicit per-check labels during source review, without running anything.

**Compilation: NOT RUN. Restore: NOT RUN. Tests: NOT RUN. Execution/connections/SQL: NOT RUN.** No fresh PASS/FAIL test counts exist. Source inspection does not prove the gate, parameter wire binding, host/UID context, Unix-socket handling, deadline enforcement, cancellation/rollback/disposal or absence of leaks under runtime logging.

Uncertainties include Linux package-cache mount access, existing SDK/reference packs, build-asset requirements, exact API/compiler compatibility, managed dependency loading, libc UID call, driver behavior on failure/cancellation, output caps and concurrent cleanup paths. These require separately approved offline build/review/tests before any live execution. No claim that this source is already safe to connect is made.

## 9. Remaining explicit approvals

1. Separate **offline-only build/verification** scope with existing SDK/cache and no provider connection; if restoration/installation is required, stop for its own decision. No build command executed or authorized here.
2. Separate source/design approval for private authentication handoff and genuine session authorization; unresolved mechanism remains denied. Historical trust limitations must be explicitly addressed, not bypassed with passwordless success.
3. Confirm actual ordinary Linux lam/UID 1000 host context, exact test database/schema/server expectation, inspection/effective/Q5 roles and local-socket availability. None is inferred from runtime version or historical metadata. Results must remain separate from Development.
4. Separate Q1-I execution/source enablement approval if desired; it is outside default Q0–Q5 execution.
5. Separate one-session Q0-first database-access approval after offline evidence, reviewed auth/cleanup and target confirmations. No privileged substitute, TCP/5432 fallback, relay recovery, schema repair or application-writing test is included.
6. Phase 01B/application persistence work remains separately gated; even eventual metadata success would not approve it automatically.

## 10. Scope confirmation and stop

No build, restore, test, run, publish, DLL load, inspector execution, WSL/Linux invocation, socket/TCP/database connection, SQL, credential/HBA/environment-value read, package installation, service/relay operation, application/EF/migration/test modification or Phase 01B work occurred. File tools created only the six isolated project files and this report. No application source, package configuration, solution, existing SQL plan or historical evidence changed.

LEARN-001/006 applied: source completeness and local dependency metadata are not compilation or PostgreSQL runtime/security acceptance. Authentication/session/cleanup remain deliberately unverified.

**STEP 09 SOURCE CREATED — UNBUILT / UNEXECUTED. STOP. No Step 10, Q0–Q5 execution or Phase 01B follows.**

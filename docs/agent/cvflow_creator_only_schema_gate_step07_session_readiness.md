# Schema Gate Step 07 — database session readiness review

Date: 2026-10-04, Asia/Bangkok. Strictly static review; no database/client/runtime execution.

**Executive verdict: BLOCKED.** The operator's local metadata establishes a plausible socket/client route, but an approved native-binding client in that Linux context, exact schema/roles/server expectations, authentication scope and verified bounded cleanup are not yet established. The design below is concrete at the query/API level; it is **not a verified executable client or working connection**.

## 1. Evidence and consistency

Reviewed the current schema-gate plan, Steps 06/06B/06C, Phase 00 policy contract and Phase 01A implementation report. Those required documents exist. Phase 00 defines the operator-approved creator-only/Admin/legacy-null policy; Phase 01A implements offline primitives but does not wire creator persistence/resource enforcement. Physical metadata is a prerequisite, not acceptance of those operations.

| Evidence | Classification | Limit |
|---|---|---|
| Operator's 2026-10-04 interactive Ubuntu observation: UID 1000; 16/main online at 55432 | OPERATOR-OBSERVED | Not independently rerun here; username/approved execution identity still needed. Nonzero UID means non-root, not absence of all privileges or approved DB identity. |
| Operator's socket observation: `/var/run/postgresql/.s.PGSQL.55432`, socket, 777, UID 105/GID 109 | OPERATOR-OBSERVED | No connection, authentication, server/database identity or current role proof. Numeric ownership does not justify inferring a username. |
| Operator discovered `/usr/bin/psql` | OPERATOR-OBSERVED | Exact executable type, symlink/wrapper/target, installed version and native binding features unverified. |
| Current plan has corrected Q5 role-only `$1`, separate privilege `$1` schema/`$2` role | VERIFIED source | Not executed or client-validated. |
| Cached Npgsql 8.0.3 net8 library/docs and repository test-output Npgsql.dll exist | VERIFIED local file/source metadata | Windows-side presence is not an approved Linux runtime, adapter or working client. |
| Step 06B initialization wrapper timed out at 15s, exit 124; Step 06C later listed WSL Stopped | HISTORICAL ONLY | Child exit/cleanup and timeout cause remain unresolved. Operator's interactive session is another observation, not proof of that child's outcome. |
| Earlier socket trust restoration and SCRAM fixture-credential failure | HISTORICAL ONLY | Current HBA/authentication/credential correctness not inspected. |
| Current exact database/schema, session and evaluated roles, SQL connectivity, client lifecycle | UNVERIFIED | Must not be inferred from socket/cluster/client names. |
| Development uses this test target | UNVERIFIED | No Development configuration/runtime evidence. |

The reported interactive online state and Step 06C's stopped state occurred in different contexts/times; exact ordering/time details are not supplied. They need not contradict, but neither is silently promoted into a current agent observation. No missing document was fabricated. The earlier absolute-client-path unknown is narrowed by **operator observation**, not independent filesystem proof.

## 2. Exact target requirements

Before approval, the operator must name:

- Existing Ubuntu-24.04 context and ordinary Linux username corresponding to the approved execution UID; do not infer the distro default user or use root/postgres.
- Exact intended local socket directory `/var/run/postgresql`, port **55432**, expected cluster/server identity and approved major **16**. Socket basename and major/name alone do not establish the same physical instance as historical records. No TCP or 5432 fallback.
- Exact database: **cvflow_test is proposed only**, not yet a current session observation or an approved Development target.
- Exact schema for intended `jobs`, with relevant unqualified jobs resolution. No inferred public schema or search of other schemas for a convenient table.
- Inspection login, expected effective role and separately evaluated Q5 role. Historical cvflow_test_user is a candidate only; default Linux UID does not select a DB login.
- Whether observation under the existing local authentication mechanism is acceptable, and the approved private mechanism if credentials are required. No secrets are supplied in chat/arguments/report.

Q0 will confirm database/login/effective-role/version/read-only/isolation metadata after approval. It does not return a physical cluster system identifier or authentication method. Exact physical-server/route expectations need independently approved evidence; do not add privileged pg_control_system/control-file inspection or substitute a superuser to obtain it. Any server-identity uncertainty must remain explicit rather than claiming exact-instance proof from Q0.

Q1 plus the supplement below distinguish ordinary (`r`), partitioned (`p`), view (`v`), foreign (`f`) and inheritance relationships. Only an intended ordinary table without unresolved relationships/behavior can advance this bounded two-column compatibility gate. Unexpected kinds stop; no automatic traversal of partitions/parents.

Results are scoped to the named **test instance**. Even compatible columns there do not establish Development schema, API configuration, successful EF writes or creator-only enforcement. No Phase 01B approval follows automatically.

## 3. Proposed client and native binding mechanism

### psql is not proven sufficient

Ordinary `psql -v name=value` and SQL `:name`/quoted-variable expansion are client-side text substitution, **not PostgreSQL extended-protocol Bind parameters**. Quoting can help prevent injection but does not meet this plan's native-binding requirement. Feeding raw `$1`/`$2` query text to ordinary unbound execution does not supply values. SQL-text PREPARE/EXECUTE construction or a shell interpolation workaround is not the selected binding strategy.

The operator's `/usr/bin/psql` discovery proves neither installed feature/version nor an approved native binding invocation. No installed psql documentation/source sufficient to establish an exact supported binding command was found in the reviewed repository evidence. This report does not assume absence or presence of version-specific bind features. No psql command, including --version, was run.

### Existing-library candidate: Npgsql 8.0.3, conditional Linux host

Exact statically observed candidate library:

`C:\Users\ADMIN\.nuget\packages\npgsql\8.0.3\lib\net8.0\Npgsql.dll`

Its matching [local XML API documentation](</C:/Users/ADMIN/.nuget/packages/npgsql/8.0.3/lib/net8.0/Npgsql.xml:1552>) documents positional parameter ordering (lines 1552–1559), CommandTimeout (2063), async reader cancellation (2243), async transactions (2745/2758), Unix-socket connection DataSource reporting (2653), and CancellationTimeout (3562). This is static documentation evidence, not assembly execution. Infrastructure already declares Npgsql EF provider use in [CVFlow.Infrastructure.csproj](D:/CVFlow/src/CVFlow.Infrastructure/CVFlow.Infrastructure.csproj:10); `D:\CVFlow\tests\CVFlow.Infrastructure.Tests\bin\Debug\net8.0\Npgsql.dll` also exists, but its exact resolved version was not inferred from the filename.

**Proposed native mechanism:** fixed query CommandText on NpgsqlCommand; unnamed typed NpgsqlParameter entries appended in positional order; values transmitted as parameters rather than interpolated into SQL. Schema/role names here are comparison values against catalog columns, not interpolated identifiers. Use explicit Text/Oid types and no mixed named/positional collection.

Illustrative API-level design, not an implemented/executed adapter:

```csharp
command.CommandText = fixedCatalogSql; // literal reviewed SQL only
command.Parameters.Add(new NpgsqlParameter
    { NpgsqlDbType = NpgsqlDbType.Text, Value = approvedSchema });
// For statements with a second parameter only:
command.Parameters.Add(new NpgsqlParameter
    { NpgsqlDbType = NpgsqlDbType.Text, Value = approvedEvaluatedRole });
```

For local socket execution this library needs an **existing approved Linux .NET host and compatible dependencies**. Their absolute paths/availability and mounted library access are UNVERIFIED. A Windows Npgsql.dll cannot directly turn a Windows process into a Linux Unix-socket client. No WSL mount path, Linux dotnet/pwsh installation or approved adapter is assumed; no executable/package is introduced. A new adapter/source change would require its own authorization. Do not run the existing test executable/testhost to reuse the DLL.

Thus Npgsql is a documented binding-capable **candidate**, not an approved operational client today. If an existing Linux host cannot be established without installation, stop and reassess an already installed client's documented bind capability under a separate review; do not create or install a substitute.

## 4. Statement-local mapping

| Statement | Parameters in order | Expected result gate |
|---|---|---|
| Q0 | None | One row; match approved DB/login/effective role/major/read-only/isolation before subsequent queries. |
| Q1 | `$1`: confirmed schema, Text | Exactly one intended jobs relation; record OID/kind/flags. |
| Proposed Q1-I below | `$1`: schema, Text; `$2`: Q1 relation OID, Oid | Exactly one same relation; relationship flags false for this ordinary-table gate. |
| Q2 | `$1`: schema, Text | Two wanted-column rows, both exist/exact UUID; id non-null/single-column PK, creator canonical nullable; review generation/default flags. |
| Q3 | `$1`: schema, Text | Dependency metadata only; zero rows/function names do not prove benign defaults. |
| Q4 | `$1`: schema, Text | Trigger metadata only; absence does not prove EF behavior. |
| Q5 role-only | `$1`: evaluated role, Text | Exactly one role; **no schema argument in this statement**. |
| Q5 privileges | `$1`: schema, Text; `$2`: evaluated role, Text | Six rows for two existing columns × three privilege categories; report CONNECT/USAGE/column flags, not write permission exercise. |

The Step 06 correction is preserved. No change to the original plan is made in Step 07. Commands execute separately on the same dedicated connection/transaction; roles are never switched.

## 5. Catalog coverage and minimal supplement

Q1's `relispartition` does not cover ordinary PostgreSQL inheritance. Propose only this catalog-only relationship check, **not executed and not added to the approved whitelist automatically**:

```sql
SELECT c.oid AS relation_oid,
       EXISTS (
           SELECT 1 FROM pg_catalog.pg_inherits AS i
           WHERE i.inhrelid = c.oid
       ) AS has_parent_relation,
       EXISTS (
           SELECT 1 FROM pg_catalog.pg_inherits AS i
           WHERE i.inhparent = c.oid
       ) AS has_child_relation
FROM pg_catalog.pg_namespace AS n
JOIN pg_catalog.pg_class AS c ON c.relnamespace = n.oid
WHERE n.nspname = $1 AND c.relname = 'jobs'
  AND c.oid = $2::pg_catalog.oid;
```

Bind schema plus the already observed Q1 OID. No parent/child names, application rows, recursive traversal, locks or unrelated relation inventory is returned. Zero/multiple rows or OID mismatch stops. A parent or child relationship, including partition relationships, requires a separately bounded follow-up design; no compatibility acceptance from a single-relation inspection. Static PostgreSQL 16 catalog review is not parser/runtime proof.

Other existing limits remain:

- Q2 explicitly represents missing columns only when the target exists; zero relation rows stop. NULL flags are not successful compatibility. Domains are not silently accepted as exact UUID.
- Q3 omits expressions and may omit built-in/pinned dependencies; no listed dependency is not proof of a constant/harmless default.
- Q4 omits function/condition/argument bodies; enabled write triggers, RLS/rewrite flags or unexpected defaults retain INCONCLUSIVE/BLOCKED. No sensitive-definition query is automatically included.
- Catalog SELECT/INSERT/UPDATE predicates in Q5 do not issue writes, bypass RLS or prove application authorization. Denied UPDATE(created_by) is not an automatic grant request; eventual EF write shape must preserve immutable creator policy.
- Catalog snapshots/column types do not demonstrate EF INSERT/UPDATE, creator round trip, JWT/resource enforcement or permanent deployment compatibility. No application-row or behavioral persistence tests are authorized.

## 6. Authentication/role boundary

The historical [authentication execution report](D:/CVFlow/docs/agent/task023f3_auth_remediation_execution_report.md:5) records SCRAM failure of the then-existing fixture credential and rollback restoring general socket/TCP trust. No current HBA/credential/verifier was inspected. Later metadata and library existence do not resolve credential correspondence.

Direct use of an operator-approved inspection login under existing socket policy needs explicit approval. If existing trust is accepted for this limited catalog observation, it must be disclosed as **accepted session identity without password proof**, not bypass detection or authentication-isolation acceptance. Q0 does not identify the matched HBA method. If password-authenticated evidence is required, that path is BLOCKED until independently approved authentication work establishes it; no trust addition, privileged substitute or silent transport switch is proposed.

UID 1000 is operator-observed only. Exact username and approval as execution identity still needed. No sudo/su/runuser, OS-postgres/root launch, SET ROLE or other-login fallback. Existing private credentials, if needed, must be supplied through an already reviewed mechanism without display, secret-bearing arguments/logs or configuration dumps. No credential handoff is implemented here.

Local sockets do not demonstrate Windows TCP/TLS negotiation or relay destination. Operator approval must explicitly scope this as local test-instance metadata, not silently disable a TLS policy for a claimed Windows test.

## 7. Timeout, cancellation, rollback and cleanup design

Proposed boundary for a future **in-process Npgsql client in the approved Linux host**, conditional on adapter review:

- One direct connection, explicit approved host/socket directory/port/database/username, no multi-host/TCP fallback, no retries, no pooling or multiplexing. No shared API/test data source, workers or reset fixture.
- Connection timeout 5s, CommandTimeout 5s and a nonzero bounded cancellation wait (candidate CancellationTimeout 1000ms). Use linked CancellationTokens for open, setup, read and command execution. Cancellation may send a protocol cancellation request for this owned session; that database transport effect must be included in future approval, not called “no network.”
- Whole session wall-clock budget 60s **including cleanup**: stop new work by 50s, reserve up to 5s for independently token-bounded rollback and up to 5s for disposal/cleanup acknowledgement. Shorter per-command limits still apply. A runtime that cannot respect these bounds is not execution-ready.
- Begin repeatable-read and set transaction read-only before Q0, plus transaction-local statement_timeout=5s, lock_timeout=1s, idle_in_transaction_session_timeout=30s. Setup commands are bounded too. Q0 checks actual flags, not intention. No persistently altered settings.
- On failure/cancellation stop scheduling queries. Use a **fresh cleanup token** rather than the expired work token for explicit ROLLBACK; do not mask the original error if rollback fails. Dispose readers/commands/transaction/connection in finally. No COMMIT, application statement, SET ROLE or repair.

Using a client library in one approved process avoids spawning a separate psql child, but does not by itself prove hard deadline enforcement. Async disposal/cancellation completion must be verified for the reviewed adapter; racing a timer against DisposeAsync is only an observation limit and cannot be called guaranteed cleanup.

Cleanup evidence can be obtained from the **owned client only**: explicit rollback acknowledgement, connection closed/disposed completion and return from the same bounded adapter invocation. Pooling=false avoids intentionally retaining this connection. No global process/session enumeration, kill command, wsl shutdown or service action is needed or allowed. Those acknowledgements are client-level evidence, not independent proof of server backend disappearance. If an independent backend-termination proof is required, the present whitelist cannot provide it; request a separately reviewed narrowly owned-session mechanism rather than silently adding SQL or privileged monitoring.

On a hung host/WSL wrapper or missing acknowledgement, report **cleanup UNVERIFIED**, stop and request a scoped follow-up. Disposing a Windows launcher does not establish Linux/client/backend termination; Steps 06B/06C demonstrate why those lifecycle facts must remain separate. Any host-launch strategy, retained owner identity and safe interrupt/cleanup need review before client execution.

## 8. Prerequisites and smallest next action

Before a session approval can be concrete, resolve all of:

1. Non-secret exact server/route expectations, proposed test DB confirmed by operator, jobs schema/resolution, inspection login/effective role and Q5 evaluated role.
2. Approved ordinary Linux username/UID and current availability of the named distro/cluster/socket; manual observations cannot fill all identities or guarantee future state.
3. Existing Linux client/host absolute paths, provenance/versions/dependencies and supported native binding. Npgsql candidate and operator-observed psql are not yet an operational approval.
4. Reviewed fixed-SQL adapter/output whitelist, statement-local bindings, deadline/cancellation/error/rollback/disposal proof. No tests, API startup or ORM auto-initialization path.
5. Explicit local-authentication decision/private mechanism with unresolved historical trust/credential limitations acknowledged. No unapproved assumptions or privileged substitutes.
6. Explicit approval of Q1-I if inheritance coverage is required; otherwise retain that acceptance gap. Approve Q0–Q5 and exact safeguards as a separate session task.

**Smallest next action:** a separately authorized, non-connecting client-capability review in the operator's ordinary Linux context. Limit it to exact psql file/wrapper/version documentation and any existing .NET host/dependency paths plus locally available API documentation; no psql execution or DB probe. Establish whether an existing client's native binding is supportable. If Linux runtime checks are necessary, provide exact non-connecting checks and request their own approval first. If no existing suitable client can be established, stop—no installation or executable creation follows automatically.

A separately approved isolated synthetic adapter check, if later needed, must use fictional parameters and no provider connection; it cannot be treated as server bind or cleanup runtime proof. Adapter implementation itself needs explicit source scope. Only after these findings and target/authentication confirmations should one Q0-first session be proposed.

## 9. Work performed / no execution

Only static report/source/API-documentation reads and local filename/file metadata inspection were performed. The Npgsql assembly was not loaded or executed; XML documentation inspection is not a runtime API check. No network request or remote documentation fetch was made. No WSL/Linux command, psql/Npgsql client invocation, socket/TCP/database connection, SQL, pg_isready, service/relay start/stop, credential/HBA/environment-value read, dependency install, build/test/migration/reset or Phase 01B action occurred.

Only this new report was created. Original SQL plan, policy contract, historical reports, application/EF source, settings, credentials and database objects were preserved. LEARN-001/006 applied: documentation, operator metadata and API design are not executed database verification.

**STEP 07 BLOCKED — approved Linux native-binding client/adapter, target/schema/role confirmations, authentication scope and bounded cleanup evidence remain unresolved. STOP.**

# Milestone 10 — WSL inventory and physical-schema gate

Date: 2026-10-04. **PHYSICAL SCHEMA EVIDENCE INSUFFICIENT.** Decision case **C: intended Development target unknown**. No database connection, SQL, client invocation, credential access or service/distribution startup authorized or performed.

## 1. Fresh non-secret OS discovery

The sole host-inventory child command attempted:

```text
C:\Windows\System32\wsl.exe --list --verbose
```

Used an in-memory ProcessStartInfo wrapper: fixed executable/arguments, UseShellExecute=false, CreateNoWindow=true, redirected asynchronous stdout/stderr, 15,000ms WaitForExit observation bound. No temporary file. Only successful name/Running-or-Stopped/generation records would have been emitted; errors were sanitized.

Actual child exit **-1**; enclosing execution exit **-1**. Returned sanitized records: `Operation=WSL list only, ExitCode=-1, StderrPresent=false`, then `Status=LIST_FAILED, RawOutputSuppressed=true`. Deadline did not expire. No distribution record was parsed or accepted. No raw failed stdout/error, process environment or command-line inventory was displayed. **Failure cause UNKNOWN**: this result does not establish sandbox denial, a missing installation, a stopped distribution or a broken PostgreSQL service.

No escalation, alternate context, retry, initialization, `--distribution`/`--exec`, Linux command or status utility followed. Since Running state could not be established, entering WSL could risk starting a stopped distribution and was excluded. Existing port/socket/cluster metadata was not freshly inspected; no connection probe or substitute client. The wrapper did not terminate any process or shut down WSL. The listing exited; earlier historical startup/UID-check child lifecycle uncertainties remain separate and unresolved.

## 2. Target/environment inventory and evidence hierarchy

| Fact | Evidence class / source | Current conclusion |
|---|---|---|
| PostgreSQL platform is WSL | Operator-confirmed in this milestone. | Confirmed intended platform; not a fresh process/service observation. |
| Ubuntu-24.04 registration/state | Historical [Step 06C:5](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_step06c_post_timeout_state.md:5): Stopped; [Step 08:5](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_step08_client_capability.md:5): Running listing before failed UID check. Fresh listing failed. | Current registration/state/generation UNVERIFIED. Different-time observations do not establish current state. |
| Cluster/port | [Step 05A:5](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_step05a_wsl_status.md:5), 2026-10-03: pg_lsclusters reported 16/main online, 55432. | HISTORICAL ONLY; no current version/cluster/port/status proof. |
| PostgreSQL patch version | [TASK023E:42](D:/CVFlow/docs/agent/task023e_postgresql_verification_report.md:42), 2026-10-01: 16.15. | HISTORICAL ONLY. Cluster major metadata alone would not verify patch version. |
| Test identity | Same TASK023E report: cvflow_test, cvflow_test_user, Windows 127.0.0.1:55432. | HISTORICAL ONLY; not Development target evidence. |
| Relay | TASK023E:19–22: WSL Python listener 0.0.0.0:55433 plus Windows wslrelay at 127.0.0.1:55432/55433; Windows Python alternative not started. | Historical topology only. No relay restored, listener inspected or reachability inferred. |
| Local socket/client | [Step 07:14](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_step07_session_readiness.md:14): operator observed socket `/var/run/postgresql/.s.PGSQL.55432`, permissions 777, numeric owner/group; `/usr/bin/psql`; Linux UID 1000. | OPERATOR-OBSERVED historical metadata; no current socket existence/provenance/client/runtime/ordinary username acceptance. Socket permissions do not establish authentication. |
| Authentication | [2026-10-02 remediation:5](D:/CVFlow/docs/agent/task023f3_auth_remediation_execution_report.md:5): SCRAM rolled back after fixture credential failed TCP/socket authentication; general socket and IPv4-loopback trust restored. | Historical security exposure, not a fresh HBA observation. Trust success would not prove password correctness; no trust/peer/password probe permitted here. |
| Development target | Application source selects DefaultConnection; no non-secret current deployment record establishes effective target. | Database/schema/host/port/login/effective-role/search_path/TLS/transport UNKNOWN. Never substitute cvflow_test by default. |

User confirmation of WSL platform narrows the platform question only. A Running distribution/online cluster/listener would still not prove the API uses that target. No PostgreSQL connectivity PASS is claimed.

## 3. Configuration separation, without secrets

Fresh [Program.cs:15](D:/CVFlow/src/CVFlow.Api/Program.cs:15) uses WebApplication.CreateBuilder(args); at 23 it reads `ConnectionStrings:DefaultConnection`. [Infrastructure DI:13](D:/CVFlow/src/CVFlow.Infrastructure/DependencyInjection.cs:13) accepts that string, builds NpgsqlDataSource and configures EF UseNpgsql. It does not independently select the historical test database.

Relevant input names: base and environment-specific appsettings; configured Development user-secrets provider; `ConnectionStrings__DefaultConnection`; host environment selection via DOTNET_ENVIRONMENT/ASPNETCORE_ENVIRONMENT; command-line provider. Standard application provider precedence to account for is command line → environment → Development user secrets → environment JSON → base JSON, with host fallback. This is framework-default/source reasoning, **not an inspected effective provider/value list**. No bootstrap environment conflict was used to choose an environment.

Secret-bearing appsettings/launchSettings values, API project user-secret identifier, secret stores, runtime arguments and environment-variable values were left unread. No user-secrets command or config dump. No explicit application schema/search_path mapping found: jobs table remains unqualified. Actual environment/profile/content-root/winning provider require operator confirmation.

Fresh test-source [TestConnectionHelper.cs:42](D:/CVFlow/tests/CVFlow.Infrastructure.Tests/Persistence/TestConnectionHelper.cs:42) selects CVFLOW_TEST_PASSWORD then PGPASSWORD by null-coalescing; independent endpoint names CVFLOW_TEST_HOST/PORT/DATABASE/USERNAME have source defaults 127.0.0.1/**5432**/cvflow_test/cvflow_test_user. Existing wrappers pin 55432 as documented in [Step 02:31](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_step02_reconciliation.md:31). No actual variable/credential value was read and no test/wrapper was invoked. The helper default is a source discrepancy, not an exercised fallback; any future inspection must use the explicitly approved port, never 5432 fallback. These test selections do not populate DefaultConnection automatically in inspected bootstrap code.

## 4. Existing physical evidence review

| Record / date | Target and principal | Method / relevant evidence | Schema-gate sufficiency |
|---|---|---|---|
| TASK023E verification, 2026-10-01 | Historical cvflow_test/cvflow_test_user; localhost relay, 55432. Schema not established in identity summary. | Reported identity query, PostgreSQL version/extensions and 461 suite passes. | Not current Development identity or jobs.id/created_by catalog evidence. Tests omitted mapped creator. Results not rerun. |
| Authentication execution, 2026-10-02 | Historical test cluster; peer-admin/test-role contexts. | HBA/authentication probes and rollback report. No relevant Job column acceptance. | Historical authentication evidence only; not schema proof or current approved auth path. |
| Step 05A, 2026-10-03 | Ubuntu cluster 16/main, port 55432. No database principal. | OS status utility only; online. | No SQL identity/column/search_path/privilege proof. |
| Step 07/08, 2026-10-04 | Proposed cvflow_test; schema/roles unresolved. | Static session plan and failed non-connecting capability prerequisite; operator socket/client observations. | No Q0–Q5 session executed. |
| Step 09 through 09I, 2026-10-04 | Explicit-input inspector; authentication gate closed. | Source preparation/correction and 09I successful compilation. | No inspection result; no deployed schema evidence. |
| SQL verify_schema/db_info files | No verified execution context. | Source query drafts, not results. | Insufficient; no execution inferred from a script's existence. |

Potential root diagnostic/environment files were identified by filenames only and were not opened because their secret-safety/provenance is unestablished. No claim that they contain a usable current schema result. No current adequate Development catalog evidence was found in the reviewed sanitized reports.

## 5. Eleven required Development facts

| Required fact | Status | Missing evidence |
|---|---|---|
| Exact database target | UNKNOWN | Operator's intended effective Development database/endpoint. |
| Cluster and port | UNKNOWN | Current intended route/instance, not just historical 16/main/55432. |
| Effective schema/search_path | UNKNOWN | Intended application resolution and inspection session context separately. |
| Actual jobs relation | UNKNOWN | Schema-qualified relation identity/OID/kind. |
| id UUID and primary key | UNKNOWN | Physical column type/non-null/single-column PK. |
| created_by UUID | UNKNOWN | Actual existing column/type, not DDL source. |
| creator nullability | UNKNOWN | Physical nullable behavior compatible with legacy policy. |
| Default/generated behavior | UNKNOWN | Safe catalog observations plus review of unexamined expression semantics. |
| Triggers/inheritance | UNKNOWN | Relevant insert/update behavior and inheritance coverage; disabled supplement cannot verify absence. |
| Inspection principal visibility | UNKNOWN | Approved login/effective role and metadata visibility for exact target. |
| Application privileges | UNKNOWN | Named application principal; catalog SELECT/INSERT/UPDATE/CONNECT/USAGE evidence and limits. |

No item is marked INCOMPATIBLE solely because it is unknown. Canonical design/source intent is documented in the other reports.

## 6. Inspector checkpoint — actual prerequisites only

**NO NEW STATIC BLOCKER IDENTIFIED; RUNTIME UNVERIFIED.** All six current inspector source/project hashes match Step 09I. Existing DLL is 84,480 bytes, SHA-256 `699837596C26B71B20780B9077E04843E7A4E8715FDB98056D248087449A39B6`, matching 09I. No rebuild, binary load or runtime execution. Compilation evidence is retained, not rerun.

Current [CatalogInspector:32](D:/CVFlow/tools/CVFlow.SchemaInspector/CatalogInspector.cs:32) requires Linux/effective UID **1000**; Windows build does not establish an approved Linux runtime/username. [TargetSettings:9](D:/CVFlow/tools/CVFlow.SchemaInspector/TargetSettings.cs:9) fixes socket `/var/run/postgresql`, port 55432, major 16; names must be explicit, and postgres role substitution is rejected. This is a historical-local-route tool, not a generic Development client. If confirmed Development uses another route/UID/major or identifiers outside its accepted syntax, stop for a separately scoped plan; never force its target to cvflow_test.

AuthenticationGate remains unconditionally closed **before connection construction/opening**, so runtime remains blocked by an intentionally unresolved approved-authentication prerequisite. Q0–Q5 are fixed catalog/identity/privilege SELECTs with positional binding; Q5Role $1 is role, Q5Privileges $1 schema/$2 role. No application-table row read or secret/verifier selection. No arbitrary SQL input. Controls remain repeatable-read transaction, read-only before Q0, 5s connection/command/statement bounds, 1s locks, 30s idle transaction, 50s work/60s overall observation, bounded output, exact task ownership, terminal cleanup-failure refusal and separate rollback acknowledgment/cleanup uncertainty.

Q1-I remains false in CatalogSql:7 and independently refused by the query path; inheritance remains UNVERIFIED. Q3 records safe default/function metadata, not complete expression behavior; Q5 catalog privileges are not successful runtime writes/authorization. Neither these limitations nor compilation are new defects. Do not reopen the resolved build guard or claim a full physical-schema PASS from eventual partial observations.

## 7. Minimum confirmation and future approval boundary

First request **one non-secret operator target declaration**: actual API environment/profile/content root and winning DefaultConnection provider; intended database/host-or-socket/port/cluster; exact jobs schema and application unqualified resolution/search_path; application login/effective role; explicit whether this is the historical test instance or a separate Development target. No connection string or password.

Before any later execution also confirm inspection login/effective role/evaluated application role, ordinary approved OS identity, available transport without service startup, approved existing client/native binding/dependencies, authentication handoff, TLS expectations (or explicitly local Unix socket), and exact permitted metadata queries. No superuser/SET ROLE/identity substitution. Existing trust exposure must be acknowledged without treating trust success as password verification; authentication remediation is separately scoped.

Future **proposal only**: named exact target → bounded open using separately approved mechanism → begin repeatable-read/read-only and set local limits → Q0 identity/safeguards first → stop on mismatch → Q1–Q5 with approved bindings → rollback/disconnect under observed cleanup policy. Q1-I disabled unless separately approved; unresolved default/inheritance/application search_path semantics remain explicit. On cleanup uncertainty stop later provider calls, record uncertainty, no blind repeated disposal/backend kill. Missing/incompatible object means stop, not migration/reset. No SQL was generated or executed here.

No execution request is made before the target declaration. Approval for connection/SQL is separate from authentication/source changes, WSL/service/relay availability, schema repair, database-writing regression and Phase 01B implementation. No substitute SQL client, privilege changes or automatic repair. **PHYSICAL SCHEMA EVIDENCE INSUFFICIENT — Case C.**

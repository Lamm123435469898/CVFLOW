# CVFlow — autonomous execution M14–M16 result

Date: 2026-10-05 (Asia/Bangkok). Workspace: `D:\CVFlow`.

**STATUS D — AUTHENTICATION BLOCKED.**

## 1. Executive summary

The newly authorized Stage A was attempted, rather than deferred for routine approval. Lightweight infrastructure invariants were freshly confirmed. Ordinary-user HBA readability remained unavailable; the explicitly permitted `sudo -n` read failed with `sudo: a password is required` (exit 1). No password was requested, supplied or sought. No alternate identity, privileged shell or authentication bypass was attempted.

The master prompt explicitly requires Stage A BLOCKED and skipping database execution in this circumstance unless another already-approved execution context can perform the same read. No such context was established. Stages B–E therefore did not execute. Development configuration and Batch 1 require accepted physical schema and did not execute either. No application modification or affected build/test work could be completed independently without crossing those gates.

Successful OS observations are retained; they are not catalog/database acceptance. Exactly one final report was created, with no intermediate planning reports or persisted helper scripts.

## 2. Authentication resolution and execution evidence

Two narrowly scoped WSL execution operations ran with execution-tool permission outside the Windows sandbox. These tool permissions did not authorize broader Linux elevation. The only Linux elevation attempt was the prompt's permitted `sudo -n` invocation for reading/sanitizing the exact HBA file; it failed before the file was read.

| Operation | Exit / fresh evidence |
|---|---|
| `C:\Windows\System32\wsl.exe --list --verbose` | 0; default-marked Ubuntu-24.04, Running, WSL generation 2. |
| Ubuntu-24.04 default-user metadata and conditional HBA-read batch | 1 overall; identity/cluster/socket checks succeeded; final non-interactive sudo read refused. |

The second operation used `/bin/sh -c` as the ordinary default user, without `-u` identity substitution. It first required `/usr/bin/id -u` equals 1000, then obtained only whoami, UID/GID, pg_lsclusters metadata and expected socket stat. The fresh outputs were:

```text
ordinary identity: lam / UID 1000 / GID 1000
cluster: 16 main 55432 online postgres
data-directory metadata: /var/lib/postgresql/16/main
log-path metadata: /var/log/postgresql/postgresql-16-main.log
socket: socket mode=777 uid=105 gid=109
HBA_READ_CONTEXT: SUDO_NONINTERACTIVE_READ
sudo: a password is required
```

Neither data-directory contents nor logs were read. The socket path was `/var/run/postgresql/.s.PGSQL.55432`; only its type/permission metadata was observed.

HBA target: `/etc/postgresql/16/main/pg_hba.conf`. Ordinary `test -r` failed. The fallback was only `sudo -n /usr/bin/awk` against this exact file, with a fixed classifier restricted to ordered local socket rules, exact IPv4/IPv6 loopback rules and include-directive metadata. The awk program would output only line order, TYPE/DATABASE/USER/ADDRESS/METHOD; no HBA options, passwords or verifiers. Since sudo refused, this classifier read no HBA contents and returned no rule evidence. No included file was accessed.

**Applicable current HBA method: UNKNOWN. Proposed catalog transport: Unix socket. Inspection database identity: NOT ESTABLISHED.** Linux user lam is an OS observation, not an authenticated PostgreSQL principal. Historical peer/trust observations do not establish current rule order or permission to impersonate postgres. No authentication was attempted and no password correctness claim is made.

The ordinary shell is not a root shell. No sudo -i, su, runuser, root-user override, permission edit, interactive credential prompt, repeated retry, service start/restart or alternative client was used. No already-approved alternate context was identified; historical privileged execution records are not fresh authorization to substitute that identity.

## 3. Catalog identity

Stage B: **BLOCKED / NOT ATTEMPTED** because Stage A did not establish safe authentication.

| Required fact | Result |
|---|---|
| Inspection database | Preferred cvflow_test, not connected |
| current_database/current_user/session_user | UNKNOWN |
| Server version/server_version_num | UNKNOWN from SQL; OS cluster major 16 confirmed |
| Effective search_path/transaction_read_only | UNKNOWN |
| Catalog transaction/rollback | No connection or transaction opened; no rollback required |

No psql session, Npgsql connection, SchemaInspector execution, SET ROLE or SET SESSION AUTHORIZATION occurred. The previously observed client 16.15 remains prior Milestone 13 evidence, not a newly queried server patch version.

## 4. Database and role inventory

| Target / capability | Result |
|---|---|
| cvflow_test | Operator-remembered and historically verified; current catalog existence/owner UNKNOWN. Preserved, no access. |
| cvflow_dev | Selected future Development target; physical existence/owner UNKNOWN. Not created by this execution. |
| postgres / template1 | Current existence, owner, connection/template flags UNKNOWN. Neither selected as a fallback nor connected. |
| Inspection/creation principals | NOT ESTABLISHED |
| Relevant role flags / CREATEDB / superuser | UNKNOWN; no role catalog queries |
| Development application principal | Not selected or fabricated |

Q0–Q6 were not run. No pg_authid/password-verifier query or application table read occurred. Unknown database existence is not an ABSENT verdict; none of the creation gates can be inferred from historical memory or OS cluster ownership.

## 5. cvflow_dev creation

Stage C: **BLOCKED / NOT EXECUTED**. Authentication, PostgreSQL identity, exact-name nonexistence, confirmed postgres maintenance database and authorized existing creation capability were not established. No CREATE DATABASE command was issued.

Owner/template/encoding: not assigned. Proposed template0/UTF8 choices were not executed or verified. No role/grant action, database adoption, DROP or uncertain creation outcome exists to reconcile. No physical database was modified.

## 6. Canonical initialization

Stage D: **SKIPPED / NOT RUN** because no database was created/accepted as the intended empty target.

Initialization authority remains the unchanged `D:\CVFlow\docs\source-of-truth\DDL.sql`. Existing pgcrypto/vector artifact evidence remains from Milestone 13; database installation and CREATE EXTENSION authority are UNKNOWN. No extension or table was created. No SQL transaction or COMMIT was attempted, so there is no initialization transaction outcome to infer or retry.

Relevant existing DDL/Architecture sections and Milestone 12 initialization gates were consulted; no broad re-audit or migration generation occurred. Canonical SQL and prior reports are unchanged.

## 7. Physical schema verification

Stage E: **NOT VERIFIED**. `PHYSICAL_SCHEMA_ACCEPTED` is not established; it must not be treated as true.

All physical facts remain UNKNOWN: the 17-table inventory, pgcrypto/vector installations, jobs.id UUID PK, jobs.created_by nullable UUID/default/generated/trigger behavior, users.id UUID, creator index, Job child FKs, and relevant PK/FK/unique/check/index definitions. Canonical design is not deployed evidence. No application-row read, probe insert or persistence test occurred.

## 8. Development configuration

Stage F: **BLOCKED / UNCHANGED** by the physical-acceptance gate. No user-secret read/write, environment-value inspection, appsettings/launchSettings change or secret-bearing connection-string preparation occurred. No setting points Development to cvflow_test. No runtime fallback or new configuration mechanism was introduced.

A later accepted schema still requires an established approved Development principal/authentication path and private secret handoff if credentials are needed. The master prompt permits partial non-secret preparation, but not bypassing Stage F's physical-schema precondition. No API or worker was started.

## 9. Creator-only Batch 1

Stage G: **NOT STARTED**. Existing Phase 00/01B readiness and fixed policy were retained. The authorized conditional source scope remains exactly POST `/api/jobs`, GET/PUT `/api/jobs/{id:guid}`, PATCH `/api/jobs/{id:guid}/status`.

No physical ownership-column acceptance was available. Therefore nullable creator mapping, trusted attribution, production metadata reader, authorizer DI, early service guards, update preservation and generic missing/foreign 404 normalization were not implemented. No source/test file was changed. Existing policy primitives do not prove endpoint enforcement.

A read-only `git status --short` attempt returned exit 1 with “not a git repository.” No Git operation altered files. Since no source edits were made, no merge or unexplained working-tree changes were overwritten. No repository repair was attempted.

## 10. Offline verification

Stage H: **NOT RUN**. Build commands: none. Restore commands: none. Test commands: none. Actual tests executed: 0; executed PASS 0 / FAIL 0. Unexecuted cases are not counted as passes. No affected source was changed, and Batch 1 acceptance could not begin through its physical-schema gate.

No solution-wide suites, wrappers, Testcontainers, DB fixtures or external-provider tests ran. Historical pass/build counts were not rerun or claimed as fresh evidence.

## 11. Explicitly unimplemented scope

The remaining twelve recruiter routes are NOT CERTIFIED. No authorization rollout for Analyze JD, requirements, screening, CV upload, review/Copilot, decisions or interview actions was undertaken. Relational/database-writing tests, frontend, closed-beta preparation and deployment did not execute. No worker/token/HMAC/n8n boundary was modified.

## 12. Security invariants and files

| Invariant | Actual count |
|---|---|
| Database connections / SQL executions | 0 / 0 |
| cvflow_test mutations / application-row reads during catalog work | 0 / 0 |
| cvflow_dev creations / database drops | 0 / 0 |
| Role mutations / GRANT-REVOKE / HBA mutations | 0 / 0 / 0 |
| Secrets read / disclosed | 0 / 0 |
| Successful Linux elevation | 0; one authorized sudo -n read attempt refused |
| WSL/PostgreSQL starts, stops or restarts | 0 |
| Application/configuration/test source changes | 0 |
| Builds / tests | 0 / 0 |
| New reports | Exactly 1: this file |

Only `D:\CVFlow\docs\agent\cvflow_autonomous_execution_m14_m16_result.md` was created. No intermediate reports, persistent temporary scripts, configuration changes, package installation, reset helpers, live-provider calls or automatic repair occurred.

AGENT LEARNINGS APPLIED: LEARN-001 — successful OS observations and report completion are separate from blocked database/implementation acceptance; LEARN-006 — historical counts/static schema intent are not relational verification. No learning registry changes or new learning candidates.

## 13. Remaining blocker

The exact HBA file is unreadable to lam and its authorized non-interactive sudo read is unavailable without a password. Authentication cannot be safely classified within the established execution context. No approved alternative read context is established. All later database/physical-schema-dependent stages are blocked by that single prerequisite, rather than by a discovered database defect.

The authorization granted by the master prompt remains recorded; no new general planning approval is needed for its already-authorized stages. Execution must nevertheless stop at its explicit credential/elevation/authentication preconditions.

## 14. Exact next engineering action

**Operator supplies the ordered, sanitized applicable local HBA TYPE/DATABASE/USER/METHOD metadata from an already-authorized context capable of reading `/etc/postgresql/16/main/pg_hba.conf`.** Do not send passwords or full secret-bearing configuration, change permissions or grant broad sudo access. With that safe evidence, resume the existing Stage B catalog-identity gate under the master prompt's constraints; do not create another general environment audit.

STOP after this report. No database/bootstrap/source execution continues automatically.

# RESUME EXECUTION — PASSWORDLESS CATALOG PROBE

Date: 2026-10-05 (Asia/Bangkok). This section appends fresh resume evidence; the preceding blocked execution remains intact as history. The resume explicitly removed HBA-file readability as a prerequisite for one constrained passwordless probe. No HBA read or sudo was retried.

**Current result: CATALOG VERIFIED — CREATION PRINCIPAL REQUIRED.**

## R1. Probe preconditions and execution

Fresh Windows listing: Ubuntu-24.04, default-marked, Running, WSL generation 2; command exit 0. The Linux batch required UID 1000, verified pg_lsclusters reported 16/main online at 55432, required the existing socket `/var/run/postgresql/.s.PGSQL.55432`, and checked executable availability of `/usr/bin/psql` and `/usr/bin/timeout`. All gates passed. No distribution/service startup or repair occurred.

Exactly one PostgreSQL connection attempt followed, using the distribution's ordinary default user and this explicit target:

| Parameter | Value |
|---|---|
| Client | /usr/bin/psql |
| Socket directory | /var/run/postgresql |
| Port | 55432 |
| Database | cvflow_test |
| PostgreSQL login | cvflow_test_user |

The client ran through `/usr/bin/env -i` with only fixed safe settings, removing inherited PGPASSWORD and all other inherited libpq configuration. PGPASSFILE and PGSERVICEFILE were explicitly `/dev/null`; no former values were inspected. psql used `-X` (no startup rc), `-w` (never prompt), explicit host/port/database/user, `ON_ERROR_STOP=1`, and unaligned tuple-only output. No real password file, service file, shell history, secret store or environment dump was read.

PGCONNECT_TIMEOUT was 5 seconds. Fixed PGOPTIONS set default_transaction_read_only=on, statement_timeout=5000, lock_timeout=1000 and idle_in_transaction_session_timeout=30000 before SQL. A standard timeout imposed a 60-second child deadline; it did not fire. The full batch completed normally in approximately 4.68 seconds, exit 0. No temporary script or SQL file was created; fixed SQL was supplied via stdin.

## R2. Authentication result

**PASSWORDLESS LOCAL AUTHENTICATION PATH CONFIRMED.**

**Authentication mechanism: UNCLASSIFIED FROM HBA.** Success does not distinguish trust, peer or another passwordless mechanism and does not validate any password or demonstrate role isolation.

libpq emitted only the warning that password file `/dev/null` is not a plain file. This confirms the explicitly disabled target was unsuitable for credential loading; it is not an authentication failure or a reason to retry. No credential-bearing file was supplied/read, no password was requested and no secret was disclosed.

## R3. Session identity and safeguards

The session executed BEGIN READ ONLY, then Q0 before any catalog inventory. A psql conditional guard required exact database/current user/session user, transaction_read_only=on and server major 16; mismatch would skip every inventory query, rollback and disconnect. The actual values passed:

| Identity fact | Actual result |
|---|---|
| current_database | cvflow_test |
| current_user | cvflow_test_user |
| session_user | cvflow_test_user |
| server_version | 16.15 (Ubuntu 16.15-1.pgdg24.04+2) |
| server_version_num | 160015 |
| search_path | "$user", public |
| transaction_read_only | on |

The local endpoint/cluster checks and session identity matched the intended target. No cluster system identifier was queried; that stronger identity fact remains uncollected. No SET ROLE or SET SESSION AUTHORIZATION occurred. The server's effective search_path is inspection-session evidence, not Development configuration or proof of schema resolution in a nonexistent cvflow_dev.

## R4. Exact database inventory and cvflow_dev status

Q1 queried pg_database only for cvflow_test, cvflow_dev, postgres and template1:

| Database | Owner | Connections allowed | Template |
|---|---|---|---|
| cvflow_test | cvflow_test_user | true | false |
| postgres | postgres | true | false |
| template1 | postgres | true | true |
| cvflow_dev | ABSENT | Not applicable | Not applicable |

The dedicated exact-name existence query returned **CVFLOW_DEV_ABSENT**. This is fresh catalog evidence at the time of inspection, not a promise against later concurrent creation. No unrelated database inventory or application rows were read. No connection to postgres or cvflow_dev was made.

## R5. Relevant role capability

Q2 queried only the specified inspection identities and owners of the exact-name Q1 databases, deduplicated by the role query. Output contained:

| Role | LOGIN | CREATEDB | CREATEROLE | Superuser | INHERIT |
|---|---|---|---|---|---|
| cvflow_test_user | true | **false** | false | false | true |
| postgres | true | true | true | true | true |

Only these capability columns were selected from pg_roles. No rolpassword or pg_authid query was made. Metadata about postgres does not authorize a login attempt or impersonation. No membership/alternate privilege assumption was used to override the resume's explicit rolcreatedb gate.

## R6. Public schema

Q3, scoped only to the connected database's public namespace, returned owner **pg_database_owner**, inspection-role USAGE=true and CREATE=true. These privileges apply to cvflow_test metadata; they do not supply CREATEDB or authorize schema writes to the test database. No schema was created/altered, no object was queried for application data, and no grant was changed.

## R7. Extension inventory

Q4 selected only pgcrypto and vector from pg_available_extensions/pg_extension:

| Extension | Available | Available default version | Installed in cvflow_test | Installed version |
|---|---|---|---|---|
| pgcrypto | true | 1.3 | true | 1.3 |
| vector | true | 0.8.6 | true | 0.8.6 |

These are actual catalog facts, stronger than the earlier file-presence observations. They do not establish extension installation or CREATE EXTENSION authority in a future Development database. No CREATE EXTENSION, package operation or module installation occurred.

## R8. Cleanup and creation decision

After Q0–Q4 and the exact-name existence result, the read-only transaction executed ROLLBACK, printed the completion marker `READ_ONLY_SESSION_ROLLED_BACK`, and psql/batch exited 0. No timeout, failed rollback or uncertain creation outcome occurred.

The resume's **Path 2** applies: cvflow_dev ABSENT but cvflow_test_user.rolcreatedb=false. Therefore no CREATE DATABASE was attempted, no privilege was granted, and no alternate PostgreSQL identity or sudo was tried. The fact that postgres exists and has capability does not bypass the authorized identity boundary.

**Creation result: NOT CREATED BY THIS EXECUTION; fresh catalog status ABSENT.** No conditional maintenance session or creation reconciliation was needed. The authentication/catalog uncertainty has been resolved to the extent permitted; this is a useful successful bounded outcome, not another failed environment audit.

## R9. Canonical initialization and physical verification

Canonical DDL: NOT RUN. Physical schema: NOT VERIFIED. No Development database exists in the observed inventory, so there is no accepted empty target for initialization or 17-table/ownership metadata verification. PHYSICAL_SCHEMA_ACCEPTED remains false/unestablished. No historical migrations, probe inserts or persistence tests ran. Canonical DDL is unchanged.

## R10. Development configuration and Batch 1

Development configuration remains BLOCKED/UNCHANGED by physical acceptance. No user-secret, connection-string or environment-value access/change occurred; cvflow_test was not selected as a Development target.

Creator-only Batch 1: NOT STARTED. Source implementation is explicitly gated by PHYSICAL_SCHEMA_ACCEPTED=true, which this resume did not establish. The four-route scope, approved policy, public token/worker/webhook boundaries and pending other twelve routes remain unchanged.

## R11. Offline verification

Builds/restores/tests: NOT RUN; actual executed test counts PASS 0 / FAIL 0. No source change required build verification. Database-writing tests and reset fixtures were not executed. No runtime/relational acceptance was inferred from catalog results or historical counts.

## R12. Security invariants — resume actual counts

| Operation | Count |
|---|---|
| Passwordless authentication connection attempts | 1 |
| Completed PostgreSQL read-only catalog sessions | 1 |
| cvflow_test writes / application rows read | 0 / 0 |
| cvflow_dev creations / DROP DATABASE | 0 / 0 |
| HBA reads / HBA changes | 0 / 0 |
| Role changes / GRANT-REVOKE | 0 / 0 |
| Password prompts / credential-bearing password files read | 0 / 0 |
| Secrets read/disclosed | 0 / 0 |
| Sudo attempts / alternate PostgreSQL login attempts | 0 / 0 |
| WSL/service starts, stops or restarts | 0 |
| Source/configuration changes / builds / tests | 0 / 0 / 0 |
| New reports | 0; only this existing report appended |

The `/dev/null` metadata warning is recorded transparently; no actual password-file contents were read. SQL ran only for transaction/read-only control, identity and the specified system-catalog facts, followed by rollback. No application records, credentials/verifiers, live services or external providers were accessed.

LEARN-001 keeps catalog success distinct from unexecuted bootstrap/Batch 1 acceptance. LEARN-006 keeps actual PostgreSQL catalog evidence distinct from offline tests and future persistence proof. No learning registries changed.

## R13. Exactly one next action

**Operator performs the minimal controlled creation of cvflow_dev through an existing, legitimately authenticated CREATEDB-capable principal, with fresh exact-name nonexistence verification.** Do not grant CREATEDB to cvflow_test_user or impersonate postgres through the passwordless path. The target creation statement remains `CREATE DATABASE cvflow_dev WITH TEMPLATE template0 ENCODING 'UTF8';`; it was not executed here.

The operator must retain creation/owner/target evidence for a subsequent expressly authorized initialization of that newly created database; the current resume forbids adopting a pre-existing target. No new environment audit is recommended. STOP after appending and reporting; no other PostgreSQL identity, creation, DDL or Batch 1 action follows automatically.

# M17 — PRIVILEGED DEVELOPMENT BOOTSTRAP AND BATCH 1

Date: 2026-10-05 (Asia/Bangkok). **STATUS D — PRIVILEGED CREATION BLOCKED.** Earlier blocked and successful catalog evidence above is preserved. This status supersedes earlier execution readiness only for the current M17 attempt; it does not invalidate the prior catalog results.

## M17.1 Administrative identity verification and preflight

The M17 attachment explicitly authorized the existing WSL OS user postgres for narrowly bounded administrative bootstrap, without sudo/root. Before invoking that identity, the permitted lightweight distribution-state preflight ran:

```powershell
& 'C:\Windows\System32\wsl.exe' --list --verbose
```

Execution-tool permission outside the sandbox was granted. Actual command exit: **0**. Fresh record: default-marked **Ubuntu-24.04 — Stopped — WSL generation 2**. Command completed in approximately 4.60 seconds.

This fails M17 section 4's requirement Ubuntu-24.04=Running. That section requires stopping database execution without infrastructure repair. Entering the distribution with --user postgres could implicitly start it, so **no distribution entry or administrative identity probe was attempted**. No psql, password, HBA read, sudo or alternate identity attempt occurred. Administrative PostgreSQL identity: BLOCKED / NOT VERIFIED in M17.

The stopped distribution is a fresh change from the accepted Running baseline. No reason for the change was inferred; no service/cluster/socket inspection, startup, restart or debugging followed. Prior 16/main online/55432/socket/server16.15 facts remain earlier execution evidence, not fresh M17 observations.

## M17.2 cvflow_dev creation

**NOT EXECUTED.** Current nonexistence was not rechecked because database execution was stopped before connection. The prior catalog session found cvflow_dev absent; current existence remains unverified. No CREATE DATABASE, replay, reconciliation, adoption or DROP occurred. Owner/template/encoding were not assigned by M17.

## M17.3 Canonical initialization

**NOT RUN.** The unchanged source remains `D:\CVFlow\docs\source-of-truth\DDL.sql`. No WSL-visible canonical file execution or copy occurred. No schema, extension, historical migration or transaction was executed. No partial initialization or uncertain DDL outcome was introduced.

## M17.4 Physical verification

**NOT VERIFIED.** No cvflow_dev catalog session occurred. Extension installation, 17-table inventory, users.id, jobs.id, nullable UUID jobs.created_by, default/generated/trigger behavior and relevant constraints/indexes remain unverified for Development. Historical pgcrypto1.3/vector0.8.6 installations were in cvflow_test; they are not Development installations.

## M17.5 Physical acceptance verdict

PHYSICAL_SCHEMA_ACCEPTED is **not true**. No physical incompatibility was discovered; the prerequisite evidence was unavailable. Bootstrap/source acceptance cannot be inferred from canonical design or prior test-database catalog results.

## M17.6 Development runtime principal/configuration

Runtime principal: **PENDING**. Configuration: **BLOCKED / UNCHANGED**. No dedicated application principal was provisioned or assumed. No API settings were changed to use postgres, cvflow_test_user or cvflow_test. No secret or connection-string value was accessed. No API/worker was launched.

## M17.7 Batch 1 source changes

**NOT STARTED; files changed: none.** Physical acceptance gates source implementation. No creator mapping/attribution, reader, DI, service guard, repository adjustment, DTO or controller change occurred.

An independent read-only source inspection already queued alongside the preflight completed: JobRepository/JobsController source, construction-site search and project filenames. This neither builds nor runs application/test code. It produced no acceptance claim or source modification.

The Git check explicitly used `git -C D:\CVFlow status --short` with workdir D:\CVFlow. It returned “not a git repository.” This attempt did use the requested workspace root; the cause is unresolved, and no repository absence beyond that observation is inferred. No Git repair or modifying operation occurred. Operator files were not overwritten.

## M17.8 Batch 1 behavior matrix

| Planned operation | M17 implementation/acceptance |
|---|---|
| POST /api/jobs — trusted creator / invalid401 / unsupported403 / no denied persistence | NOT IMPLEMENTED OR TESTED |
| GET /api/jobs/{id:guid} — owner/Admin allow, foreign/missing equal404, legacy NULL policy | NOT IMPLEMENTED OR TESTED |
| PUT /api/jobs/{id:guid} — early authorization and creator preservation | NOT IMPLEMENTED OR TESTED |
| PATCH /api/jobs/{id:guid}/status — guard before write/no-op success, creator preservation | NOT IMPLEMENTED OR TESTED |

These rows describe the authorized future scope, not new verified behavior. Existing authorization primitives remain unchanged.

## M17.9 Build result

**NOT RUN.** No build/restore/compiler command was issued. There was no source change requiring compilation. A project filename search is not project evaluation or executable invocation.

## M17.10 Focused offline tests

**NOT RUN.** Commands: none. Executed PASS 0 / FAIL 0; no unexecuted test marked PASS. No relational test, Testcontainer, integration fixture, reset helper or live provider ran. Existing historical counts were not reused as current acceptance.

## M17.11 Explicitly pending scope

Administrative probe, fresh nonexistence check, database creation, canonical initialization, physical acceptance, dedicated Development application principal/private configuration, Batch 1 and offline acceptance remain pending. The other twelve recruiter routes remain NOT CERTIFIED. Database-writing tests, frontend and deployment remain out of scope. No trust boundary or ownership policy was redesigned.

## M17.12 Security invariant counts — this attempt

| Operation | Count |
|---|---|
| PostgreSQL connections / SQL executions | 0 / 0 |
| cvflow_test writes / application-row reads / schema modifications | 0 / 0 / 0 |
| Database creations / drops | 0 / 0 |
| Role creations / alterations / GRANT-REVOKE | 0 / 0 / 0 |
| HBA / postgresql.conf changes | 0 / 0 |
| Password reads / prompts / secrets disclosed | 0 / 0 / 0 |
| Integration DB resets / DB-writing tests | 0 / 0 |
| WSL/service startup, shutdown or restart | 0 |
| Development API executions as postgres | 0 |
| Source/configuration changes / builds / tests | 0 / 0 / 0 |
| New reports | 0; this existing report appended only |

LEARN-001: preflight/report completion is separated from blocked implementation acceptance. LEARN-006: no historical count or static source observation is presented as PostgreSQL/test acceptance. No learning registry changes.

## M17.13 Exact next engineering action

**Explicitly authorize starting the existing Ubuntu-24.04 distribution.** M17 authorizes administrative database bootstrap, but requires Running infrastructure and forbids repair/startup when preflight drifts. No PostgreSQL service startup or restart is included in this next action; after separately authorized WSL startup, resume M17's existing lightweight gates and stop if the cluster is unavailable. No further general environment audit is needed.

STOP after recording this prerequisite failure. No distribution entry, bootstrap or source implementation follows automatically.

# M17 RESUME — AUTHORIZED INFRASTRUCTURE START AND EXECUTION

Date: 2026-10-05 (Asia/Bangkok). **STATUS D — INFRASTRUCTURE/ADMIN BOOTSTRAP BLOCKED.** All preceding evidence is preserved. The new resume explicitly authorized one startup of the existing stopped Ubuntu-24.04 distribution; that action was attempted. Its command completion did not satisfy the required post-start Running state.

## S1. WSL startup and single status confirmation

The exact authorized sequence, using `C:\Windows\System32\wsl.exe` and execution-tool permission outside the Windows sandbox, was:

| Command arguments | Actual exit / observation |
|---|---|
| `--list --verbose` | 0; default-marked Ubuntu-24.04, Stopped, WSL generation 2. |
| `--distribution Ubuntu-24.04 --exec /bin/true` | 0; no stdout/stderr. Exactly one startup invocation. |
| `--list --verbose` | 0; single post-start confirmation again reports Ubuntu-24.04, Stopped, WSL generation 2. |

The minimal startup command was observed through the execution tool's existing session handle until it completed; no wrapper/helper file, background service or repeated startup was created. The status confirmation completed normally in approximately 3.53 seconds. No user/root override was used for startup.

The resume's section 2 requires Running/WSL2 after that single confirmation and explicitly requires STOP if it does not become Running. **Running was not established.** The Linux command's exit 0 does not prove a persistent Running state, and no cause for the final Stopped observation is inferred. The distribution may have run transiently; this was not independently observed. No claim of failed `/bin/true` execution is made.

## S2. PostgreSQL cluster status/start

**NOT CHECKED in this resume.** Entering Linux again after the failed Running gate could implicitly initialize the distribution a second time, contrary to the stop condition. Therefore pg_lsclusters, socket inspection and the conditional root-only pg_ctlcluster startup did not run.

PostgreSQL cluster starts: 0. PostgreSQL restarts/stops: 0. Root commands: 0. Prior 16/main online/55432 observations remain earlier evidence; current cluster/service/socket availability is UNVERIFIED. No configuration repair, reinstall, alternate cluster/port or relay action was attempted.

## S3. Administrative identity and fresh target check

Administrative postgres identity: **BLOCKED / NOT PROBED**. No WSL --user postgres invocation, psql session, root database client, sudo, password prompt or secret access occurred.

Fresh cvflow_dev nonexistence: **NOT CHECKED**. The earlier catalog session found ABSENT, but this resume did not refresh that result after startup. Current physical existence is unverified. No connection to postgres, cvflow_test or cvflow_dev occurred.

## S4. Creation and canonical initialization

CREATE DATABASE: **NOT RUN**. cvflow_dev was not created by this resume; owner/template/encoding remain unassigned/unknown for current physical state. No creation error or uncertain SQL outcome requires reconciliation. No database was adopted, dropped, reset or recreated.

Canonical DDL: **NOT RUN**. `D:\CVFlow\docs\source-of-truth\DDL.sql` remains unchanged. No file transfer, migration execution, extension/table creation or SQL transaction occurred.

## S5. Physical verification and acceptance

Extensions in Development: NOT VERIFIED. Canonical tables: NOT VERIFIED (no 17/17 acceptance). jobs.created_by and other ownership columns: NOT VERIFIED. Relevant constraints/indexes: NOT VERIFIED. Prior pgcrypto1.3/vector0.8.6 catalog observations apply to cvflow_test only.

**PHYSICAL_SCHEMA_ACCEPTED is not true.** No incompatible schema was discovered; evidence is unavailable because the startup-state gate stopped execution. No application data, catalog SQL or persistence probes were read/executed in this resume.

## S6. Development principal, source and behavior acceptance

Development application principal: **PENDING**. Development configuration: **BLOCKED / UNCHANGED**. No postgres/test-role runtime identity or test database fallback was configured.

Batch 1: **NOT STARTED**; changed source/test files: none. The four Job routes remain conditional on physical acceptance. Trusted attribution, early Get/Put/Patch authorization, owner preservation, generic missing/foreign404, NULL-owner policy, invalid401/unsupported403, production metadata reader and DI were not implemented or tested. Existing policy and worker/public-token/webhook boundaries remain unchanged.

## S7. Build/tests and pending scope

Build/restore commands: none; result NOT RUN. Focused offline test commands: none; executed PASS 0 / FAIL 0. Database-writing tests/reset fixtures: 0. No historical count is presented as fresh acceptance.

Pending: persistent Running WSL state, conditional existing-cluster availability/start, postgres identity verification, fresh nonexistence check, controlled database creation, canonical initialization, physical acceptance, Batch 1/offline acceptance, and later dedicated application principal/private Development configuration. The other twelve routes remain NOT CERTIFIED; no Batch 2, frontend, live provider or deployment action occurred.

## S8. Security invariant counts — this resume

| Operation | Actual count / result |
|---|---|
| WSL startup invocations | **1**, command exit0; post-start state Stopped |
| Post-start WSL status confirmations | **1** |
| Persistent Running state established | NO |
| PostgreSQL cluster starts / restarts / stops | 0 / 0 / 0 |
| Database connections / SQL executions | 0 / 0 |
| cvflow_test writes / application rows read / schema changes | 0 / 0 / 0 |
| Database creations / drops | 0 / 0 |
| Role creations / alterations / GRANT-REVOKE | 0 / 0 / 0 |
| HBA / postgresql.conf changes | 0 / 0 |
| Password prompts / password files read / secrets disclosed | 0 / 0 / 0 |
| Database-writing tests / integration resets | 0 / 0 |
| API executions as postgres | 0 |
| Source/configuration changes / builds / tests | 0 / 0 / 0 |
| New reports/helper files | 0; only this existing report appended |

LEARN-001 separates successful startup-command completion from the failed state-acceptance gate. LEARN-006 prevents historical/static evidence from substituting for unexecuted physical/test acceptance. No learning registry modification.

## S9. Exact next action

**Operator opens Ubuntu-24.04 in an ordinary-user terminal, leaves that session running, and confirms the distribution reports Running.** This targets the single observed infrastructure-state blocker; it does not claim a diagnosis or authorize automatic cluster repair. After persistent Running state is established, resume the already-defined lightweight cluster/admin/creation gates; no further general environment audit or planning chain is needed.

STOP after the required single post-start confirmation returned Stopped. No retry, root cluster-start, PostgreSQL connection or source implementation follows automatically.

# M17 RESUME V2 — ON-DEMAND WSL EXECUTION

Date: 2026-10-05 (Asia/Bangkok). **STATUS A — DEV DATABASE + BATCH 1 OFFLINE ACCEPTED.** This section records actual V2 execution and supersedes the earlier persistent-Running readiness gate. All earlier evidence remains intact.

## V2.1 On-demand operation and cluster

Used exactly **4 bounded on-demand WSL invocations**, all explicitly selecting Ubuntu-24.04 through `C:\Windows\System32\wsl.exe`. No listing/keepalive/persistent terminal gate was used. The ordinary-user `/usr/bin/pg_lsclusters` invocation exited 0 and reported **16/main, 55432, online, owner postgres**, data directory `/var/lib/postgresql/16/main`. No cluster start was necessary. Cluster starts/restarts/stops: **0/0/0**. No root or sudo command ran.

The following three invocations used the authorized existing OS user postgres for (1) administrative identity plus conditional database creation, (2) guarded canonical initialization, and (3) a new read-only physical-verification session. All exited 0. Ordinary tool observation yielded session handles during on-demand startup and resumed the same processes; no duplicate operation was launched. In-distribution PostgreSQL operations were bounded by timeout (60s creation/verification, 90s initialization), 5s connection timeout, statement deadlines (5s, or 10s for DDL), 1s lock timeout and 30s idle-in-transaction timeout. No timeout fired.

Each psql child used a clean `env -i`, explicit socket/port/user/database, `-X -w`, `ON_ERROR_STOP=1`, PGPASSFILE=/dev/null and PGSERVICEFILE=/dev/null. No inherited credential settings were read. libpq's `/dev/null is not a plain file` warning means the disabled credential-file target was rejected; no credential-bearing file was read. No password prompting occurred.

The verification invocation also emitted a WSL systemd user-session startup warning for postgres. The bounded command continued successfully, all database identity guards passed and rollback/disconnect completed. No journal/service inspection or repair followed. This warning did not prevent the authorized operation; no general systemd-health claim is made.

## V2.2 Administrative identity, fresh nonexistence and creation

The OS username/socket existence checks passed. PostgreSQL administrative session returned:

| Fact | Actual result |
|---|---|
| current_database | postgres |
| current_user / session_user | postgres / postgres |
| server_version / number | 16.15 (Ubuntu 16.15-1.pgdg24.04+2) / 160015 |
| postgres superuser / CREATEDB | true / true |

A psql conditional required those exact values before proceeding. Initial session defaults were read-only. An exact pg_database check immediately before creation returned **CVFLOW_DEV_ABSENT**. Only in that branch was the session default changed to permit the authorized creation, outside a transaction:

```sql
CREATE DATABASE cvflow_dev WITH TEMPLATE template0 ENCODING 'UTF8';
```

Actual outcome: **CREATE DATABASE**, exactly once. Immediate exact metadata confirmed **cvflow_dev, owner postgres, datallowconn=true, datistemplate=false, encoding UTF8**. No uncertainty/reconciliation retry, adoption, DROP, role/grant change or test database connection occurred. Exact HBA method remains unclassified; successful authorized OS/database identity is not a password-security assertion.

## V2.3 Canonical initialization

Windows source: `D:\CVFlow\docs\source-of-truth\DDL.sql`. WSL source: `/mnt/d/CVFlow/docs/source-of-truth/DDL.sql`. SHA-256 matched before execution:

```text
4215473a70c227ae1b21da9ee1f7919c1262f788c17f4752b27aa3364ac47a17
```

The Windows hash was rechecked unchanged after implementation/testing. No replacement or modified canonical SQL was created. No historical migrations were executed.

A separate explicit cvflow_dev/postgres session verified database, current/session user, server major16 and search_path=public. Catalog checks found **0** existing canonical application relations in public; the only existing extension was plpgsql1.0. Conditional target/clean-state guards preceded any DDL. The session then executed the unchanged file once with psql `\i`, no outer transaction. Actual output included its **BEGIN, two CREATE EXTENSION, seventeen CREATE TABLE, index creation, COMMIT**, followed by the successful completion marker. Exit0; **canonical DDL PASS**. No manual patch or replay.

## V2.4 New-session physical verification

A new cvflow_dev/postgres session used read-only startup defaults, BEGIN READ ONLY, bounded timeouts and an exact identity/read-only conditional gate before catalog exploration. It completed ROLLBACK and disconnected with exit0. No application rows or probe inserts were used.

| Acceptance requirement | Fresh catalog evidence |
|---|---|
| Identity | cvflow_dev; current_user=session_user=postgres; PostgreSQL16.15; transaction_read_only=on; search_path=public |
| pgcrypto installed | **1.3** in cvflow_dev |
| vector installed | **0.8.6** in cvflow_dev |
| Canonical tables | **17/17**, ordinary tables in public |
| users.id | UUID, non-null; canonical UUID default |
| jobs.id | UUID, non-null; PRIMARY KEY(id), canonical UUID default |
| jobs.created_by | **UUID, nullable**, no default, no identity/generated expression |
| jobs attribution triggers | **0 non-internal triggers** |
| Creator index | idx_jobs_created_by, btree(created_by) |
| Job parent FKs | job_requirements/resumes/screening_runs/candidate_decisions/interviews job_id → jobs(id), ON DELETE RESTRICT |
| Run/result relationship | candidate_screening_results.screening_run_id → screening_runs(id), CASCADE; unique(run,candidate) |
| Interview/slot relationship | interview_slots.interview_id → interviews(id), CASCADE |
| Vector index | HNSW embedding vector_cosine_ops, m16/ef_construction64 |

Verified table inventory: users, jobs, job_requirements, candidates, resumes, resume_embeddings, screening_runs, candidate_screening_results, match_evidence, candidate_requirement_evaluations, candidate_decisions, interviews, interview_slots, ai_processing_jobs, interview_outbox, processed_webhook_events, audit_logs.

Catalog definitions reviewed for these tables contained **68 validated constraints: 17 primary keys, 18 foreign keys, 7 unique constraints and 26 checks**, plus **47 indexes** including backing indexes. Observed definitions matched relevant canonical relationships, deletion rules, status/score/version checks, idempotency uniqueness and queue indexes. No creator-to-user FK or new ownership rule was added.

**PHYSICAL_SCHEMA_ACCEPTED = TRUE** for the requested bootstrap/creator contract. This does not establish relational behavior of the changed application or final application-principal privileges; no database-writing tests were authorized.

## V2.5 Development principal/configuration

**DEVELOPMENT APPLICATION PRINCIPAL = PENDING. DEVELOPMENT CONFIGURATION = PARTIAL (unchanged).** Database/schema ownership by postgres is bootstrap-only. The API was not configured or executed as postgres or cvflow_test_user; no runtime connection setting or user secret was read/written. A dedicated least-privileged application identity and private Development connection remain the next scope. This did not block authorized offline implementation.

## V2.6 Batch 1 implementation and exact changed files

Physical acceptance passed before application edits. Each edited target was read first; no Git investigation, initialization or destructive command occurred. Production changes:

| File | Actual change |
|---|---|
| `D:\CVFlow\src\CVFlow.Domain\Entities\Job.cs` | Nullable init-only CreatedBy; legacy NULL representable; no transfer method or DTO owner field. |
| `D:\CVFlow\src\CVFlow.Infrastructure\Persistence\Configurations\JobConfiguration.cs` | Maps created_by nullable UUID; Save-before/Ignore-after behavior permits initial attribution and excludes creator from later EF updates. Existing timestamp mapping left unchanged. |
| `D:\CVFlow\src\CVFlow.Application\Jobs\JobService.cs` | Mandatory real authorizer dependency, trusted Recruiter/Admin creation attribution, guards before protected Get/Update/Status reads and mutations; vanished-after-metadata also throws the same typed not-found failure. |
| `D:\CVFlow\src\CVFlow.Infrastructure\Persistence\Queries\JobAccessMetadataReader.cs` (new) | AsNoTracking filtered scalar JobId/CreatedBy and run/interview parent JobId projections; missing row distinct from NULL owner, no user/candidate/CV join. |
| `D:\CVFlow\src\CVFlow.Infrastructure\DependencyInjection.cs` | Scoped real metadata reader and existing JobAccessAuthorizer registrations; trusted ICurrentUser boundary retained. |

No repository or controller production edit was necessary: EF's after-save behavior handles the existing full Update; all missing/foreign paths now raise the existing typed exception handled by the registered fixed-response filter, including a resource disappearing after metadata. The public DTOs and service return signatures remain compatible. Only the four specified routes gained service enforcement; parent helper implementation does not itself secure other routes.

Test changes:

- New `D:\CVFlow\tests\CVFlow.Application.Tests\Auth\JobOperationsAuthorizationTests.cs`: real authorizer, strict repository/metadata mocks, call-order assertions and fictional identities.
- New `D:\CVFlow\tests\CVFlow.Api.Tests\Auth\JobBatch1OfflineTests.cs`: direct controller/filter components, real production reader with scoped InMemory context, production Npgsql model metadata without connection, and real DI resolution without host startup.
- `D:\CVFlow\tests\CVFlow.Api.Tests\Controllers\JobsControllerTests.cs`: existing positive fixtures now carry the test actor's creator; test-only metadata reader prevents new production reader from reaching PostgreSQL. Compiled, not executed in this selection.
- `D:\CVFlow\tests\CVFlow.Api.Tests\Controllers\JobsControllerRequirementTests.cs`: mechanical mandatory-constructor fixture update only; no requirement-route security change. Compiled, not executed in this selection.

Total implementation/test source files changed: **9** (5 production, 4 tests). Existing cumulative report appended; ordinary authorized build bin/obj outputs regenerated. No project/package/configuration file or canonical document was changed.

## V2.7 Behavior acceptance matrix

| Behavior | Executed offline evidence |
|---|---|
| POST stamps trusted Recruiter/Admin | Both roles verified; exact actor GUID saved; DTO JSON extra CreatedBy cannot spoof actor |
| Invalid actor401 / unsupported403 | Actual policy errors map through filter; zero metadata/repository calls after denial |
| GET owner/Admin/legacy/missing | Real authorizer matrix: owner allow, foreign/null Recruiter deny, Admin existing/null allow, missing Admin deny |
| PUT early guard/creator preservation | Strict call ordering metadata→full read→save; denied requests perform no read/mutation/save; owner retained for allowed cases |
| PATCH including unchanged status | Same guard order; foreign Draft→Draft request still denies; no protected read/save on denial |
| Foreign/missing/legacy public404 | Direct controllers plus actual exception filter produce equal status and exact generic JSON, no owner disclosure |
| Disappearance after metadata | Get/Put/Patch produce the same typed not-found failure, no update |
| Production metadata reader | Real reader distinguishes missing/NULL/owned; resolves authoritative run/interview parent; leaves no tracked entities |
| EF creator preservation | Production nullable UUID model and Save/Ignore behavior verified; synthetic detached full Update changes title but preserves original creator |
| DI | Resolves actual reader/authorizer and mandatory JobService dependencies without starting API or opening a connection |

These are offline component/model assertions, not a new JWT end-to-end or PostgreSQL persistence acceptance claim. Existing identity-adapter and error-filter tests also executed. Positive relational reader translation and write round-trips require separate authorized database-writing tests.

## V2.8 Build/test commands and actual results

Working directory D:\CVFlow. Existing SDK8.0.423 at `C:\Program Files\dotnet\dotnet.exe`. Used workspace-local CLI/temp paths and process-only telemetry/first-time/workload-notification opt-outs and disabled node reuse. No restore, dependency download, package update or tool installation was performed.

Commands executed (all common build flags: `-m:1 /nodeReuse:false -p:NuGetAudit=false -p:BuildInParallel=false`):

```text
dotnet build tests/CVFlow.Api.Tests/CVFlow.Api.Tests.csproj --no-restore -v:minimal [common flags]

dotnet test tests/CVFlow.Api.Tests/CVFlow.Api.Tests.csproj --no-build --no-restore
  --filter "FullyQualifiedName~CVFlow.Api.Tests.Auth.JobBatch1OfflineTests|FullyQualifiedName~CVFlow.Api.Tests.Auth.HttpContextCurrentUserTests|FullyQualifiedName~CVFlow.Api.Tests.Auth.RecruitmentAccessExceptionFilterTests"
  --logger "console;verbosity=minimal" [common flags]

dotnet test tests/CVFlow.Api.Tests/CVFlow.Api.Tests.csproj --no-restore
  --filter "FullyQualifiedName~CVFlow.Api.Tests.Auth.JobBatch1OfflineTests|FullyQualifiedName~CVFlow.Api.Tests.Auth.HttpContextCurrentUserTests|FullyQualifiedName~CVFlow.Api.Tests.Auth.RecruitmentAccessExceptionFilterTests"
  --logger "console;verbosity=minimal" [common flags]

dotnet test tests/CVFlow.Application.Tests/CVFlow.Application.Tests.csproj --no-restore
  --filter "FullyQualifiedName~CVFlow.Application.Tests.Auth.JobOperationsAuthorizationTests|FullyQualifiedName~CVFlow.Application.Tests.Auth.JobAccessAuthorizerTests"
  --logger "console;verbosity=minimal" [common flags]
```

Process settings: DOTNET_CLI_HOME=D:\CVFlow\.dotnet; TEMP/TMP=D:\CVFlow\.tmp; DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1; DOTNET_CLI_TELEMETRY_OPTOUT=1; DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=true; MSBUILDDISABLENODEREUSE=1. No credential environment values were inspected.

| Execution | Exit | Actual outcome |
|---|---|---|
| Initial API test-project build (also Domain/Application/Infrastructure/API) | 0 | PASS; zero errors, one cached NU1900 warning |
| Initial API selected tests | 1 | 30 PASS, 5 FAIL, 0 skipped |
| API rebuild and selected tests after one fixture repair | 0 | **35 PASS, 0 FAIL, 0 skipped** |
| Application build and selected tests | 0 | **85 PASS, 0 FAIL, 0 skipped** |

Initial five failures were synthetic fixture setup failures: EF InMemory cannot map the full model's PostgreSQL Candidate.Education JSON type. The test-only context was scoped to Job/ScreeningRun/Interview, retaining the real production JobConfiguration and real reader. No production fix or security-assertion removal was made to force acceptance. All previously failing cases passed after this one repair cycle (within maximum3).

**Final selected total: 120 PASS / 0 FAIL / 0 skipped**, including 47 newly added test cases and 73 existing primitive/adapter/filter cases. Earlier failed executions are recorded separately, not hidden or added to the final total. Affected builds PASS. Existing controller-host fixtures were not executed; selected component tests do not instantiate Program/WebApplicationFactory, load application secrets, start hosted services or connect PostgreSQL. InMemory synthetic writes are not PostgreSQL writes.

NU1900 was confirmed present in the existing Infrastructure project.assets.json logs and replayed under no-restore/NuGetAudit=false; no restore/feed repair was attempted. No packet-level no-network claim is made. The approved offline command selection and inspected dependency boundaries establish the test scope.

## V2.9 Security counts and limits

| Operation | V2 actual count |
|---|---|
| WSL on-demand invocations | **4**; no persistent-state gate/keepalive |
| Explicit PostgreSQL cluster starts / restarts / stops | **0 / 0 / 0** |
| PostgreSQL sessions | **3**, all OS/DB postgres for bounded administrative bootstrap/verification |
| cvflow_dev creations / canonical-file executions | **1 / 1**, both successful |
| cvflow_test connections / writes / application-row reads / schema changes | **0 / 0 / 0 / 0** |
| Application-row reads in PostgreSQL | **0** |
| Database drops / role creations / role alterations / GRANT-REVOKE | **0 / 0 / 0 / 0** |
| HBA / postgresql.conf changes | **0 / 0** |
| Password prompts / credential files read / secrets disclosed | **0 / 0 / 0** |
| Database-writing tests / integration resets | **0 / 0** |
| API executions as postgres / API host executions | **0 / 0** |
| Root / sudo invocations | **0 / 0** |

No migrations/EnsureCreated, private settings, relay/network configuration, providers, frontend or deployment changes occurred. Database/schema ownership by postgres is not permission for runtime use. Existing authentication exposure is not resolved by this bootstrap. No real candidate data was accessed. Current checks do not prove absence of every timing side channel, out-of-band administrative owner changes or relational persistence defects.

## V2.10 Pending scope and exact next action

Remaining twelve recruiter routes are **NOT CERTIFIED**. Database-writing integration tests, dedicated Development runtime privileges/authentication, private connection configuration, Batch2/3, frontend and deployment remain pending. No work beyond Batch1 offline acceptance was started.

**Next action: PROVISION DEDICATED CVFLOW_DEV APPLICATION PRINCIPAL AND PRIVATE DEVELOPMENT CONNECTION.** This requires a separately scoped authorization for the currently forbidden role/grant/credential/configuration operations; do not reuse postgres or cvflow_test_user. Creator-only Phase01B Batch2 follows that work, not this execution.

AGENT LEARNINGS APPLIED: LEARN-001 separates bootstrap, compilation, offline acceptance and unexecuted relational/runtime work; LEARN-006 requires actual assertions/execution, with fresh catalog evidence and exact test counts. NEW LEARNING CANDIDATE: PostgreSQL-specific JSON mappings must not be assumed compatible with EF InMemory; scope synthetic fixtures while preserving production mappings/assertions relevant to the test. Learning registry unchanged.

STOP — STATUS A reached; report appended without erasing prior history. No Batch2, runtime-principal provisioning or further database/test operation follows automatically.

# M18 — DEDICATED DEVELOPMENT APPLICATION PRINCIPAL

Date: 2026-10-05. **STATUS C — AUTHENTICATION POLICY REQUIRES MANUAL REVIEW.**

## M18.1 Baseline and scope

Accepted historical handoff: M17 RESUME V2 STATUS A; cvflow_dev owned by postgres, canonical physical schema accepted (17 tables, jobs.created_by UUID NULL, pgcrypto 1.3, vector 0.8.6), Batch1 implemented, final focused offline tests 120 PASS / 0 FAIL. These schema and test results were not rerun in M18. Runtime principal/configuration remained pending. No Batch2 work occurred.

Fresh M18 preconditions confirmed the existing cluster and administrative database identity. Provisioning stopped before password generation, role creation, grants, private configuration or HBA edits because the actual Windows-to-WSL source path could not be established confidently. This is the section9 stop boundary, not a request to broaden HBA access.

## M18.2 Executed checks and results

| Check | Actual result |
|---|---|
| Existing WSL command: C:\Windows\System32\wsl.exe --distribution Ubuntu-24.04 --exec /usr/bin/pg_lsclusters | Exit0; 16/main, port55432, online, owner postgres |
| Windows .NET TcpClient.ConnectAsync('localhost',55432), five-second observation deadline; socket disposed | Shell exit0; CONNECTED in sandbox execution context. No PostgreSQL startup/authentication message or SQL was sent |
| Bounded administrative psql invocation described below | Exit0; one cvflow_dev read-only transaction, ROLLBACK acknowledged by successful ON_ERROR_STOP execution |
| Second five-second localhost TCP observation in approved outside-sandbox execution context, intended to precede WSL socket metadata inspection | Shell exit1; connection actively refused. No endpoint metadata obtained. The Wait exception aborted before the WSL/ss command; that command DID NOT EXECUTE |
| Narrow Windows Get-NetTCPConnection listener metadata check for55432 | No rows returned under SilentlyContinue; cannot distinguish inaccessible metadata from absence. Not evidence of definitive listener absence |

The successful TCP observation is not proof of PostgreSQL identity, a stable relay, SCRAM, correct credentials or connectivity in the eventual operator/API context. The later refusal is not proof of its cause. WSL lifecycle, execution-context differences and forwarding availability were not diagnosed. No persistent Running-state prerequisite or keepalive was introduced; on-demand WSL remains the accepted model.

Administrative command used WSL Ubuntu-24.04 OS user postgres, an OS identity check, /usr/bin/timeout25s and /usr/bin/env -i with PATH/LANG and non-secret connection safeguards. Client: /usr/bin/psql -X -w -h /var/run/postgresql -p55432 -U postgres -d cvflow_dev -v ON_ERROR_STOP=1 -A -t -q. Session default_transaction_read_only=on, statement_timeout=5000, lock_timeout=1000, idle_in_transaction_session_timeout=15000; explicit BEGIN READ ONLY / ROLLBACK. PGPASSFILE and PGSERVICEFILE pointed to /dev/null to prevent credential/service-file use. psql warned that /dev/null is not a plain password file; it did not prompt or read a credential file.

Fresh identity:
- current_database=cvflow_dev.
- current_user=postgres; session_user=postgres.
- server_version_num=160015 (major16).
- current role rolsuper=true.
- Exact pg_roles existence check for cvflow_dev_app: **ABSENT**. No password/verifier columns queried.

## M18.3 Sanitized authentication metadata

Fresh settings: listen_addresses=*, port=55432, password_encryption=scram-sha-256, ssl=on. Settings unchanged. ssl=on does not prove that a given connection uses or validates TLS.

Applicable parsed HBA rows returned in rule order:

| Rule / line | Type | Database | User | Address / mask | Method | Parse error |
|---|---|---|---|---|---|---|
| 1 / 1 | local | all | postgres | n/a | peer | none |
| 2 / 2 | local | all | all | n/a | trust | none |
| 3 / 3 | host | all | all | 127.0.0.1 / 255.255.255.255 | trust | none |

Read only matching database/user rows plus any error rows from pg_hba_file_rules; no HBA file dump or options disclosure. No error row returned. This view describes parsed on-disk policy, not independent proof of loaded policy or the actual Windows connection's matched rule. No reload was performed to eliminate that uncertainty.

A runtime path arriving at PostgreSQL as127.0.0.1 would match the displayed broad TCP trust rule unless separately hardened. SCRAM password storage alone would not fix this. The actual observed Windows-to-WSL source was not established: do not infer it from the historical relay or hardcode a guessed CIDR. No HBA edit is justified yet.

Separate unresolved exposure: local all all trust would permit Unix-socket role impersonation even after TCP-only remediation. M18 did not resolve this exposure or claim whole-host identity isolation. Any follow-up must explicitly address how that residual exposure affects acceptance and the authorized rule scope.

## M18.4 Provisioning and permission status

cvflow_dev_app was absent at the read-only check and was not created. LOGIN/SUPERUSER/CREATEDB/CREATEROLE/REPLICATION/BYPASSRLS for that role are **NOT APPLICABLE / NOT VERIFIED**, not fabricated false attributes. Membership, ownership and effective privileges are unverified for the uncreated principal.

| Requested permission | Outcome |
|---|---|
| cvflow_dev CONNECT | NOT RUN |
| public USAGE | NOT RUN |
| public CREATE denial | NOT VERIFIED |
| All17 tables SELECT/INSERT/UPDATE/DELETE | NOT RUN; 0/17 runtime-role matrices accepted |
| TRUNCATE/REFERENCES/TRIGGER denial | NOT VERIFIED |
| No excess ownership/memberships | NOT VERIFIED for runtime principal |
| Sequence discovery/grants | NOT RUN / none granted |
| Required gen_random_uuid/vector function/type permissions | NOT RUN / none granted |
| Default privileges | Unchanged; future controlled schema evolution must explicitly manage required grants |

No application rows were read or written. Historical canonical table acceptance does not prove new-role permissions.

## M18.5 Private configuration and runtime acceptance

Inspected src/CVFlow.Api/CVFlow.Api.csproj: net8.0, no UserSecretsId. Left unchanged because the prerequisite gate stopped provisioning.

- ConnectionStrings:DefaultConnection private-key presence: **NOT INSPECTED / NOT CONFIGURED**. No existing secret values accessed; no connection string generated.
- Private Development configuration: **BLOCKED**.
- Password generation:0.
- Wrong-password Npgsql probe: **NOT RUN**.
- Correct-password Windows Npgsql probe: **NOT RUN**.
- Runtime identity: **NOT VERIFIED**.
- Database-writing permission probe: **NOT REQUIRED / NOT RUN**.
- Build: **NOT REQUIRED / NOT RUN**, no project/source changes.
- Fresh automated tests: **0 executed**; historical120 PASS not recast as M18 results.

## M18.6 Actual operation counts and files

| Operation | M18 count |
|---|---|
| Executed WSL invocations | 2: cluster-status; socket administrator metadata |
| Windows TCP connection attempts | 2: one connected, one refused |
| PostgreSQL administrative sessions / runtime Npgsql sessions | 1 / 0 |
| cvflow_test connections / writes / schema changes | 0 / 0 / 0 |
| Database creations / drops / ownership transfers | 0 / 0 / 0 |
| Roles created / altered / memberships granted | 0 / 0 / 0 |
| GRANT operations / elevated-role grants / schema CREATE grants | 0 / 0 / 0 |
| Table ownership transfers / default-privilege mutations | 0 / 0 |
| HBA edits / PostgreSQL reloads / restarts / explicit starts | 0 / 0 / 0 / 0 |
| Passwords generated / prompts / passwords printed / verifiers read | 0 / 0 / 0 / 0 |
| Secret-bearing connection strings printed / repository secrets | 0 / 0 |
| API host starts / hosted-worker starts / external provider calls | 0 / 0 / 0 |
| Builds / tests / application-row writes | 0 / 0 / 0 |
| Batch2 source changes | 0 |

Only this cumulative report was appended. No application, project, configuration, relay, firewall, portproxy or security-policy file changed. No role-ready or security-acceptance-success claim is made.

## M18.7 Exact next action and approval boundary

**Next action: AUTHORIZE BOUNDED SAME-CONTEXT WINDOWS-TO-WSL PATH RECONCILIATION FOR M18.**

Establish the intended operator/API Windows context and correlate a bounded localhost:55432 connection with its actual PostgreSQL-side source during an on-demand WSL observation, without requiring persistent WSL, keeping services alive or guessing a source CIDR. Determine whether existing transport suffices before proposing any repair. Explicitly resolve the residual Unix-socket trust acceptance boundary. This next task does not implicitly authorize relay recovery, firewall/portproxy changes, broad HBA changes or Batch2. M18 remains stopped; recheck identity, role absence and current policy before any later provisioning.

AGENT LEARNINGS APPLIED: LEARN-001 — historical implementation/build/test acceptance is separate from fresh runtime acceptance; no PASS inferred from TCP reachability or metadata alone. No learning-registry edits or new speculative learning.

STOP — STATUS C. No password, role, grant, HBA/configuration change or further runtime action follows automatically.


# M18 RESUME — ROLE-SPECIFIC SCRAM HARDENING

Execution completed 2026-10-06 (Asia/Bangkok); request dated 2026-10-05. **STATUS B — SECURE RUNTIME ROLE READY — WINDOWS TRANSPORT PENDING.**

## R18.1 Accepted baseline, precheck and bounds

Preserved all prior report history. M17 canonical schema/Batch1/120-test acceptance remains historical evidence, not rerun here. This resume executed only the newly authorized role-specific authentication hardening, runtime identity/grants, private Development configuration and bounded authentication probes. No Batch2 or application persistence tests.

Fresh bounded on-demand Ubuntu-24.04 status: PostgreSQL16/main, port55432, online, owner postgres. No explicit start/restart. Initial administrative read-only psql session used OS postgres, database cvflow_dev, Unix socket /var/run/postgresql, port55432, -X -w, ON_ERROR_STOP, clean environment, five-second connection/statement deadlines. Verified database=cvflow_dev, current_user=session_user=postgres, server_version_num=160015, rolsuper=true, cvflow_dev_app absent. HBA pre-state matched the accepted three-rule policy with no parse errors or existing dedicated rule.

WSL emitted a systemd user-session warning on initial inspection, but the actual cluster/status and SQL operations succeeded. No systemd repair or persistent-WSL gate/keepalive was introduced.

LEARN-001 applied: distinguish configured policy, actual local authentication, Windows runtime acceptance, build and historical tests.

## R18.2 HBA edit and reload

Actual server-reported HBA path: /etc/postgresql/16/main/pg_hba.conf. One bounded Python administrative operation rechecked identity, exact role absence and that path. It opened the existing regular file without following a symlink, verified its owner was the executing postgres user, obtained an exclusive advisory lock, required the exact three expected active rules, and inserted this block before the broad local trust rule:

~~~text
# CVFlow Development application identity
local   cvflow_dev   cvflow_dev_app                       scram-sha-256
host    cvflow_dev   cvflow_dev_app   127.0.0.1/32        scram-sha-256
~~~

Original bytes outside the insertion were retained; no template replacement, unrelated rule movement or trust-rule deletion. The same file was updated in place and flushed. A validation-failure branch could restore only this edit if the bytes still matched; it was not needed.

Parsed order before reload and from a new administrative connection afterward:

| Order | Type | Database | Role | Address | Method |
|---|---|---|---|---|---|
| 1 | local | all | postgres | n/a | peer |
| 2 | local | cvflow_dev | cvflow_dev_app | n/a | scram-sha-256 |
| 3 | host | cvflow_dev | cvflow_dev_app | 127.0.0.1/32 | scram-sha-256 |
| 4 | local | all | all | n/a | trust |
| 5 | host | all | all | 127.0.0.1/32 | trust |

Exact parsed-array comparison included database/user arrays, type, address, netmask, method and null error fields. Both validations PASS. SELECT pg_reload_conf() called exactly once, returned true. Restarts0. Subsequent local negative/positive authentication supplied runtime evidence beyond parsed-file inspection.

No IPv6, NAT, LAN or universal CIDR was added. Broader trust exposure for other database/role pairs remains unchanged; this is not cluster-wide authentication remediation. The new local rule protects only the specified cvflow_dev/cvflow_dev_app pair.

## R18.3 Secret handoff, initial stop and bounded continuation

Approved outside-sandbox execution verified the exact ADMIN SID S-1-5-21-1092538559-2466953273-3291896789-1002, PowerShell7.6.5 at C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe. Existing Handoff.psm1 identity/logging-policy gate passed; it was not modified and no B2/B3/B4/B5 provisioning entry point was run.

Added a non-secret UserSecretsId to the API project: 6ac649d3-7403-497e-b5fb-3ee44f95bb31. Generated exactly one 32-byte cryptographically random password, encoded as64hex characters, in memory. Its single persistent copy is inside the connection-string value in the authorized private User Secrets store, not in this report or repository.

To avoid orphaning a role's credential if later operations failed, the final private store was written before submitting CREATE ROLE. No temporary plaintext file was used. New store directory DACL is protected and grants ADMIN and SYSTEM FullControl; owner ADMIN; observed owner/DACL verified before the write. Existing ancestor reparse checks performed. The initial run refused any pre-existing store. The continuation reused only this execution's newly created key, rechecked the directory's private ACL, rejected store/file reparse points, and verified the exact target and credential format without printing values. No unrelated secret store was read.

First tool run stopped at ADMIN_AND_POLICY before role creation or grants. Its outer exit status was1; the original coarse failure category did not establish the cause. A separate read-only recheck confirmed correct identity, role still absent and unchanged hardened HBA. An isolated copy of only the administrator/HBA precheck passed with synthetic input, without secret access or mutation. The transient failure's underlying cause remains UNKNOWN, not claimed repaired.

One bounded continuation was then made with the same stored credential, not a regenerated password. It added finer failure-stage reporting and an explicit pg_lsclusters online check while retaining mandatory role-absence, identity, policy and logging checks. No unknown existing role was adopted. Successful continuation acknowledged the single role/grant transaction and completed local acceptance. Its outer exit1 was due to the later Windows negative-probe classification, not rollback of the committed role.

Handoff boundary: generated secret stayed out of command arguments/source/report. It crossed Windows→WSL through redirected stdin, then administrator SQL stdin and short-lived local psql process environments for authorized password probes. Child outputs were captured, checked for the password before release and limited to expected generated evidence lines; raw error streams were not replayed. No password/verifier was queried or printed. Managed strings/process environments/private User Secrets are not zero-exposure storage: privileged process inspection, memory/paging and local-user compromise are residual risks. Byte buffers were cleared where practical; immutable string zeroization is not guaranteed.

Before credential-bearing SQL, inspected session logging: log_statement=none, log_duration=off, log_min_duration_statement=-1, log_min_duration_sample=-1, log_transaction_sample_rate=0; preload-library settings empty; no enabled event triggers. Role creation used transaction-local log_min_error_statement=panic and password_encryption=scram-sha-256. No persistent logging configuration/policy was changed.

## R18.4 Role creation and effective privileges

One acknowledged transaction created cvflow_dev_app and issued exactly three GRANT statements:
- CONNECT on cvflow_dev.
- USAGE on public.
- SELECT, INSERT, UPDATE, DELETE on the explicit17 canonical public tables, not ALL TABLES or unrelated extension/system objects.

No role alteration, memberships, ownership transfers, default privileges, sequence grants or function/type grants.

Fresh effective catalog results:

| Attribute / capability | Result |
|---|---|
| LOGIN | true |
| SUPERUSER / CREATEDB / CREATEROLE / REPLICATION / BYPASSRLS | all false |
| Role memberships | 0 |
| Owns any database / schema / relation | false / false / false |
| cvflow_dev CONNECT / CREATE | true / false |
| public USAGE / CREATE | true / false |

| Canonical table | SELECT | INSERT | UPDATE | DELETE | TRUNCATE | REFERENCES | TRIGGER |
|---|---|---|---|---|---|---|---|
| users | true | true | true | true | false | false | false |
| jobs | true | true | true | true | false | false | false |
| job_requirements | true | true | true | true | false | false | false |
| candidates | true | true | true | true | false | false | false |
| resumes | true | true | true | true | false | false | false |
| resume_embeddings | true | true | true | true | false | false | false |
| screening_runs | true | true | true | true | false | false | false |
| candidate_screening_results | true | true | true | true | false | false | false |
| match_evidence | true | true | true | true | false | false | false |
| candidate_requirement_evaluations | true | true | true | true | false | false | false |
| candidate_decisions | true | true | true | true | false | false | false |
| interviews | true | true | true | true | false | false | false |
| interview_slots | true | true | true | true | false | false | false |
| ai_processing_jobs | true | true | true | true | false | false | false |
| interview_outbox | true | true | true | true | false | false | false |
| processed_webhook_events | true | true | true | true | false | false | false |
| audit_logs | true | true | true | true | false | false | false |

17/17 accepted; grants were independently checked with has_table_privilege rather than inferred from command success. No forbidden elevated flags, ownership or memberships. Existing PUBLIC privileges were not broadly revoked; this does not assert absence of every cluster-wide PUBLIC capability such as temporary-object privileges.

Canonical public ordinary-table inventory matched exactly before grants. Public sequences observed:0; grants0. In the successful local runtime-role session, gen_random_uuid() returned a non-null scalar and vector construction/distance evaluated correctly under existing privileges. No additional function/type privilege or extension change was needed. No application row was read or written. Future schema changes must manage grants through their controlled administrative process.

## R18.5 Local SCRAM acceptance

Both local probes used database cvflow_dev / role cvflow_dev_app / socket /var/run/postgresql / port55432, with noninteractive psql -X -w, bounded subprocesses and no credential file.

1. Deliberately wrong ephemeral password: nonzero client exit with the expected password-authentication-failed category. **EXPECTED FAILURE**; no fallback to peer/trust.
2. Correct generated credential: **PASS**. Read-only transaction verified current_database=cvflow_dev, current_user=session_user=cvflow_dev_app, server major16, UUID/vector scalar checks; ROLLBACK and clean client exit.

Together with the exact SCRAM rule and transaction-local SCRAM password creation, these establish local password enforcement for the protected pair. They do not establish Windows transport or application persistence behavior.

## R18.6 Private Development configuration

Project: D:\CVFlow\src\CVFlow.Api\CVFlow.Api.csproj.

Private location: C:\Users\ADMIN\AppData\Roaming\Microsoft\UserSecrets\6ac649d3-7403-497e-b5fb-3ee44f95bb31\secrets.json.

Key: ConnectionStrings:DefaultConnection. Value: **REDACTED**.

Non-secret intended target: Host=localhost; Port55432; Database=cvflow_dev; Username=cvflow_dev_app. Five-second connection/command timeouts; pooling disabled for these bounded acceptance connections. Key resolution through installed Microsoft.Extensions.Configuration.UserSecrets AddUserSecrets, using the same project ID, succeeded twice, including continuation from the private store. No user-secrets list or unrelated settings/secrets enumeration.

**PRIVATE USER SECRETS = READY.** This verifies the normal User Secrets provider for the intended ADMIN profile. The full API configuration stack was not instantiated; environment/command-line overrides and full-host effective configuration are not certified. No API/worker was started. TLS/server-certificate validation was not independently accepted; no Windows authenticated session was established.

## R18.7 Windows evidence and classification

All Windows attempts used actual ADMIN, Npgsql, localhost55432, cvflow_dev, cvflow_dev_app and an intentionally wrong non-secret password, with pooling disabled and connection timeout5s. No correct private credential was sent on the Windows path.

| Attempt | Result |
|---|---|
| Provisioning tool's initial Windows negative probe | Caught PostgreSQL exception classified DATABASE_REJECTION, not accepted as28P01. Original SQLSTATE was not retained. Correct-secret and configuration-backed connection probes stopped |
| First narrow follow-up, wrong password only | TRANSPORT_OR_CLIENT_FAILURE; no PostgreSQL error/address was captured; insufficient to distinguish the exact cause |
| Final follow-up with the same dependency set and sanitized exception-chain evidence | MethodInvocationException → NpgsqlException → SocketException, SocketErrorCode=ConnectionRefused |

**WINDOWS LOCALHOST TRANSPORT NOT STABLE.** Current directly observed failure is ConnectionRefused. Earlier unclassified database rejection remains a separate unresolved observation; do not assert that transport refusal explains every attempt, that the endpoint was the same PostgreSQL cluster, or that IPv6/NAT is the cause. No client source CIDR was established or added.

- Windows wrong-password acceptance: **NOT ACCEPTED; latest CONNECTION REFUSED**.
- Windows correct-password probe: **NOT RUN**.
- Npgsql User Secrets connection probe: **NOT RUN** (provider/key resolution succeeded; authenticated connection did not execute).
- Wrong password success: **never observed**.
- Windows runtime identity: **NOT VERIFIED**.
- Role-specific IPv4 loopback SCRAM: **CONFIGURED**, not Windows-authentication-verified.

StatusB is supported by verified secure local role/privileges/private configuration and current Windows refusal. It does not silently convert the initial database rejection into expected password failure. No broad networking investigation, firewall/portproxy/relay recovery, HBA broadening or trust fallback was attempted.

## R18.8 Source/tool/build evidence

Files changed/created:
1. D:\CVFlow\src\CVFlow.Api\CVFlow.Api.csproj — added only the non-secret UserSecretsId.
2. D:\CVFlow\scratch\m18-resume-provision.ps1 — non-secret one-shot orchestration/verification tool; later scoped continuation of its own new private store and finer precheck diagnostics. **Do not rerun provisioning now that the role exists.** Mandatory role absence prevents adoption/alteration.
3. This cumulative report — appended only.

Outside repository: the authorized two-rule HBA insertion and single private User Secrets file/directory. Ordinary build bin/obj outputs regenerated. Handoff.psm1 and historical B2/B3/B4/B5 source/evidence unchanged.

PowerShell parser checks before each tool execution:2 PASS. Isolated synthetic administrator/HBA precheck:1 PASS; it is a read-only PostgreSQL-backed precheck, not an offline unit test. No application test suite executed.

Build command:
~~~text
C:\Program Files\dotnet\dotnet.exe build src/CVFlow.Api/CVFlow.Api.csproj --no-restore -v:minimal -m:1 /nodeReuse:false -p:NuGetAudit=false -p:BuildInParallel=false
~~~

Existing workspace-local DOTNET_CLI_HOME/TEMP/TMP, telemetry/first-time/workload notifications disabled for the build process, node reuse disabled. **Exit0, build succeeded, 0 errors, 1 NU1900 warning** about unavailable vulnerability-feed data. The same warning existed in the accepted prior build; no restore/feed repair/package update/install was performed. No packet-level no-network proof is claimed. API host never launched.

Fresh key acceptance outcomes: HBA parse/order before/after reload PASS; reload acknowledgement PASS; role/least-privilege matrix PASS; local negative PASS; local positive PASS; private key resolution PASS; build PASS; Windows authentication BLOCKED. These are named checks, not a fabricated aggregate test-suite pass count.

## R18.9 Actual security counts

| Operation | Resume actual |
|---|---|
| Passwords generated / runtime roles created | 1 / 1 |
| Role ALTER / memberships granted | 0 / 0 |
| GRANT statements | 3; database CONNECT, schema USAGE, explicit17-table CRUD |
| Database/schema/table ownership changes | 0 / 0 / 0 |
| SUPERUSER / CREATEDB / CREATEROLE / REPLICATION / BYPASSRLS grants | 0 / 0 / 0 / 0 / 0 |
| Schema CREATE / TRUNCATE / REFERENCES / TRIGGER grants | 0 / 0 / 0 / 0 |
| Sequence/function/type/default-privilege changes | 0 / 0 / 0 / 0 |
| HBA rules added / broad trust rules modified | 2 / 0 |
| HBA reloads / PostgreSQL restarts / explicit starts | 1 / 0 / 0 |
| Local wrong/correct password attempts | 1 / 1 |
| Windows wrong/correct password attempts | 3 / 0 |
| Npgsql User Secrets authenticated connection probes | 0 |
| Password prompts / printed passwords / stored verifiers read | 0 / 0 / 0 |
| Secret-bearing connection strings printed / repository secrets | 0 / 0 |
| cvflow_test connections / writes / schema changes | 0 / 0 / 0 |
| Database creations / drops / application-row reads or writes | 0 / 0 / 0 |
| API host / hosted-worker starts / external provider calls | 0 / 0 / 0 |
| Builds / application test suites | 1 / 0 |
| Batch2 changes | 0 |

Six WSL invocations executed: original precheck, HBA edit/validation/reload, first pre-mutation tool stop, read-only reconciliation, isolated synthetic-input precheck, successful provisioning/local acceptance continuation. No additional WSL lifecycle or relay command was used for the Windows diagnostics. Exact successfully opened sessions inside the first failed precheck were not instrumented, so no speculative aggregate session count is supplied.

## R18.10 Next action and stop

**WINDOWS↔WSL DEVELOPMENT TRANSPORT STABILIZATION.**

Preserve cvflow_dev_app, its current private credential, least-privilege grants and both SCRAM rules. Investigate the intermittent Windows endpoint/refusal and the earlier unclassified PostgreSQL rejection under separately scoped transport authorization. Reuse the private configuration without disclosure; do not reprovision the role, rotate its password, broaden HBA or fall back to postgres/cvflow_test_user/trust. Any proposed firewall/portproxy/relay or additional HBA change requires its own explicit authorization.

No Batch2 until separately approved after remaining Windows runtime acceptance. No changes to learning registry.

STOP — STATUS B. Secure local identity accepted; Windows Development runtime remains unverified.


# M19 — WINDOWS-WSL DEVELOPMENT TRANSPORT STABILIZATION

Date: 2026-10-06 (Asia/Bangkok). **STATUS B — TRANSPORT ROOT CAUSE IDENTIFIED — FIX NOT ACCEPTED.**

The observed active-window blocker is **HOSTNAME/ADDRESS-FAMILY ROUTING ISSUE**: localhost selected IPv6 ::1 and PostgreSQL rejected it with SQLSTATE28000, no matching HBA rule; explicit IPv4 127.0.0.1 reached password authentication and returned expected SQLSTATE28P01. This identifies the current localhost acceptance blocker, not the cause of every historical ConnectionRefused event. M19 section11 explicitly requires no mutation and STOP in this reconciliation branch; sections12–21 were not executed. No credential/configuration update or correct-secret probe.

## M19.1 Baseline and execution context

Preserved accepted M18 role, local SCRAM acceptance, grants, private configuration and build as historical handoff evidence. Did not execute m18-resume-provision.ps1 or reprovision anything. Applied LEARN-001: observed transport/authentication results are distinct from configuration, historical tests and full runtime identity acceptance.

All executable diagnostics ran in the approved ADMIN context, guarded by the fixed SID ending1002. Used existing PowerShell/.NET, Npgsql and configuration dependency assemblies; no compilation, install or API startup. Script was inline; no new tool/source file persisted.

Read-only WSL control results (all exit0):
- wsl.exe --version: WSL2.7.14.0, kernel6.18.33.2-2; Windows10.0.19045.3393.
- wsl.exe --status: default distribution Ubuntu-24.04, default generation2.
- Initial wsl.exe --list --verbose: Ubuntu-24.04 **Stopped**, generation2.

Existing ADMIN-profile .wslconfig: exists. Selected relevant keys only:
- [wsl2] localhostForwarding=true.
- networkingMode: not explicitly present in selected settings; **DEFAULT**, no independent effective-mode override determination.
- [general] instanceIdleTimeout: not present.
- [wsl2] vmIdleTimeout: not present.

No unrelated configuration was printed or changed. No backup needed because no mutation was justified.

## M19.2 Linux baseline

One bounded on-demand Ubuntu-24.04 invocation ran pg_lsclusters, ss -ltn filtered to source/listener port55432, read PID1 command name and extracted only [boot] systemd from /etc/wsl.conf.

Result exit0:
- 16/main, port55432, online, owner postgres.
- TCP LISTEN on 0.0.0.0:55432 and [::]:55432.
- PID1 command: systemd.
- /etc/wsl.conf: [boot] systemd=true.

No PostgreSQL start/restart/configuration command. No administrative database session or SQL. This proves the Linux cluster status and OS listener observations at that time, not an authenticated Windows database identity.

Without an artificial keepalive, immediately after the Linux baseline:
- Windows TCP localhost55432: **CONNECTED**.
- Windows Npgsql wrong-password localhost55432: **NO_MATCHING_HBA**, SQLSTATE28000, server-reported client address **::1**.
- No wrong-password success, no correct secret accessed.

This fresh result explains a plausible form of the previously unclassified M18 rejection; it does not retroactively establish its unrecorded SQLSTATE.

## M19.3 Single bounded keepalive experiment

Started exactly one retained Windows Process handle for:
~~~text
C:\Windows\System32\wsl.exe --distribution Ubuntu-24.04 --exec /bin/sh -c 'printf "KEEPALIVE_STARTED\n"; exec /bin/sleep 90'
~~~

The marker confirmed Linux execution before timing/observations; exec replaced that shell with the single finite sleep. Retained Windows child PID12452. No infinity sleep, daemon, detached process, startup service, scheduled task or persistent keepalive.

While that handle was still alive:
- wsl --list --verbose: Ubuntu-24.04 **Running**, generation2.
- Separate bounded Linux invocation:16/main online,55432.
- Both Linux IPv4 and IPv6 wildcard listeners remained present.
- Windows localhost TCP:CONNECTED.

Npgsql wrong-password observations (pooling disabled, connection timeout5s):

| Attempt | Seconds after marker | Retained process alive | Result |
|---|---|---|---|
| 1 | 2 | true | 28000 NO_MATCHING_HBA; client ::1 |
| 2 | 4 | true | 28000 NO_MATCHING_HBA; client ::1 |
| 3 | 6 | true | 28000 NO_MATCHING_HBA; client ::1 |

**LIFECYCLE CORRELATION = INCONCLUSIVE / NOT ESTABLISHED for historical refusal.** CaseA's password-authentication-rejection prerequisite was not met. The three failures were consistent IPv6 HBA rejections while transport was connected and WSL/listeners active, not active-window TCP refusals. Therefore neither a proven idle-lifetime cause nor a justified instanceIdleTimeout mutation exists.

The script waited for this finite child to exit naturally. **KEEPALIVE_EXIT=0**, diagnostic orchestration exit0. No premature termination or WSL shutdown. No second keepalive.

## M19.4 Section11 address-family reconciliation

Performed during the same retained active-window observation:
- localhost address resolution returned ::1 followed by127.0.0.1.
- Both explicit-family probes confirmed the keepalive handle remained alive.

| Windows host | TCP | Npgsql wrong-password result |
|---|---|---|
| 127.0.0.1 | CONNECTED | **28P01 EXPECTED_AUTH_FAILURE** |
| ::1 | CONNECTED | **28000 NO_MATCHING_HBA**, server-reported client ::1 |

This is an address-family selection/authentication-path mismatch. IPv6 TCP forwarding itself succeeded; it is not correct to describe IPv6 as connection refused. The accepted role-specific host HBA rule protects IPv4, whereas the hostname-selected IPv6 path has no matching rule. No HBA change is authorized in M19.

Relevant Linux metadata, one bounded invocation, exit0:
- hostname -I:172.21.111.161 (transient observation only; not persisted as an application target).
- lo:127.0.0.1/8 and ::1/128.
- eth0:172.21.111.161/20 plus link-local IPv6.
- Default route via172.21.96.1 on eth0; connected172.21.96.0/20.
- ss again showed0.0.0.0:55432 and [::]:55432 listeners.

Relevant Windows Get-NetTCPConnection -State Listen -LocalPort55432:
- ::1:55432, owning PID17680.
- 127.0.0.1:55432, owning PID17680.

Process name, command line and broader connections were not inspected. PID alone does not identify a relay implementation. No firewall, Hyper-V firewall, portproxy, DNS, NAT, VPN or networkingMode modification.

## M19.5 Conditional fix and acceptance boundaries

Section11 says: no mutation in this branch, STOP with evidence and next action. Accordingly:
- instanceIdleTimeout change: **NONE**.
- WSL lifecycle causality confirmation (section12): **NOT RUN**.
- Version support assessment for the conditional idle setting: **NOT REQUIRED / NOT RUN**.
- .wslconfig backup/edit: **NONE**.
- Controlled WSL shutdown/restart cycle: **NOT RUN**.
- Post-fix persistence checks: **NOT RUN**.
- Private User Secrets host update: **NOT RUN**, despite the later conditional host-only option in sections18–19.
- Correct-secret Npgsql probe1/probe2: **NOT RUN / NOT RUN**.
- Windows runtime database/identity: **NOT VERIFIED / NOT VERIFIED**.
- Final accepted Development host: **NOT ACCEPTED**. Existing private host remains localhost by preservation; IPv4 is an evidenced candidate, not fully accepted.
- Wrong-password IPv4 path: expected28P01 demonstrated once while held active. Stable post-keepalive transport and two correct-secret connections have not been demonstrated.

No correct credential was accessed, supplied, regenerated or rewritten. Read-only dependency assembly loading did not build configuration or read a secret store. No claim of WINDOWS_DEVELOPMENT_RUNTIME_ACCEPTED.

## M19.6 Counts and verification

| Operation | M19 actual |
|---|---|
| Runtime roles created / altered / password rotations / GRANT statements | 0 / 0 / 0 / 0 |
| HBA edits / PostgreSQL reloads / restarts / explicit starts | 0 / 0 / 0 / 0 |
| Bounded WSL diagnostic keepalives | 1; sleep90, normal exit0 |
| WSL shutdowns / .wslconfig mutations | 0 / 0 |
| On-demand distro invocations | 4: baseline, keepalive, held status/listener, section11 metadata |
| Read-only WSL version/status/list invocations | 4 |
| Windows TCP probes | 4: baseline localhost, held localhost, IPv4, IPv6 |
| Windows wrong-password Npgsql attempts | 6: baseline1 + held3 + explicit-family2 |
| Correct-secret Npgsql attempts / secret-store accesses | 0 / 0 |
| Wrong-password authentication successes | 0 |
| Windows/Hyper-V firewall / portproxy / networkingMode changes | 0 / 0 / 0 / 0 |
| listen_addresses / PostgreSQL port changes | 0 / 0 |
| cvflow_test connections / writes / schema changes | 0 / 0 / 0 |
| Application-row reads / writes | 0 / 0 |
| API / hosted-worker starts / external provider calls | 0 / 0 / 0 |
| Builds / test-suite runs / Batch2 changes | 0 / 0 / 0 |
| Secrets printed / secret-bearing connection strings printed | 0 / 0 |

All six wrong-password attempts failed; only the explicit IPv4 attempt satisfied the expected password-authentication category. The other five returned28000, not an accepted password-failure result. These are diagnostic outcomes, not six passing authentication tests.

Build **NOT REQUIRED**: no project/application/tool source changed. The prior120-test Batch1 result was not rerun. Only this cumulative report was appended; no new planning report or scratch tool was created. No security acceptance inferred solely from inspection.

## M19.7 Exact next action

**AUTHORIZE IPV4-ONLY DEVELOPMENT ENDPOINT ACCEPTANCE WITH THE EXISTING CREDENTIAL.**

The narrow observed blocker is localhost selecting ::1 instead of the already protected IPv4 path. A follow-up should explicitly permit the host-only User Secrets change to127.0.0.1, establish repeated wrong-password rejection and two fresh correct-secret identity probes under a bounded lifecycle observation. It must also decide what further lifecycle observation is permitted if historical refusal recurs. No role reprovisioning, password rotation, HBA edit or speculative idle-timeout change is warranted from this run.

STOP — section11 boundary honored. STATUS B; root cause of the active-window hostname rejection identified, endpoint fix/runtime acceptance not executed.


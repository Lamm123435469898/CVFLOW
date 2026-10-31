# CVFlow Milestone 13 — environment discovery

Date: 2026-10-05 (Asia/Bangkok). Workspace: `D:\CVFlow`.

**ENVIRONMENT PARTIALLY DISCOVERED — ONE SPECIFIC BLOCKER REMAINS.**

Reporting and permitted OS discovery completed. Bootstrap execution readiness remains PARTIAL: the ordinary-user authentication path cannot be classified because pg_hba.conf is not readable. Database/role inventories remain UNKNOWN by the explicit no-SQL boundary, rather than failed discovery checks.

## 1. Executive summary

Fresh observations confirm default-marked **Ubuntu-24.04 Running, WSL 2**, ordinary Linux user **lam, UID/GID 1000**, existing **psql 16.15**, and **PostgreSQL cluster 16/main online on port 55432**. The expected Unix socket exists. PostgreSQL 16 pgcrypto/vector control files and shared libraries are present. No database connection, authentication attempt, SQL or infrastructure startup occurred.

The sandboxed listing returned Access is denied (exit 1). A separately approved execution-tool request allowed the same read-only listing outside the sandbox; it succeeded (exit 0). Subsequent WSL metadata commands likewise received execution-tool approval. This was not sudo/root, OS privilege elevation or an unapproved retry. It establishes a context limitation for this attempt, not the cause of historical exit -1 failures. No further listing retries or WSL debugging were performed.

The next action is **operator confirmation of the applicable existing local authentication method and inspection identity**, from sanitized HBA evidence available in an already-authorized operator context. No permission changes or root access are proposed. That confirmation enables the next bounded catalog-session approval; another environment audit is unnecessary.

## 2. Sources and fixed decisions

All fourteen requested source documents and AGENT_LEARNINGS.md exist. Relevant sections were reviewed; existing reports were not rewritten. The fixed decisions remain Development=cvflow_dev, Test=cvflow_test, preserve cvflow_test, canonical DDL initialization, proposed public schema, and Creator-only Batch 1 after physical acceptance.

Existing context used:

- [Milestone 12 bootstrap plan](D:/CVFlow/docs/agent/cvflow_milestone12_dev_bootstrap_plan.md): instance/role/authentication prerequisites and database-preservation boundaries.
- [Milestone 12 handoff](D:/CVFlow/docs/agent/cvflow_milestone12_execution_handoff.md): staged creation, initialization and implementation approvals.
- [Milestone 11 target resolution](D:/CVFlow/docs/agent/cvflow_milestone11_target_resolution.md): prior failed listing, historical transport and fixture-selection evidence.
- [TASK023E PostgreSQL report](D:/CVFlow/docs/agent/task023e_postgresql_verification_report.md): historical cvflow_test/cvflow_test_user and installed-extension observations.
- [Authentication execution report](D:/CVFlow/docs/agent/task023f3_auth_remediation_execution_report.md): historical SCRAM failure and rollback; not current HBA proof.
- [Canonical DDL](D:/CVFlow/docs/source-of-truth/DDL.sql:47) and [Architecture](D:/CVFlow/docs/source-of-truth/ARCHITECTURE.md:977): required pgcrypto/vector, UUID and vector/HNSW capability.

Database recovery/reconciliation, Milestone 10 handoff, Phase 00 and Phase 01B readiness supplied existing schema/approval boundaries only. No route, authorizer, frontend or general security re-audit was performed.

## 3. Windows WSL evidence

Exact listing operation:

```powershell
& 'C:\Windows\System32\wsl.exe' --list --verbose
```

| Attempt | Execution context | Exit | Observation |
|---|---|---|---|
| Initial normal attempt | Sandboxed execution tool | 1 | Sanitized category ACCESS_DENIED; no distribution records. |
| Explicitly approved execution | Outside sandbox, using execution-tool permission | 0 | Default marker *, Ubuntu-24.04, Running, generation 2. |

Each listing completed within the 15-second observation budget (tool-reported command durations approximately 1.10 and 1.89 seconds). Approval waiting time was not child execution time. No helper file, custom executable or persisted wrapper was created. No distribution-start or shutdown command was issued.

Only after the accepted Running observation was Linux entry performed. This establishes the observed state at that time; it is not a guarantee against another actor stopping WSL between observations.

## 4. Linux identity and installation commands

All Linux commands used this fixed prefix without a user override:

```text
C:\Windows\System32\wsl.exe --distribution Ubuntu-24.04 --exec
```

The first Linux operation was `/usr/bin/id -u`, exit 0, output 1000. No shell or further discovery was entered before the non-root result. Subsequent in-memory `/bin/sh -c` command batches rechecked UID equals 1000 before inspection; mismatch would exit 90. No root, sudo, su or runuser was used.

The second batch executed these OS-only checks, exit 0:

```sh
/usr/bin/whoami
/usr/bin/id -g
command -v psql
psql --version
command -v pg_lsclusters
pg_lsclusters --no-header
```

Results:

| Fact | Fresh result |
|---|---|
| Default ordinary username | lam |
| UID / GID | 1000 / 1000 |
| SQL client path | /usr/bin/psql |
| Client version | psql (PostgreSQL) 16.15 (Ubuntu 16.15-1.pgdg24.04+2) |
| Cluster utility | /usr/bin/pg_lsclusters |

psql was invoked only with --version. It did not open a database session. Client patch version is not proof of the live server's exact patch version; cluster utility establishes major 16, not server_version SQL evidence.

## 5. Cluster and socket evidence

pg_lsclusters reported:

```text
16 main 55432 online postgres /var/lib/postgresql/16/main /var/log/postgresql/postgresql-16-main.log
```

The reported cluster owner postgres is OS cluster metadata, not an approved connection login or privilege substitution. No data-directory contents or logs were read. The expected historical cluster/port was observed; no alternate cluster or port was selected.

Third Linux batch, exit 0, used a socket-type existence check followed by filesystem stat only:

```sh
test -S /var/run/postgresql/.s.PGSQL.55432
stat -c '%F mode=%a uid=%u gid=%g path=%n' /var/run/postgresql/.s.PGSQL.55432
```

Result: **socket, mode 777, UID 105, GID 109** at the exact expected path. No socket was opened or probed. Mode 777 does not establish database grants/authentication or password correctness.

## 6. Selected server configuration and authentication

The same third batch first tested file readability, then used narrowly filtered awk output. It selected only active port/listen_addresses/unix_socket_directories/data_directory settings and include-directive presence from `/etc/postgresql/16/main/postgresql.conf`. No full configuration dump, credential fields or include-file contents were read.

| Source line | Selected file setting |
|---|---|
| 42 | data_directory = /var/lib/postgresql/16/main |
| 60 | listen_addresses = * |
| 64 | port = 55432 |
| 68 | unix_socket_directories = /var/run/postgresql |
| 818 | INCLUDE_DIRECTIVE_PRESENT |

These are file observations, not SHOW results or a complete effective configuration. Includes, reload state and other runtime overrides were not resolved. Configured wildcard listener is an exposure consideration for later bootstrap; it is not proof of reachable interfaces or permission to change bindings/firewall. No network check was performed.

For `/etc/postgresql/16/main/pg_hba.conf`, the ordinary-user readability check returned false. The batch emitted **HBA_NOT_READABLE**, with overall batch exit 0. Its bounded rule classifier was not executed against the file. There was no failed authentication attempt, HBA-content read, elevated retry or permission modification.

**Current authentication method: UNKNOWN.** Historical reports describe peer for postgres and trust for other local/loopback access after rollback, but this is HISTORICAL only. Do not label current TRUST AUTHENTICATION PRESENT or peer/SCRAM confirmed without readable current evidence. No password validity, rule precedence, file-to-loaded-state equivalence or approved role access has been demonstrated.

## 7. Extension capability evidence

Filesystem existence/stat checks found:

| Artifact | Type / mode / owner IDs | Bytes |
|---|---|---|
| /usr/share/postgresql/16/extension/pgcrypto.control | regular file / 644 / 0:0 | 152 |
| /usr/share/postgresql/16/extension/vector.control | regular file / 644 / 0:0 | 145 |
| /usr/lib/postgresql/16/lib/pgcrypto.so | regular file / 644 / 0:0 | 125920 |
| /usr/lib/postgresql/16/lib/vector.so | regular file / 644 / 0:0 | 194632 |

**KNOWN: PostgreSQL 16 installation artifacts for both extensions are present.** No module was loaded, extension installed or SQL executed. This is not proof of module integrity/loadability, available extension version, HNSW/operator compatibility, installed database extensions or CREATE EXTENSION authority. Those remain UNKNOWN pending catalog evidence and later approved initialization/verification. No package install was needed or attempted.

## 8. Bootstrap readiness matrix

| Requirement | Result | Evidence class |
|---|---|---|
| WSL distribution | Ubuntu-24.04, default-marked | FRESH OS |
| WSL state | Running at observation; generation 2 | FRESH OS |
| Ordinary Linux user | lam | FRESH OS |
| UID/GID | 1000/1000 | FRESH OS |
| PostgreSQL client | /usr/bin/psql, 16.15 | FRESH OS |
| PostgreSQL version | Cluster major 16; live server patch UNKNOWN | FRESH OS / UNKNOWN |
| Cluster | 16/main | FRESH OS |
| Cluster state | online, as reported by pg_lsclusters | FRESH OS |
| Port | 55432 reported by cluster tooling and file | FRESH OS |
| Unix socket | Expected path exists, socket mode777 UID105/GID109 | FRESH OS |
| Authentication method | UNKNOWN; HBA unreadable, no authentication attempted | UNKNOWN |
| cvflow_test | Operator-remembered + historically verified; no current access | OPERATOR DECISION / HISTORICAL |
| cvflow_dev | Operator-selected future target; physical existence UNKNOWN | OPERATOR DECISION / UNKNOWN |
| Maintenance database | UNKNOWN; no implicit postgres candidate selected | UNKNOWN |
| Creation principal | UNKNOWN; historical postgres references are not authorization | UNKNOWN |
| Development app principal | DEVELOPMENT APPLICATION PRINCIPAL NOT YET SELECTED | UNKNOWN |
| public schema | Proposed; actual namespace/privileges UNKNOWN | OPERATOR DECISION / UNKNOWN |
| pgcrypto capability | Control/library artifacts present; DB state/privileges UNKNOWN | FRESH OS / UNKNOWN |
| vector capability | Control/library artifacts present; DB state/privileges UNKNOWN | FRESH OS / UNKNOWN |
| Database connection | NOT ATTEMPTED | Fresh scope record |
| SQL execution | NOT ATTEMPTED | Fresh scope record |

OS prerequisites substantially match the historical intended instance. No startup or relay recovery appears necessary for a future local-socket session based on these observations. Authentication/client authorization must still be established; database creation is not ready to execute.

## 9. Catalog-only unknowns

Physical existence of cvflow_dev/cvflow_test or any maintenance database, current PostgreSQL role names/capabilities, database owners, CONNECT/CREATE DATABASE authority, effective search_path, schema inventory/privileges, installed/available extension versions and exact server identity remain UNKNOWN. The remembered single database is not an exhaustive inventory.

Historical cvflow_test_user is only a relevant role candidate. It is neither a confirmed current login nor the chosen Development owner/app principal. Ordinary Linux identity lam does not prove that a PostgreSQL role lam exists or has peer access. No pg_roles query, psql -l, internal catalog/data-file parsing, .pgpass, environment dump or password/verifier read was used.

## 10. Exactly one next action and bounded execution path

**Immediate action:** operator confirms the sanitized applicable current Unix-socket HBA rule method/shape and the existing inspection login to be explicitly authorized, using an already-authorized context that can read that metadata. Do not change permissions, elevate, reveal HBA options/secrets, or send twelve target fields again. The single infrastructure blocker is the unclassified authentication access path.

After that confirmation, the next execution is **BOUNDED POSTGRESQL CATALOG IDENTITY SESSION**, under separate explicit approval; not another environment audit. It must name an existing database and inspection role with an approved authentication method. No assumed postgres maintenance database, default role, trust bypass or cvflow_dev connection before existence is known. An explicitly approved catalog-only session on an existing historical test target would not imply reset/write permission, Development sharing or creation rights.

That future session should determine current_database/current_user/session_user, server_version/search_path, exact-name database and relevant role inventories, extension/schema inventory and CREATE DATABASE capability, then rollback/disconnect and STOP. Use bounded read-only catalog statements, stop on target/identity mismatch, and no application rows or password/verifier catalogs. No creation, DDL, grants or HBA change is included. If intended authentication relies on historical trust, operator must explicitly resolve that security boundary; successful trust login cannot validate a password or establish role isolation.

The approved future sequence remains catalog identity → explicit cvflow_dev creation → canonical initialization → physical acceptance → Development configuration → Batch 1 → offline tests → isolated relational tests. None of those steps executed here. Existing bootstrap/Batch 1 plans are retained, not redesigned.

## 11. Scope and quality verification

| Operation | Count |
|---|---|
| Database connections / SQL executions / database mutations | 0 / 0 / 0 |
| WSL startup commands / PostgreSQL start-stop commands | 0 / 0 |
| OS privilege elevation, sudo/root/impersonation | 0 |
| Credentials read / application records read | 0 / 0 |
| Source/configuration changes / builds / tests | 0 / 0 / 0 |
| New reports | Exactly 1: this report |
| cvflow_test modifications / cvflow_dev creations | 0 / 0 |

Execution-tool approval requests outside the sandbox: 4 (listing and three narrowly scoped Linux invocations); all completed with permission. No Windows/Linux security policy or privileges were altered. This distinction is explicit rather than concealing the required execution-context change. No services, relays, ports, packages, logs, secret stores, workers or live providers were accessed/modified beyond the stated metadata.

AGENT LEARNINGS APPLIED: LEARN-001 separates completed discovery/reporting from database/bootstrap acceptance; LEARN-006 keeps historical counts, OS artifacts and actual PostgreSQL verification distinct. NEW LEARNING CANDIDATES: none; learning registries unchanged.

**STOP:** no catalog session, database bootstrap or Phase 01B execution follows this report.

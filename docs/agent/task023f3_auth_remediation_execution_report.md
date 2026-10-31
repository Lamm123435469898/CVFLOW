# TASK023F.3 — PostgreSQL authentication remediation execution report

Date: 2026-10-02, Asia/Bangkok. Project: D:\CVFlow.

**Final verdict: ROLLED BACK.** The approved two-method SCRAM policy was installed, parsed successfully, and reloaded. It blocked the required WSL passwordless/incorrect-password attempts and preserved peer administration. However, the existing private test-fixture credential failed authentication over both TCP and Unix sockets. The approved rollback restored the exact original HBA bytes, ownership, and mode, followed by a targeted reload. Fresh rollback checks succeeded.

**Final security state:** the original general socket trust and IPv4-loopback TCP trust rules are active again. Rollback restored compatibility but reintroduced the known passwordless role-impersonation exposure. Authentication isolation remains unresolved. TASK023F.3 provisioning and completion remain blocked; nothing was provisioned.

## 1. Authorization and scope

Used the supplied authentication-remediation attachment as explicit approval for the two method replacements, exact-byte backup, atomic replacement, targeted reload, independent identity probes, and guarded rollback. Read the approved remediation plan, previous blocked implementation report, implementation/verification rules, and relevant learnings. No broad architecture audit or event-ledger implementation was started.

All database probes queried only session identity, server/configuration metadata, parsed HBA rules, safe password-format classifications, and client-session metadata. No business rows, password hashes, password values, or unrelated credential/configuration files were printed.

## 2. Fresh pre-change identity and gates

Identity was checked before the operation and checked again within the apply operation before any backup or HBA write:

| Field | Fresh result |
| --- | --- |
| Distribution | Ubuntu-24.04 |
| Server version | 16.15 (Ubuntu 16.15-1.pgdg24.04+2) |
| System identifier | 7686188509103464071 |
| Server port | 55432 |
| Data directory | /var/lib/postgresql/16/main |
| Configured and resolved HBA path | /etc/postgresql/16/main/pg_hba.conf |
| Original HBA owner / mode | postgres:postgres / 0640 |
| Original SHA-256 | b29fd809257dbb7cc306c78ee154aac6a867dc616018e9e7d8bd06d82afe9f9b |
| Pre-change configuration load time | 2026-10-01 22:20:38.343018 +07 |

The complete parsed rule list was exactly the approved source policy:

| Order / line | Type | Database | User | Address / mask | Method | Parser error |
| --- | --- | --- | --- | --- | --- | --- |
| 1 / 1 | local | all | postgres | socket | peer | NULL |
| 2 / 2 | local | all | all | socket | trust | NULL |
| 3 / 3 | host | all | all | 127.0.0.1 / 255.255.255.255 | trust | NULL |

Every parsed rule came from the expected HBA file; there were no additional rules, options, includes, or parse errors. The expected original checksum matched. The path resolved to itself rather than another target.

Pre-change recovery/readiness gates:

- A fresh psql Unix-socket connection as OS postgres authenticated through peer. A trusted peer session stayed open throughout backup, edit, parser verification, reload, authentication probes, and rollback.
- Existing OS root access could read/restore the HBA file and write its parent directory. Backup creation and both atomic replacements subsequently exercised that filesystem authority. TCP superuser access was never needed for recovery.
- Safe classification returned postgres password format NONE and cvflow_test_user format SCRAM-SHA-256; the latter was an enabled non-superuser login. No verifier value was returned.
- The existing test credential was privately available from the established `scratch/run_all_suites_sequential.ps1` fixture. The helper extracted it in memory, supplied it over child-process stdin, and used a private child environment for psql. It was never written to a new file or included in command arguments, SQL, output, or this report.
- **Availability was established; correctness was not established by trust-authenticated pre-change connections.** The post-change SCRAM tests were the credential-correspondence checkpoint, and they failed.
- Client snapshots contained only the inspection/admin session. The apply operation's admin PID was 5089. No existing application/test backend or pool needed termination. No sessions were forcibly terminated.

## 3. Backup, exact edit, and parser check

One original-file backup was created before replacement:

```text
/etc/postgresql/16/main/pg_hba.conf.task023f3-20261002T052316Z.bak
owner: postgres:postgres
mode: 0640
SHA-256: b29fd809257dbb7cc306c78ee154aac6a867dc616018e9e7d8bd06d82afe9f9b
```

Source and backup hashes and metadata matched before the edit. The backup is outside the active HBA policy: the policy contains no includes and all parsed records resolve to the primary HBA file. It remains available for operator review/recovery and contains the original HBA rules, not role password material.

The candidate was written completely to an exclusive temporary file in the same directory, assigned original owner/mode, flushed, and atomically replaced into the HBA path after checking the source hash again. Only the following method tokens changed; whitespace, other bytes, comments, selectors, address, and ordering were preserved:

```diff
 local all postgres peer
-local all all trust
-host all all 127.0.0.1/32 trust
+local all all scram-sha-256
+host all all 127.0.0.1/32 scram-sha-256
```

The diff above normalizes whitespace for readability. Candidate SHA-256:

```text
2d5916bb4c0d94cc7d481bc56250e3fe013732b94be74e42f9c657be000b5dcc
```

Before reload, pg_hba_file_rules returned exactly peer / scram-sha-256 / scram-sha-256 in the original order, without errors or options. No invalid candidate was reloaded.

## 4. Reload and independent authentication evidence

The existing trusted peer session issued `SELECT pg_reload_conf()` once for application of the approved candidate; result true. Fresh independent psql processes then exercised the active policy. A successful signal was not treated as proof by itself.

All WSL negative clients ran as OS nobody through runuser, without changing that account or its shell. Probes set explicit host/socket directory, port 55432, user, and database. They cleared inherited PG environment settings, used an absent password-file path, disabled password prompts and psql startup files, and bounded connection timeouts. Wrong-password probes used a transient synthetic value held only in memory. No service/password-file fallback was available.

### Negative matrix

| ID | Status | Actual post-change result |
| --- | --- | --- |
| N1 | PASS | OS nobody, IPv4 TCP as postgres without password: password required; no session |
| N2 | PASS | IPv4 TCP as cvflow_test_user without password: password required; no session |
| N3 | PASS | IPv4 TCP as cvflow_test_user with synthetic incorrect password: password authentication failed |
| N4 | PASS | Socket as cvflow_test_user from OS nobody without password: password required; no session |
| N5 | PASS | Same socket/user with incorrect password: password authentication failed |
| N6 | PASS | Socket from OS nobody requesting postgres: peer authentication failed; no fall-through |
| N7 | NOT VERIFIED | Windows nonpooled Npgsql missing/wrong-password SCRAM probes were not run: mandatory WSL credential checks triggered immediate rollback first |
| N8 | NOT VERIFIED | Windows node-postgres superuser-without-password SCRAM probe was not run before rollback |
| N9 | PASS | Reachable WSL ::1:55432 and direct non-loopback 172.21.111.161:55432 both returned no pg_hba.conf entry; no authenticated bypass |

N9 exercised existing reachable local IPv6 and direct WSL non-loopback paths without networking changes. It does not claim exhaustive reachability testing of remote machines or every potential future relay. Its two results were HBA rejections, not timeouts or connection refusals.

### Positive matrix

| ID | Status | Actual post-change result |
| --- | --- | --- |
| P1 | PASS | Fresh OS postgres socket connection without DB password authenticated as postgres; PostgreSQL 16.15 identity returned |
| P2 | FAIL | IPv4 TCP as cvflow_test_user using the privately supplied existing fixture credential: password authentication failed |
| P3 | NOT VERIFIED | Windows fresh Npgsql positive SCRAM exchange not reached before rollback; pre-change trust login is not counted |
| P4 | NOT VERIFIED | Windows node-postgres positive SCRAM exchange not reached before rollback; pre-change trust login is not counted |
| P5 | FAIL | Socket from OS nobody as cvflow_test_user using the same private credential: password authentication failed |

The existing supplied credential was rejected on two independently established paths. A stored SCRAM verifier and a privately available fixture value did not establish correspondence. No alternate secrets were tried, verifier was retrieved, password reset was attempted, or fallback trust exception was added.

Counts for the requested 14 matrix groups: **8 PASS, 2 FAIL, 4 NOT VERIFIED**. Within the WSL phase, 11 fresh identity/authentication probes ran: six N1–N6 negatives, two N9 routes, and three P1/P2/P5 positives. Nine met their expected results; the two legitimate-credential checks failed. These counts are authentication evidence, not CVFlow acceptance-test counts.

## 5. Windows relay and installed drivers

Before editing, independent Windows probes targeted 127.0.0.1:55432, cvflow_test, cvflow_test_user and returned PostgreSQL 16.15 on port 55432 with server-observed loopback client address:

| Driver | Pre-change result | Evidence limit |
| --- | --- | --- |
| Npgsql assembly 8.0.3.0 from existing Infrastructure test output | Fresh Pooling=false identity connection succeeded outside the sandbox | The active trust rule did not challenge the supplied credential; SCRAM compatibility was not verified |
| Installed n8n-bundled node-postgres 8.17.0 | Fresh identity connection succeeded | Transport and expected endpoint established under trust; not a SCRAM round trip |

An initial sandbox Npgsql attempt failed with a classified System.ComponentModel.Win32Exception. The same identity-only probe succeeded in the established execution outside the sandbox. This is consistent with the previously documented sandbox/Windows TLS environment limitation, rather than evidence of a PostgreSQL password rejection. No TLS configuration was weakened or changed. The probe retained Npgsql's normal SSL settings; the Node probe retained that driver's existing local defaults.

No relay, portproxy, firewall, bind address, WSL configuration, n8n process, or driver installation was changed. Pre-change Windows successes prove the existing path was available, not that either driver completed SCRAM after the edit. N7/N8/P3/P4 remain NOT VERIFIED.

## 6. Rollback and final active policy

P2 and P5 activated the authorized rollback condition: existing legitimate test credentials could not authenticate through required paths. The operation stopped further acceptance probes rather than leaving incompatible authentication applied.

Before restore, the same peer session reconfirmed the cluster. It verified the original backup checksum and checked that the live HBA still matched the candidate checksum, preventing overwrite of a concurrent administrator's change. The original bytes were restored through the same atomic replacement procedure, with postgres:postgres and 0640.

The restored policy parsed successfully. A second `pg_reload_conf()` returned true; this was the authorized rollback reload, not another remediation attempt. A fresh peer-admin identity connection succeeded immediately afterward.

Separate final read-only verification reconfirmed:

- Same system identifier, version, port, data directory, and HBA path.
- HBA and backup hashes both equal the original checksum.
- Both files owned by postgres:postgres with mode 0640.
- Full ordered parsed policy peer / trust / trust, with no parse errors or includes.
- Fresh OS nobody passwordless TCP and socket connections as cvflow_test_user both succeeded using identity-only SELECTs, demonstrating restored behavior.
- Final client snapshot contained only its own peer inspection session; no application sessions were terminated.
- Fresh backend configuration load time: **2026-10-02 12:23:17.410719 +07**.

Final HBA SHA-256:

```text
b29fd809257dbb7cc306c78ee154aac6a867dc616018e9e7d8bd06d82afe9f9b
```

Final active ordered policy:

```text
local all postgres peer
local all all trust
host all all 127.0.0.1/32 trust
```

These restored trust rules again permit clients to select another role name without a database password on the general socket/TCP paths. In particular, TCP trust matches the postgres role as well. The prior superuser-impersonation finding is therefore not remediated. The retained peer socket path remains the supported administrative recovery mechanism.

## 7. Complete mutation and artifact inventory

Authorized PostgreSQL configuration actions actually performed:

1. Created the one restricted original-HBA backup listed above.
2. Created/flushed an owner-controlled same-directory candidate and atomically replaced the HBA with the two-method SCRAM policy; original owner/mode retained.
3. Signaled one targeted configuration reload through the verified peer session.
4. On authentication failure, atomically restored the original HBA from the verified backup, preserving original owner/mode.
5. Signaled one targeted rollback reload through the same peer session.

Atomic replacement necessarily changes file inode/modification metadata; final file contents, owner, and mode match the original. Temporary candidate files were consumed by the replacements. The backup remains retained; it was not made part of active policy.

Workspace artifacts created:

- `docs/agent/task023f3_auth_remediation_execution_report.md` — this report.
- `scratch/task023f3-auth/wsl-auth-operation.py` — guarded preflight/apply/rollback and identity-only WSL probes.
- `scratch/task023f3-auth/invoke-private-probe.ps1` — private credential handoff; no credential persistence/output.
- `scratch/task023f3-auth/windows-npgsql-probe.ps1` — installed-driver nonpooled identity probe.
- `scratch/task023f3-auth/windows-node-probe.cjs` — installed node-postgres identity probe.
- `scratch/task023f3-auth/wsl-state.json` — sanitized operation evidence, hashes, backup path, and classified results; no secrets/hashes of role passwords.

Do not rerun the operation scripts as a new remediation attempt without resolving credential correspondence and renewed operational review. The apply script guards against duplicate use of its existing operation state.

Other process effects: short-lived PowerShell, WSL, Python, Node, psql, and runuser clients; ordinary PostgreSQL session/logging activity from these probes. No PostgreSQL/WSL/n8n restart, forced backend termination, or persistent service launch. Only reload signals affected the running cluster.

Database/catalog/application mutations: **none**. No CREATE/ALTER/DROP/GRANT/REVOKE, fixture CRUD, schema migration, role/password changes, database recreation, or provisioning. No CVFlow integration suite was run; historical 461/461 remains historical. No real dispatcher, email, calendar, OAuth, provider callback, or external integration was invoked. Existing privileges, role verifiers, SSL configuration, listeners, sockets, and relays were not changed.

## 8. Incidents, learnings, and remaining actions

The significant failure was the existing private fixture credential's rejection under SCRAM. It was handled by the explicitly authorized exact-file rollback. There is no evidence here that the verifier, fixture, or secret was modified by this task. No secret material was disclosed, fallback trust rule added, or scope boundary exceeded.

Execution-environment failures: initial sandbox WSL launch returned access denied and was retried with the required execution approval; initial sandbox Npgsql identity probe returned a classified Win32Exception and succeeded outside the sandbox. Neither was counted as an authentication denial or successful security test. A metadata existence check for the deliberately absent Windows password fallback file returned absence; it was not a failed database probe.

AGENT LEARNINGS APPLIED:

- LEARN-001/002/006 — report direct fresh connection behavior, distinguish pre-change transport success from SCRAM proof, and leave unexecuted Windows checks NOT VERIFIED.
- LEARN-003 — use the established execution-environment recovery without modifying protected toolchain state or weakening TLS.
- LEARN-004 — reuse installed Npgsql and node-postgres; no dependency installation.

NEW LEARNING CANDIDATE: the existing fixture credential was available and historical trust-backed connections succeeded, but it failed actual SCRAM authentication. Future remediation gates must continue to separate secret availability from a successful challenge/response. This observed failure is recorded here; AGENT_LEARNINGS.md was not changed.

Before another attempt, a trusted operator must establish which existing private credential corresponds to cvflow_test_user's verifier. This report does not request the secret in chat and does not authorize retrieval of its hash. Any password reset/rotation or change to the fixture's credential source requires separate explicit authorization. After correspondence is resolved, a reviewed retry must repeat fresh preflight and complete the entire N1–N9/P1–P5 matrix, including Windows drivers.

**ROLLED BACK.** Authentication remediation did not complete. The original trust exposure remains, no provisioning was performed, and work stops after this report.

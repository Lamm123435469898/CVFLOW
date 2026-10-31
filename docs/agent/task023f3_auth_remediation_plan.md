# TASK023F.3 — PostgreSQL authentication remediation plan

Date: 2026-10-02, Asia/Bangkok. Project: D:\CVFlow.

**Verdict: READY FOR APPROVAL.** This is a read-only plan. No authentication, password, role, database, permission, server, relay, or network configuration was changed. No reload/restart or TASK023F.3 provisioning was performed. Only this report was created.

## 1. Recommended minimum change

Keep the existing postgres Unix-socket peer rule first. Replace **both** general trust methods with scram-sha-256: one for Unix sockets and one for IPv4 loopback TCP. Preserve existing addresses, database/user match fields, TLS configuration, listeners, socket permissions, relays, and role grants. No password rotation is currently indicated by the safe metadata: cvflow_test_user already has a SCRAM verifier, while postgres has no password and can continue to administer through peer.

Exact proposed ordered HBA rules in `/etc/postgresql/16/main/pg_hba.conf`:

```text
# TYPE  DATABASE  USER      ADDRESS          METHOD
local   all       postgres                   peer
local   all       all                        scram-sha-256
host    all       all       127.0.0.1/32      scram-sha-256
```

This changes two method words in the currently observed three-rule policy. Do not append the new rules after trust: PostgreSQL uses the first matching rule and does not fall through after authentication failure. Do not add IPv6, non-loopback, replication, peer mappings, hostssl-only requirements, or any broad trust exception as part of this minimum change. Connections with no matching HBA rule remain denied.

`postgres` is intentionally administered through the preserved socket peer path. Its absent password means TCP SCRAM authentication cannot succeed. No postgres password needs to be set, printed, or rotated for this project. If a later policy gives postgres a password or creates another privileged login, assess that separately; this plan does not claim HBA prohibits an administrator who possesses valid credentials from connecting over TCP.

Changing only the TCP rule would leave passwordless impersonation of cvflow_test_user and other non-postgres roles through Unix sockets. That would not establish the intended boundary. Both replacements belong to the same approved edit/reload.

## 2. Fresh observed instance/settings

Read-only SQL ran through the existing postgres OS account and a Unix socket. Only configuration/catalog/session metadata was queried, never application rows. Role password values were classified server-side; no passwords or password verifiers were returned to the client.

| Field | Observed |
| --- | --- |
| WSL distribution | Ubuntu-24.04 |
| PostgreSQL | 16.15 (Ubuntu 16.15-1.pgdg24.04+2) |
| Cluster system identifier | 7686188509103464071 |
| Server port | 55432 |
| Data directory | /var/lib/postgresql/16/main |
| Resolved HBA file | /etc/postgresql/16/main/pg_hba.conf |
| HBA ownership/mode | postgres:postgres, 0640 |
| listen_addresses | * |
| Observed TCP listeners | 0.0.0.0:55432 and [::]:55432 in WSL |
| Unix socket directory | /var/run/postgresql |
| Unix socket | /var/run/postgresql/.s.PGSQL.55432 |
| unix_socket_permissions / actual socket mode | 0777 / 0777 |
| Socket directory owner/mode | postgres:postgres, 2775 |
| SSL | on |
| password_encryption | scram-sha-256 |
| pg_conf_load_time | 2026-10-01 22:20:38.343018 +07 |
| HBA modification timestamp | 2026-09-26 00:03:33 +07 |
| HBA SHA-256 | b29fd809257dbb7cc306c78ee154aac6a867dc616018e9e7d8bd06d82afe9f9b |

The file predates the observed configuration load and all parsed rules had null errors. The prior passwordless TCP identity probe establishes that a trust path was active. `pg_hba_file_rules` describes the on-disk policy, not an authoritative dump of the postmaster's in-memory HBA rules; timestamps and prior behavior corroborate the inspected policy rather than proving every possible match. After an approved reload, fresh positive/negative authentication tests must establish the effective result.

The only client backend visible in this task's session snapshot was this inspection's socket psql session. That is a point-in-time observation, not an inventory of every client that may connect later. No session was terminated.

## 3. Current rule precedence and scope

The parsed file contains these ordered records, without parse errors:

| Order/line | Type | Database | User | Address | Current method | Effect |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | local | all | postgres | Unix socket | peer | Socket connections asking for postgres must match OS postgres; failure does not fall through |
| 2 | local | all | all | Unix socket | trust | Other role names are accepted without a database password if the socket can be reached |
| 3 | host | all | all | 127.0.0.1/32 | trust | Any supplied role name, including postgres, accepted through WSL IPv4 loopback |

Important distinction: the current socket rule does **not** let OS nobody connect as postgres, because the preceding peer rule matches that requested database user first. It does let the same OS user request cvflow_test_user without a password. That role owns cvflow_test and can access protected test data. A general TCP SCRAM rule therefore cannot close the local-socket path by itself.

The socket's 0777 mode permits connection attempts from local OS users. Rather than changing filesystem access or breaking the established recovery path, the recommended minimum change authenticates non-postgres socket users with SCRAM. Peer continues to protect socket postgres. Root, OS postgres, and trusted administrators with authority to launch processes under that account remain trusted; this is not isolation against host administrators.

Although PostgreSQL listens on all IPv4/IPv6 interfaces, the current file contains no IPv6 or non-loopback host allow rule. Listener reachability is different from HBA authorization. Do not change bind addresses or add rules just because those listeners exist. Physical replication does not match database `all` and currently has no specialized allow rule; do not introduce one.

The WSL relay is bound more broadly than the database's HBA loopback rule: it accepts on 0.0.0.0:55433 and originates a new connection to 127.0.0.1:55432. Thus the server sees the relay's loopback source, not necessarily the original client's address. SCRAM must protect the resulting database connection; source-address trust cannot distinguish clients behind this relay. External reachability/firewall behavior of that relay was not tested or changed.

## 4. Existing client topology and affected connections

Read the two existing relay source files and inspected current listeners. They are byte-copying TCP relays and do not implement PostgreSQL authentication or terminate TLS.

```text
Windows test process / future n8n Postgres node
  -> Windows 127.0.0.1:55432 (observed wslrelay listener)
  -> WSL PostgreSQL path
     (direct localhost forwarding or the already-established relay chain)
  -> PostgreSQL 127.0.0.1:55432

Existing optional explicit chain in source:
Windows win_fwd.py:127.0.0.1:55432
  -> Windows localhost:55433 / WSL localhost forwarding
  -> WSL wsl_fwd.py:0.0.0.0:55433
  -> WSL PostgreSQL 127.0.0.1:55432

Admin:
OS postgres -> /var/run/postgresql/.s.PGSQL.55432 -> peer -> DB postgres
```

Current Windows listeners on 127.0.0.1:55432 and :55433 were owned by wslrelay PID 17316. WSL wsl_fwd.py was listening on 0.0.0.0:55433, Python PID 332. No second Windows listener should be started on the occupied port. The source chain explains an available path, not proof that every present packet traverses both Python scripts. Packet tracing was not performed; independent post-change Windows connection tests must establish actual client compatibility and server-observed source address.

Unchanged relay fingerprints:

| File | SHA-256 |
| --- | --- |
| D:\CVFlow\.tmp\win_fwd.py | 701712F24166B49722AD19B511090E1E31ABB8997612B6EB0BF095C89A160C41 |
| D:\CVFlow\.tmp\wsl_fwd.py | 5101A45CA3E869D95AD59E778484298C602405D7EB1449BAC908F5CB279B12DA |

| Client | Current configuration/evidence | Impact of proposal |
| --- | --- | --- |
| CVFlow Infrastructure PG tests | Shared TestConnectionHelper/Npgsql data source; test wrapper sets 127.0.0.1, 55432, cvflow_test, cvflow_test_user | Every new physical connection must present the correct SCRAM password |
| CVFlow API PG integration tests | Links the same helper/test-database fixture files | Same effect; pooled reuse must not be mistaken for new authentication |
| Domain/Application independent tests | Historical suites do not establish PG authentication | Continue to use established suite procedures; no fresh regression claimed here |
| WSL psql/test scripts using TCP | IPv4 loopback matches host rule | Passwordless non-peer TCP scripts will fail; must use an authorized role and privately supplied credential |
| WSL psql using sockets as non-postgres | Currently general socket trust | Must use valid role password; cannot select cvflow_test_user merely by username |
| OS postgres maintenance via socket | Fresh peer recovery query succeeded in this task | Unaffected; no database password required |
| TCP tools connecting as postgres | Prior trust allowed this; no stored postgres password | Intentionally cease working; use preserved admin socket peer access |
| Existing forwarder processes | Transport-only Python and WSL localhost relays | No code/configuration change expected; forward SCRAM messages transparently |
| Current n8n editor | Windows port 5678; previous evidence indicates internal SQLite | No internal SQLite migration or n8n restart needed. No PG client from n8n was visible in the session snapshot |
| Future automation test-role connections | Roles/database not created | Must use distinct valid SCRAM credentials when separately approved/provisioned |

The helper's default port is **5432** if CVFLOW_TEST_PORT is absent. The verified wrapper explicitly sets **55432**. All proposed tests must set the endpoint explicitly, and abort if server identity differs. Never silently use the helper default or another PostgreSQL instance/Odoo.

Safe source inspection identified environment variable names only: CVFLOW_TEST_PASSWORD or PGPASSWORD, CVFLOW_TEST_HOST, CVFLOW_TEST_PORT, CVFLOW_TEST_DATABASE, CVFLOW_TEST_USERNAME. No credential-file content was printed or loaded to prove a password. Presence of a fixture secret source does not prove it matches the current verifier; trust-authenticated historical connections did not challenge it.

Driver compatibility: existing .NET projects reference Npgsql EF PostgreSQL 8.0.0; the local n8n bundled node-postgres package is 8.17.0 and contains SCRAM/SCRAM-PLUS handling. This establishes an appropriate compatibility surface, not a successful current SCRAM round trip. PostgreSQL psql 16 and those client stacks must be tested with fresh connections after the approved reload. [Npgsql's authentication documentation](https://www.npgsql.org/doc/security.html) describes password/SCRAM support.

## 5. Safe role authentication metadata and prerequisites

The server returned only booleans, role attributes, expiry/connection-limit metadata, and a password-format label. No pg_authid password column value or hash was returned.

| Role | LOGIN | SUPERUSER / CREATEDB / CREATEROLE / BYPASSRLS | Password classification | Expiry | Connection limit |
| --- | --- | --- | --- | --- | --- |
| postgres | true | true / true / true / true | NONE | none | unlimited |
| cvflow_test_user | true | false / false / false / false | SCRAM-SHA-256 | none | unlimited |

Only these two non-predefined roles were present. Membership metadata showed only standard pg_monitor memberships in monitoring roles, not memberships for these two users or future automation roles. No automation roles exist. Safe classification did not check password strength or retrieve a verifier for offline testing.

Prerequisites before anyone applies this plan:

1. A trusted operator confirms private access to the **existing** cvflow_test_user credential used by approved test runners. Do not paste it into chat, logs, commands, reports, source, exported JSON, or SQL literals.
2. Confirm all clients intending to remain active can supply that credential and support SCRAM. Inventory any future socket script that currently omits a password. No automatic reset or fallback to trust.
3. Keep postgres without a database password. Verify fresh socket peer recovery first and retain an existing trusted admin session during the edit/reload. Do not require TCP postgres to continue working.
4. Future dedicated test ingress/processor login roles require separately authorized random secrets stored through the approved credential mechanism and SCRAM verifiers. The non-login owner does not need a password. That provisioning remains outside this plan.
5. If the existing credential is unavailable or fails after switching authentication, use peer recovery to roll back the HBA change. A password reset/rotation is a separate approval decision, not part of the minimum remediation. Setting password_encryption now would not convert an existing MD5 verifier; in this cluster the test role is already SCRAM, so no such conversion is needed.

These are execution prerequisites, not reasons to block a reviewable plan. The actual credential correspondence remains unverified and must be a deployment checkpoint.

## 6. Admin recovery access

Fresh read-only peer test executed successfully:

```text
wsl -d Ubuntu-24.04 -u postgres -- psql
  -h /var/run/postgresql -p 55432 -d postgres -X -w
```

An identity-only SELECT returned current_user postgres, client address NULL (socket), and no postgres password present. Explicit socket directory matters: `-h 127.0.0.1` would choose TCP and require password authentication after remediation.

Recovery access relies on already authorized ability to run as the PostgreSQL OS account, and the preserved first peer rule. Trusted OS root/administrators can also restore the HBA file through filesystem access. Do not create a new trust rule or passwordless TCP administrator exception for recovery.

Before any future edit, establish both a fresh working peer connection and authority to restore the original HBA file/ownership. If either cannot be established, do not apply. Do not modify pg_ident mappings or the postgres role.

## 7. Safe edit/reload sequence — proposed, not executed

1. **Separate approval and fresh preflight.** Reconfirm system ID, port, HBA resolved path, full parsed rule list, role format classifications, and expected current HBA hash. If any rule/role/path changed since this report, stop and review the diff. Do not overwrite a newer policy with this three-line excerpt.
2. **Inventory/quiesce clients.** Snapshot safe client identity/address metadata. Ask existing test clients to close connections normally; no running tests should overlap. Preserve the trusted peer-admin session. Newly applied HBA does not authenticate existing sessions again, so any previously trust-authenticated untrusted session must be closed before declaring isolation. Do not indiscriminately terminate backends, restart n8n, or stop the relay. Selective termination, if necessary, needs explicit approval.
3. **Credential readiness.** Confirm the private test credential can be supplied and drivers/endpoints are correct. Do not print or rotate it. Ensure both fresh peer recovery and original-file restore rights.
4. **Backup.** Make an owner-controlled, exact-byte backup of the current HBA file, retaining postgres:postgres and 0640, under a specifically recorded local path. Record source/backup SHA-256 and metadata. Check it is not included as another HBA policy file; the current observed policy has only three rules, but fresh preflight must catch future includes. No backup was made in this task.
5. **Prepare only the approved diff.** Keep first rule unchanged; replace socket trust and IPv4-loopback trust with scram-sha-256. Preserve file metadata and comments. No listener, socket permission, TLS, role, ACL, password, or relay edits. Avoid a partially written candidate file by using an owner-controlled same-filesystem replacement only after the complete file is ready.
6. **Parse before reload.** Query pg_hba_file_rules from the still-open peer admin session. Require no non-null error and the exact ordered policy. This checks the on-disk candidate; it does not apply it. On error restore the backup before attempting reload.
7. **Reload once, without restart.** After separate approval, signal only this identified Linux cluster, preferably by `SELECT pg_reload_conf();` through the existing peer admin session. WSL PostgreSQL follows Linux SIGHUP behavior even though clients run on Windows. A true return value acknowledges signaling, not successful HBA parse/application.
8. **Verify new-connection behavior.** Establish a new peer-admin connection, then run all independent negative/positive auth checks below from new processes/nonpooled connections. Verify metadata/errors and new backend configuration load time, and investigate any sanitized reload diagnostics. Do not dump server logs or query strings that may contain secrets. Behavior tests establish the active policy; pg_hba_file_rules alone is insufficient.
9. **Regression/decision.** Run approved identity-only Npgsql and node-postgres checks through the real Windows relay first. Once those pass, perform separately approved existing fixture regression. If tests fail because the password is wrong, recovery is lost, a relay presents an unexpected source, or a negative probe still succeeds, roll back/review. Do not add broad trust exceptions or alter secrets automatically.
10. **Record evidence and stop.** Record diff/hash, reload event, fresh auth results, role identity, affected clients, and any remaining sessions. Even a successful remediation does not authorize TASK023F.3 database provisioning, workflow publication, or Google integration in this task.

Only future newly established connections use the new policy. A reload preserves old backend sessions and pools. Use `Pooling=false` in standalone Npgsql probes and fresh test-runner processes later, rather than validating reused pooled sessions. Do not restart the user's current n8n process to force a connection refresh.

[HBA ordering, parser inspection, and Linux reload semantics](https://www.postgresql.org/docs/16/auth-pg-hba-conf.html) support this sequence. No reload command or write operation above was executed.

## 8. Independent authentication acceptance tests — NOT EXECUTED

Use psql -X (no startup file), `-w` (never prompt), explicit database/user/host/port, a short connection timeout, and no service/password-file fallback. For negative probes unset PGPASSWORD, PGSERVICE, PGSERVICEFILE and point PGPASSFILE at a known nonexistent test-only path. Do not use /dev/null as a password file: the previous probe produced an unnecessary file-type warning. Use a fresh low-privilege OS client such as runuser -u nobody from an already-authorized administrator launcher; do not change nobody's shell.

Wrong-password tests use an ephemeral random test value privately in memory/process configuration, never a real secret printed in arguments/logs. Correct-password tests use the approved private credential source, never a reported value. Queries are limited to current_database(), current_user, server/client address/port, and safe role metadata. No protected application SELECT is necessary.

| Test | Route/principal | Required result after change |
| --- | --- | --- |
| N1 | Low-privilege WSL OS client -> TCP 127.0.0.1:55432, DB postgres as postgres, no password | Authentication failure, no superuser session. postgres has no verifier |
| N2 | Same TCP route, cvflow_test as cvflow_test_user, no password | SCRAM password required; no session |
| N3 | Same route/user, wrong password | Authentication failure; no fallback to another HBA rule |
| N4 | Unix socket /var/run/postgresql, cvflow_test as cvflow_test_user from nonmatching/low-privilege OS account, no password | Authentication failure. This closes the distinct socket-trust risk |
| N5 | Same socket/user, wrong password | Authentication failure |
| N6 | Unix socket from OS nobody asking for postgres, no password | Peer authentication failure. Verify first-rule precedence; no fall-through to general rule |
| N7 | Windows 127.0.0.1:55432 through existing relay, cvflow_test_user with no password and then wrong password, fresh Npgsql clients | Both fail; no trust bypass through relay |
| N8 | Windows same route requesting postgres without password using fresh node-postgres client | Fail; frontend/relay cannot impersonate admin |
| N9 | WSL ::1:55432 and direct non-loopback address | No matching HBA admission under this proposal. Test only reachable known addresses with identity-only probes; do not change bind/firewall to make them reachable |
| P1 | OS postgres -> explicit Unix socket, no DB password | Fresh successful peer identity query; recovery remains available |
| P2 | WSL IPv4 TCP -> cvflow_test_user with correct private credential | Fresh authenticated identity query returns expected role/database |
| P3 | Windows relay -> same user/database with correct credential, Npgsql Pooling=false | Fresh successful connection, expected port/identity and observed server-side client address |
| P4 | Windows relay -> same user/database with correct credential, installed node-postgres 8.17.0 | Fresh successful connection; future n8n driver surface exercised without workflow publication |
| P5 | Non-postgres Unix-socket client with correct credential | Success as authorized role, verifying socket compatibility without trust |

Fail closed: no-password or wrong-password success is a remediation failure even if positive tests pass. A refused/unreachable network connection does not prove password authentication rejection; distinguish TCP reachability, HBA rejection, driver/TLS errors, and SCRAM failures. Do not create roles/databases merely to run this matrix. Automation test-role auth/permission probes happen only after a separate provisioning authorization.

The admin peer positive check is the only authentication connection executed in this task. Historical trust probes are recorded in the prior implementation report, not rerun here. None of the proposed post-change negative/SCRAM-positive tests have run against a remediated policy.

## 9. Existing-client regression plan — NOT EXECUTED

Start with fresh read-only identity probes using the existing cvflow_test_user credential and exact 55432 endpoint; no fixtures or application data. Preserve TLS settings. Historical Windows sandbox tests had Schannel credential-package failures and succeeded outside the sandbox with unchanged TLS/credentials; if that same environment error recurs, use the established approved execution environment, not SSL downgrade or certificate changes.

After authentication probes pass and **fixture data operations receive separate authorization**, use the existing sequential verification wrapper, with no other test runner active:

```powershell
./scratch/run_task023e_verification.ps1 -Stage Targeted
./scratch/run_task023e_verification.ps1 -Stage Domain
./scratch/run_task023e_verification.ps1 -Stage Application
./scratch/run_task023e_verification.ps1 -Stage Infrastructure
./scratch/run_task023e_verification.ps1 -Stage Api
```

These are future commands, not executions in this task. The wrapper explicitly selects 127.0.0.1:55432, cvflow_test, cvflow_test_user and privately loads the established fixture credential. Do not print its credential source or call database recreation/reset scripts. Existing fixtures may mutate test application data under their established procedures; therefore a read-only remediation-plan task cannot run them now.

Historical expected baseline: targeted 57/57 (38 PostgreSQL-backed plus 19 independent); Domain 75, Application 33, Infrastructure 151, API 202, total **461/461**. Those counts do not prove SCRAM compatibility because the previous HBA accepted trust. Record actual future counts, failures, and authentication categories rather than force the old counts. No production code changed; a fresh build is not required merely to claim this design ready, and none was run. If code changes in a later task, follow normal build gates.

Review any WSL socket maintenance script separately: passwordless non-postgres behavior will intentionally fail. Do not execute legacy `.tmp/fix_pg.sh`; it mutates configuration/passwords and is outside this plan. Do not use an unavailable credential as a reason to restore trust permanently.

## 10. Rollback procedure — proposed only

Rollback scope is the HBA edit/reload, not passwords or privileges (neither is proposed to change):

1. Use the retained trusted peer admin session or a fresh OS-postgres socket connection. If SQL recovery is unavailable, use already-authorized OS filesystem access; do not invent a TCP trust recovery rule.
2. Confirm cluster/system ID and exact resolved target path. Restore the verified pre-change HBA backup byte-for-byte, retaining postgres:postgres and 0640. Record its hash and parsed rule list; validate no syntax errors.
3. Reload only this cluster through peer admin access. Check a fresh peer connection and fresh existing-client behavior. No PostgreSQL, WSL, relay, n8n, firewall, or portproxy restart/change is needed.
4. Record why the attempt failed and keep provisioning/workflow activation blocked. Restoring this original file reopens the known trust impersonation paths; rollback restores availability, not the intended security boundary. Keep the interval bounded and require a new reviewed attempt.
5. Existing sessions are not undone or reauthenticated by rollback either. Inspect identities and close unwanted sessions through separately approved client/connection actions; no global backend termination.

Do not rotate credentials or undo role grants as part of rollback. If the pre-change file hash no longer matches because another administrator changed policy, do not overwrite it blindly: compare/review through the trusted operator. No backup/restore was performed in this task.

## 11. Explicit approval-required operations

This report requests review of a concrete **two-method HBA change**, with the exact ordering in section 1. Applying it requires separate approval for:

- Owner-controlled backup and editing/replacement of `/etc/postgresql/16/main/pg_hba.conf` on the identified WSL PostgreSQL cluster, preserving metadata and the peer recovery rule.
- One targeted reload and, if necessary, the documented exact-file rollback/reload.
- Fresh positive/negative TCP/socket authentication probes using existing private credentials without exposing them.
- Coordinating closure of existing clients/pools. Any forced backend termination, process stop, or n8n restart requires explicit additional approval.
- Running the existing CVFlow test fixtures/regression, including their synthetic application-data mutations, if that validation is desired after the authentication checks.

Not included: ALTER ROLE/password reset, new role/database creation, grant/revoke changes, listener/socket-permission changes, TLS changes, HBA remote/IPv6 expansion, WSL/firewall/portproxy changes, service restart, TASK023F.3 provisioning, workflow publication, or real integrations. If a prerequisite requires any such action, stop for a separate proposal/authorization.

## 12. Evidence limits, learnings, and final status

Verified observations: ordered parsed rules, null parse errors, HBA path/mtime/hash/ownership, TCP/socket bindings, safe password-format and role metadata, existing relay byte-forwarding source, current Windows/WSL relay listeners, installed driver metadata, and a fresh peer admin recovery connection.

Not verified: correctness/strength of the private test password, successful SCRAM exchange on this cluster, packet-by-packet relay selection, post-reload effective policy, negative auth tests, or fresh regression. No configuration alteration was used to obtain those observations. No application records or credential-file contents were read for this task. No password or password hash was returned/printed.

Relevant existing learnings applied: LEARN-001/002/006 distinguish design/static compatibility from executed authentication and regression evidence; LEARN-003 preserves the established Windows/TLS execution recovery rather than proposing an SSL workaround. No new learning entry or AGENT_LEARNINGS.md update.

**READY FOR APPROVAL.** Both TCP and Unix-socket trust are addressed by the proposed change; known admin recovery is preserved. The running cluster remains unchanged. Stop after this report.

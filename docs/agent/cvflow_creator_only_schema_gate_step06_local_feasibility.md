# Schema Gate Step 06 — local WSL catalog-inspection feasibility

Date: 2026-10-04, Asia/Bangkok. Static source/document review only; no execution of WSL, Linux, clients or SQL.

**Recommendation: BLOCKED for execution-readiness.** A local Unix-domain socket is a historically demonstrated route and can avoid both Python relays and Windows forwarding. However, current socket/client/identity/authentication state, exact schema, native query-binding support and bounded client cleanup are not established. Local routing is feasible in principle; this report is not proof that an approved local inspection can run now.

## 1. Local socket evidence and freshness

| Evidence | Finding | Status |
|---|---|---|
| [Authentication plan](D:/CVFlow/docs/agent/task023f3_auth_remediation_plan.md:41), lines 41–44 | Socket directory `/var/run/postgresql`, socket `/var/run/postgresql/.s.PGSQL.55432`, historically observed permissions/directory metadata. | HISTORICAL ONLY; no socket or directory inspection now. |
| [Authentication execution report](D:/CVFlow/docs/agent/task023f3_auth_remediation_execution_report.md:41), pre-change recovery gates | Existing psql socket connection as OS postgres used peer administration. | HISTORICAL ONLY; **not an allowed identity substitute for this proposal**. |
| Same [execution report](D:/CVFlow/docs/agent/task023f3_auth_remediation_execution_report.md:144), rollback checks | Fresh post-rollback OS-nobody socket connection requesting cvflow_test_user succeeded with identity-only SELECTs. | HISTORICAL ONLY; demonstrates a previous non-superuser local route, not credentials or today's access. No runuser/nobody invocation is proposed. |
| [Step 05A](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_step05a_wsl_status.md) | Earlier pg_lsclusters observation reported 16/main online, port 55432, after successful Ubuntu-24.04 initialization. | Prior status evidence; does not establish a current socket, connection, database or role. |
| [Step 05B](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_step05b_relay_status.md) | Earlier Windows queries returned no matching listeners for 55432/55433. | Prior Windows metadata; does not prevent a Linux-local socket route. |

Therefore PostgreSQL 16/main **historically supported** the local socket route. Current availability and physical instance identity remain UNVERIFIED. Selecting the socket directory explicitly would avoid TCP/relay selection; a missing socket must stop the operation, never trigger TCP fallback, alternate port, service startup or relay recovery.

## 2. Existing client and identities

Reviewed sanitized authentication reports and B3/B4 client-protocol documentation. They identify **psql** as a previously used client. The B4 report explicitly distinguishes PostgreSQL source-tag inspection and synthetic protocol checks from installed-client runtime proof.

An exact absolute installed psql path was **NOT FOUND in the reviewed repository report evidence**; client path/current executable provenance is UNVERIFIED. Do not infer `/usr/bin/psql` or `/usr/lib/postgresql/16/bin/psql`, Debian wrapper selection, client patch version or availability. No client discovery command, executable invocation or Linux filesystem access was performed. An operator-confirmed existing client and a reviewed execution/binding adapter are required; no installation or new adapter implementation is authorized here.

| Identity detail | Status / implication |
|---|---|
| Historical database | `cvflow_test`, HISTORICAL ONLY; not verified current or Development. |
| Historical test role | `cvflow_test_user`, HISTORICAL ONLY. Earlier report classified it as an enabled non-superuser login; current role capabilities are unverified. |
| Intended inspection principal | Candidate cvflow_test_user needs explicit operator approval of login/effective-role expectation; historical use is not authorization. |
| Q5 evaluated role | Must be explicitly confirmed. For test-only observation this may be the approved test role, but must not be relabeled the Development application role. |
| Linux launch identity | An existing ordinary Linux user/UID must be explicitly confirmed and approved. Historical OS nobody was launched through runuser and is not a suitable default for the new procedure. |
| Target schema / jobs resolution | UNVERIFIED; neither source's unqualified jobs mapping nor inspection search_path proves the intended schema. |

## 3. No privileged substitution or authentication bypass

A future approved local client must request its **named inspection database login directly**, in the named Ubuntu-24.04 distribution under the approved ordinary Linux identity. Explicit distribution/user selection would avoid undocumented defaults, but is not authorized to execute in this task. No sudo, su, runuser, SET ROLE, OS-postgres launch, postgres database-user substitution, root fallback or borrowed admin session is proposed.

Under historically restored general socket trust, an ordinary Linux user could request cvflow_test_user without proving credential possession. That is technically a connection route, but **not an authenticated identity-isolation proof**. Using that existing policy for a specifically approved metadata session would require explicit acknowledgement; it must not be described as SCRAM success or used to avoid a credential failure/remediation gate. If the operator requires password-authenticated inspection, readiness remains blocked until separately authorized authentication work supplies such evidence; this plan neither changes policy nor suggests a trust exception.

If current local policy instead requires SCRAM, the client must use the existing approved private credential mechanism. No value may appear in arguments, source, SQL, report or output. The earlier execution report records that the then-existing fixture credential failed SCRAM over both TCP and sockets; no later credential-correctness proof is established by this review. Switching transport alone does not repair that mismatch.

If current local policy is peer for the requested role, the approved ordinary OS identity must legitimately satisfy the existing policy. Do not change user/role mapping or impersonate postgres to obtain success. Any authentication failure requires stop, not another identity or bypass path.

### Historical HBA concern

The [authentication execution report](D:/CVFlow/docs/agent/task023f3_auth_remediation_execution_report.md:5), lines 5–7, says the SCRAM remediation was rolled back and general socket trust plus IPv4-loopback TCP trust were restored. Its historical ordered-policy summary at lines 35–37 retained postgres peer before general socket trust. This explains both the socket role-impersonation risk and why peer-admin success is not evidence that the test credential is correct.

These are **report observations**, not current HBA inspection. No HBA file, password verifier, credential or environment value was read. Whether the policy has changed since that record is unknown. A successful local connection under trust verifies only an accepted session identity, not password correctness or authentication isolation. Q0 does not reveal which authentication method matched; do not infer it from success.

## 4. Q0–Q5 safeguards and plan-only correction

The [schema-gate plan](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_plan.md) was narrowly updated as expressly requested in Step 06:

- **Q5 role-only query:** changed `WHERE r.rolname = $2` to `WHERE r.rolname = $1`.
- Clarified statement-local bindings: Q0 none; Q1–Q4 schema as `$1`; Q5 role-only role as `$1`; Q5 privilege query schema as `$1` and role as `$2`.
- Added a note that this is a plan-only correction, not client-validated or executed SQL. No other query text, runtime code or historical report was changed.

Native binding still needs verification. Historical use of psql does not establish that the intended installed version/invocation natively binds these parameterized statements. Do not substitute shell interpolation, psql variable interpolation or concatenated PREPARE/EXECUTE argument strings and call that binding. No psql feature/version support is assumed from source-tag review. If the existing approved client cannot execute the unchanged parameterized catalog statements safely, stop for a separately reviewed client strategy; neither binding adapter implementation nor installation is authorized here.

For a separately approved session, retain all safeguards:

1. Confirm named distro is already running, historical socket directory/port is the approved route, existing client absolute path/provenance, ordinary OS user, inspection database/role and target schema. Stop rather than start infrastructure. No alternative transport fallback.
2. Review client startup behavior and private authentication selection without secret inspection. Disable unreviewed startup scripts through the approved client's supported mechanism; prevent inherited service/host selectors from silently changing the target, without dumping environment values. Do not assume `psql -X` alone isolates all libpq selection or credential mechanisms.
3. Use a dedicated session with a proposed 5s connection deadline and 60s overall deadline, with cancellation/owned-session disposal armed before connect/BEGIN. Exact client support remains a prerequisite. No arbitrary child descendants or global process termination.
4. Begin **READ ONLY, REPEATABLE READ**; apply only transaction-local 5s statement, 1s lock and 30s idle-in-transaction limits. Setup commands must also be bounded by the client deadline. No persistent configuration changes.
5. Q0 first: verify cvflow_test, the explicitly approved login/effective-role pair, approved PostgreSQL major 16, transaction_read_only and isolation. Stop on mismatch. Q0 cannot independently prove physical cluster identity or application search_path; confirmed local route/target evidence remains necessary.
6. Q1–Q5 only after approved prerequisites and prior checks succeed. Bind exact schema/role per statement; require expected relation and column row counts. Query only catalogs/whitelisted built-ins, never jobs/candidate rows, expressions, trigger bodies, verifiers or authentication configuration.
7. Stop on mismatch/error/timeout, missing/incompatible objects, unexpected role/output or unresolved RLS/rule/default/trigger/partition behavior. **Ordinary inheritance remains a documented Q1 coverage gap**; no extra query is automatically added. Record partial evidence as INCONCLUSIVE where appropriate.
8. ROLLBACK even after success; disconnect/dispose in finally. If cancellation/rollback acknowledgement fails, report cleanup uncertainty, close only the owned session/client, and do not claim verified cleanup or stop services. Record bounded test-instance metadata only; no Development verification or successful EF persistence claim.

Unix-domain socket transport does not provide the Windows TCP/TLS validation evidence previously requested. Its local security boundary relies on the actual OS/socket permissions, server identity and PostgreSQL authentication. Do not silently disable a required TCP TLS policy: the operator must explicitly approve the separate local-transport scope and acknowledge that it cannot prove Windows/TLS client compatibility.

## 5. Local prerequisites versus relay recovery risks

| Concern | Local Unix-socket option | Historical relay reuse |
|---|---|---|
| New forwarding/listening process | None required in principle. | Existing Linux Python forwarder would bind 0.0.0.0:55433; Windows wslrelay behavior uncertain. |
| Exposure from proposed action | Does not add a wildcard TCP listener. Existing local trust exposure remains. | Adds the existing wildcard relay bind and possible connections from incoming clients. |
| Long-lived relay ownership/cleanup | Avoided; bounded client/session lifecycle still needs proof. | Linux relay ownership, Windows-to-Linux signal delivery and cleanup remain unresolved. |
| Dependencies | Running named distro/cluster, accessible socket, approved ordinary user, existing absolute client and native binding. | Same infrastructure plus Python/mount/source access, port occupancy and WSL forwarding behavior. |
| Authentication correctness | Unverified; trust success is not password proof. | Likewise unverified; relay source addresses can obscure original clients. |
| Windows endpoint readiness | Not demonstrated and unnecessary for a strictly local observation. | Metadata/reachability/destination still unresolved. |
| Result scope | Only approved local test-instance catalog snapshot. | Only approved test target; neither establishes Development equivalence. |

The local option removes relay exposure/containment work from the inspection dependency chain. It does **not** resolve credential correspondence, authentication isolation, current server/schema identity, catalog completeness or application authorization.

## 6. Recommendation and next approval boundary

**BLOCKED**, rather than GO FOR SEPARATE APPROVAL with guessed prerequisites. Resolve only these non-secret facts first:

- Existing absolute Linux client path/version/provenance and reviewed native parameter-binding/deadline/disposal mechanism.
- Approved ordinary Linux launch user/UID, exact inspection database/login/effective role and Q5 evaluated role; no privileged substitutes.
- Current intended socket directory/port, running-state prerequisite and server identity expectation; exact jobs schema and relevant unqualified resolution.
- Current local-authentication expectation and explicit operator decision whether a trust-accepted, read-only metadata observation is acceptable while authentication isolation remains unresolved. No password-success claim.
- Approved private authentication mechanism if credentials are actually required, startup/selector hygiene and local-transport scope instead of Windows TCP/TLS verification.

After those confirmations, request separate explicit approval for **one bounded local Unix-socket Q0-first catalog-only session in Ubuntu-24.04**, using the existing approved client and ordinary user, direct approved test-role login, corrected statement-local bindings, read-only repeatable-read/local timeout safeguards, rollback/disconnect and no infrastructure start. If fresh OS/client metadata is needed to prepare that approval, request it as its own narrow inspection task; no such checks run here.

No relay recovery, authentication repair, additional sensitive-definition/inheritance queries, application tests, schema changes or Phase 01B are implied. Unknown authentication or failed credentials must not be resolved by sudo/su, OS postgres, trust edits or alternate endpoint.

## 7. Work performed and stop

Static reads covered the existing schema-gate/relay reports, sanitized authentication plan/execution report, B3/B4 review evidence and relevant implementation/security rules. Filename/text searches were limited to repository documentation for known non-secret client-path references. No live HBA, configuration, data directory, credential/secret, connection-string or environment value was accessed.

Created only this new report and made the expressly requested Q5 binding correction/documentation in `docs/agent/cvflow_creator_only_schema_gate_plan.md`. No application/EF/source, database/network/security configuration or historical evidence was changed. No acceptance fixture/client adapter was created.

WSL/Linux commands, client invocations, database connections/SQL, services/relays, network probes, builds/tests/migrations/reset helpers: **not executed**. Local Windows file-inspection commands are the only execution-tool operations. Historical results remain historical. LEARN-001/006 applied: static feasibility and corrected SQL text are not runtime or authentication PASS.

**STOP. No database access is authorized; local inspection remains BLOCKED until its specific prerequisites and separate operator approval are satisfied.**

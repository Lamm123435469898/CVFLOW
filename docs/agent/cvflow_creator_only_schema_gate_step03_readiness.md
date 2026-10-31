# Schema Gate Step 03 — historical test DB inspection readiness

Date: 2026-10-03. Read-only preparation; no database execution.

**Verdict: preparation complete; execution BLOCKED pending confirmations, client/binding review and separate explicit approval.** Proposed scope is the historical integration-test instance, not Development schema verification. No present endpoint availability, authentication, physical schema or runtime acceptance is established.

## A. Confirmed historical target evidence

“Confirmed historical” means a repository record was reviewed, not that the target was verified again.

The [TASK023E verification report](D:/CVFlow/docs/agent/task023e_postgresql_verification_report.md:42), dated 2026-10-01, records Windows endpoint `127.0.0.1:55432`, database `cvflow_test`, user `cvflow_test_user`, PostgreSQL server port 55432 and PostgreSQL 16.15 on Ubuntu (lines 42–51). Its earlier transport observations describe Ubuntu-24.04, cluster 16/main, a WSL Python forwarder and Windows wslrelay (lines 11–22). Those processes and observations are historical only.

The [Step 02 reconciliation](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_step02_reconciliation.md) establishes source-level test-wrapper assignments to that endpoint/database/user, but also documents the shared helper's 5432 fallback when its port variable is absent. Neither a wrapper nor the helper is an approved inspection client; neither may be run to obtain metadata. No fallback is allowed.

The [Step 01 discovery](D:/CVFlow/docs/agent/cvflow_creator_only_dev_db_target_discovery.md) leaves the effective Development database unresolved. The test instance must not be relabeled Development. Canonical [Architecture](D:/CVFlow/docs/source-of-truth/ARCHITECTURE.md:8) targets PostgreSQL 16+; [DDL](D:/CVFlow/docs/source-of-truth/DDL.sql:104) defines unqualified `jobs`, UUID primary-key `id`, and nullable UUID `created_by` at line 123. These definitions do not identify a deployed schema or prove columns exist.

## B. Q0–Q5 static review findings

Reviewed the complete [original schema-gate plan](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_plan.md:30). Drafts were not parsed by a SQL client or executed. Compatibility below is source-level review of PostgreSQL 16 catalog usage, not server proof.

| Draft | Static review | Required interpretation / limit |
|---|---|---|
| Q0, line 55 | Reads database/login/effective-role, version and specifically whitelisted session settings through built-ins; no application relation or secret field. | Compare database, both role identities, PostgreSQL major 16, read-only flag and repeatable-read isolation before continuing. Search_path is the inspection session's. Q0 does not independently prove server instance identity or endpoint routing: approved transport identity must be established separately. |
| Q1, line 71 | Filters catalog namespace by bound schema and relation name `jobs`; returns relation OID/kind, RLS/rule/partition flags and inspection visibility. No unqualified application-table lookup. | Require exactly one intended ordinary table (`r`) for this bounded plan. Zero rows or another kind stops. Partitioned (`p`) or partition-child targets require further review. **Ordinary inheritance is not fully detected:** `relispartition` does not cover traditional inheritance and Q1 does not query `pg_inherits`. No “no inheritance” verdict can follow from Q1 alone. |
| Q2, line 90 | Left joins attributes for exactly `id` and `created_by`; compares exact UUID type, nullability, key/default/identity/generated flags. | If relation exists, require exactly two expected-column rows and both `column_exists=true`. Missing columns yield explicit missing metadata; missing relation yields zero rows. NULL flags are not success. UUID domains are not exact UUID. Canonical id is non-null, single-column PK; creator is nullable with no generated/identity behavior. |
| Q3, line 125 | Reads default/generated function dependency names and flags from catalogs, omitting expressions and bodies; does not invoke referenced functions. | Zero rows may mean no definition, or missing target if prior checks were ignored. Built-in/pinned dependencies can be absent. Names/flags cannot establish expression behavior or trusted UUID generation. Unexpected defaults remain inconclusive; no expression/body inspection is authorized. |
| Q4, line 152 | Reads INSERT/UPDATE trigger structural metadata, including internal/statement triggers; omits arguments, conditions and function bodies. | Zero rows is only “no matching triggers in this snapshot” after Q1/Q2 succeed. Enabled triggers, security-definer flags, RLS/rules or partition/inheritance uncertainty prevent behavioral acceptance. Interpret enabled mode with Q0 replication-role metadata; do not change it. |
| Q5, line 179 | Selected role query returns only oid/name/login/inheritance flags; privilege query scopes role, schema, jobs and two columns to CONNECT/USAGE/SELECT/INSERT/UPDATE predicates. Does not select verifiers, all roles or application rows. | Require exactly one selected role and six privilege rows for two columns × three privileges. Zero/missing rows are not positive privileges. UPDATE flags are informational; denied UPDATE(created_by) does not automatically require a grant. RLS, constraints, triggers and EF write compatibility are not proven. |

All relation identification joins use `pg_catalog.pg_namespace` + `pg_catalog.pg_class` and the bound schema; catalog functions/casts are explicitly pg_catalog-qualified. No draft evaluates a default, executes a trigger, reads candidate/job rows, creates objects or changes privileges. Read-only protection complements the SQL whitelist; it does not replace it.

### Parameter-binding readiness issue

Existing Q1–Q4 use `$1` = schema; Q5 privilege query uses `$1` = schema and `$2` = evaluated effective role. **Q5's separate role-only statement references `$2` without `$1`.** A generic claim that the selected client supports binding is insufficient: unused first-parameter handling/type inference is client/protocol-dependent and has not been verified here. Do not use shell interpolation or psql textual substitution as a substitute for bound parameters.

Smallest proposed clarification for separately approved execution: keep the Q5 role-only SELECT unchanged except replace `WHERE r.rolname = $2` with `WHERE r.rolname = $1`, binding only the confirmed evaluated role for that statement. Q5 privilege query retains its original two parameters. This is a **proposed report-only revision**, not an edit to the original plan or executable script. The operator must approve this exact variant and the client adapter before execution, or provide a reviewed safe binding strategy for the original statement. No unreviewed automatic rewriting is permitted.

### Compatibility and completeness

The referenced catalog fields (`attidentity`, `attgenerated`, relation/trigger flags) and built-in privilege predicates are consistent with the intended PostgreSQL 16 catalog layout on static inspection. This is not compilation, successful SQL execution or proof of installed version. Stop if Q0 does not report the specifically approved major version; architecture's “16+” is not permission to adapt queries silently.

The drafts deliberately omit expressions, policy definitions, function bodies and application-row behavior. Existing Q1–Q5 cannot independently establish ordinary-inheritance absence. With only this whitelist, record that uncertainty and retain compatibility acceptance INCONCLUSIVE unless separately approved evidence resolves it. A bounded inheritance catalog supplement would require explicit query review/approval; none is added or authorized here. Runtime creator persistence and resource authorization remain outside scope even if all metadata appears compatible.

## C. Unresolved operator confirmations

All boxes must be resolved before any execution approval becomes concrete. Do not provide credential values, connection strings or environment dumps.

- [ ] Confirm this is **test-instance inspection only**: current intended endpoint `127.0.0.1:55432`, database `cvflow_test`, and expected existing server/cluster identity. Confirm the approved relay route actually leads to that instance; historical database-name equality alone is insufficient.
- [ ] Name the exact intended schema containing `jobs`; confirm relevant test-client unqualified jobs/search_path resolution. `public` is not inferred. A different inspection principal's search_path cannot establish the test client's resolution.
- [ ] Name inspection login and expected effective role. Historical `cvflow_test_user` is a candidate, not current approval. Name the separate evaluated role for Q5 and its existing role mechanism. No superuser substitution, impersonation or SET ROLE.
- [ ] Identify the existing private authentication mechanism by name only; confirm it is usable without credential repair, reading/exporting secrets or exposing them in arguments/output. Trust authentication, if present, would not demonstrate password correctness; this task does not test or alter authentication policy.
- [ ] Specify exact TLS mode and expected certificate/hostname validation. Do not infer settings from the historical TLS incident or weaken TLS to make inspection work. Whether TLS validation can induce ancillary network access must be accounted for in the future client's approved network boundary.
- [ ] Name the existing approved SQL client/library and absolute path; review startup behavior, startup-script suppression, native parameter binding, error redaction, connection/statement cancellation and disposal. Client availability and adapter implementation remain unverified; no tool installation or discovery by launch is included.
- [ ] Confirm transport is already available and requires **no WSL, relay, service, API or Docker startup**. No probe is authorized now. If a chosen client would launch WSL to reach psql, that process route is outside this proposed Windows-endpoint session and needs separate approval.
- [ ] Confirm expected PostgreSQL major 16, expected inspection identities, approved schema and Q5 role; approve either the exact Q5 role-only variant above or a reviewed original-statement binding strategy.
- [ ] Acknowledge the inheritance/default/trigger/RLS limits: partial evidence can be collected without treating unresolved behavior as compatibility acceptance. No inheritance supplement or sensitive-definition review is automatically included.

## D. Exact proposed read-only execution boundary

### Sequence for a separately authorized session

1. Resolve every confirmation, record the exact query texts/binding choice, client and private authentication mechanism. Do not use test wrappers, resets, provisioning, ORM startup or application startup as a connection path. Set client-side deadline/cancellation before connecting so connection, BEGIN and setup are bounded too.
2. Open **one** dedicated session to the confirmed Windows endpoint and database, with the named inspection principal and approved TLS policy. Proposed connection timeout: 5s; no retry/fallback. This future connection is itself a separately approved network/database operation, not permission for unrelated probes or recovery.
3. Begin `BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY;`. Set only transaction-local `statement_timeout='5s'`, `lock_timeout='1s'`, `idle_in_transaction_session_timeout='30s'`. Enforce a 60s overall session budget and client-side per-command cancellation; setup statements are not exempt from the client deadline.
4. Run Q0 first. If database, login/effective role, major version, transaction read-only/isolation or expected session state mismatches, perform cleanup immediately. Never continue Q1–Q5 after a failed identity check.
5. Bind the confirmed schema for Q1. Require one intended ordinary relation, then Q2's two existing compatible columns. Stop on missing/incompatible metadata; never search other schemas/databases for a replacement. Run Q3–Q4 only after those checks. If unexpected behavior appears, record sanitized structural evidence and stop as INCONCLUSIVE/BLOCKED. Do not inspect definitions to resolve it automatically.
6. Run both Q5 statements only with the approved binding strategy, confirmed evaluated role and prior successful relation/column checks. Treat catalog privileges as flags, not an instruction to write or grant privileges. Inheritance uncertainty remains explicit even if the whitelist completes.
7. ROLLBACK on success as well as failure, then disconnect/dispose in a finally path. Record target/session identity, metadata/status, evidence time and cleanup result only. Report “test-instance metadata observed” with limitations; never report Development schema verified or successful creator persistence.

### Concise operator approval template — currently incomplete

> I approve **one test-instance metadata session only**, endpoint **127.0.0.1:55432**, database **cvflow_test**, expected server/cluster **[confirmed identity]**, PostgreSQL major **16**. Target schema **[exact schema]**, expected unqualified jobs resolution **[confirmed behavior]**. Inspection login **[name]**, effective role **[name]**, Q5 evaluated role **[name]**. Existing client **[absolute path/library and reviewed adapter]**, private authentication mechanism **[name only]**, TLS/certificate policy **[exact policy]**, already available transport **[confirmed route]**. Approve the original Q0–Q4 and Q5 privilege query plus **[original Q5 role binding strategy OR the exact role-only $2→$1 variant above]**. Require read-only repeatable-read transaction, transaction-local 5s statement/1s lock/30s idle limits, 5s connection limit, 60s overall budget, native bound parameters, stop-on-error, sanitized output, ROLLBACK and disconnect. No application-row reads/writes, role switching, schema changes, tests/resets, infrastructure startup, authentication repair, fallback endpoint, sensitive-definition reads or Phase 01B work. Unresolved inheritance/behavior means INCONCLUSIVE, not schema acceptance; results apply to this test instance only.

Blank placeholders mean approval is not execution-ready. Historical role or endpoint records do not fill them automatically. No executable client command is supplied without a reviewed concrete client/adapter.

## E. Stop conditions and rollback procedure

Before connection: stop for unresolved target/schema/principal/TLS/client/binding, unavailable transport, a path requiring service/WSL launch, or secret handling outside the existing approved mechanism. No probing or repair follows.

During a future approved session: stop on mismatch, SQL/permission/authentication error, timeout, unexpected row count or version, missing/incompatible relation/columns, role ambiguity, RLS/rules/partition/trigger/default concerns, unexpected output or failed read-only safeguards. Do not retry another role, port or database. Do not mistake a zero-row dependency/trigger result for proof of harmless behavior.

On stop or deadline, cancel only the owned inspection command/session through the approved client, issue ROLLBACK if the connection remains usable, and disconnect/dispose. If rollback acknowledgement is unavailable, report **cleanup acknowledgement UNVERIFIED** and close the owned connection; do not claim successful rollback or kill unrelated sessions/services. PostgreSQL session termination discards its open transaction, but successful disposal/termination must not be invented. Do not attempt global termination, restart or privileged recovery. No persistent mutation is intended, so there is no schema/credential rollback to perform.

Read-only/repeatable-read evidence is bounded and does not guarantee future schema stability. Concurrent schema changes or inconsistent catalog evidence retain BLOCKED; no locks on application tables or new monitoring queries are authorized to compensate.

## F. Boundaries and evidence

Reviewed the required reports, canonical Architecture/DDL, implementation rules, master-prompt security/verification rules and relevant learnings. Only this new report was created. Original SQL plan, application/source/configuration, historical evidence, EF mappings, migrations, credentials, HBA, roles and database objects were not changed.

Database connections: **0**. SQL executions: **0**. Network/socket probes: **0**. WSL/Docker/API/relay/PostgreSQL/service operations: **0**. Builds/tests/reset helpers: **not run**. No passwords, tokens, resolved connection strings, environment-variable values, secret stores, verifiers or authentication files were accessed or displayed. Local document inspection used the provided Windows shell tool; no application, database client or infrastructure child process was launched.

LEARN-001: preparation is not runtime PASS. LEARN-006: catalog compatibility review/historical results are not executed PostgreSQL verification. LEARN-007: mutation/reset fixtures remain excluded rather than being used to establish inspection readiness.

**STOP. No connection or SQL execution is authorized by this report; await a separate, complete operator approval. Test results cannot establish Development schema readiness.**

# Creator-only authorization — physical-schema gate plan

Date: 2026-10-03. Mode: report-only; **no database connection or SQL execution**.

**Verdict: PLAN PREPARED; PHYSICAL SCHEMA UNVERIFIED.** This document is the sole created file. No source/test edit, process/service launch for verification, WSL, network probe, credential access, application-row read, migration, provisioning or Phase 01B work occurred. Queries below are drafts for separately approved execution, not executed evidence or PostgreSQL syntax/runtime acceptance.

## 1. Connection mechanism and unresolved target

Read the [Phase 00 contract](D:/CVFlow/docs/agent/cvflow_creator_only_phase00_contract.md), [Phase 01A report](D:/CVFlow/docs/agent/cvflow_creator_only_phase01a_implementation.md), relevant canonical DDL/configuration code and implementation rules.

[Program.cs:24](D:/CVFlow/src/CVFlow.Api/Program.cs:24) obtains `builder.Configuration.GetConnectionString("DefaultConnection")`, i.e. the `ConnectionStrings:DefaultConnection` key. [Infrastructure DI:14](D:/CVFlow/src/CVFlow.Infrastructure/DependencyInjection.cs:14) builds one NpgsqlDataSource from that string and supplies it to EF Core UseNpgsql. The source contains no separately selected application database role for each recruiter. Recruiter JWT identity and PostgreSQL login identity are different boundaries.

Configuration-file **names/existence only** were inspected: `D:\CVFlow\src\CVFlow.Api\appsettings.json`, `appsettings.Development.json`, and `Properties\launchSettings.json`. Their contents were not opened. No environment values, connection string, secret store, pgpass file or test credential helper content was read. API csproj has no UserSecretsId declaration. `WebApplication.CreateBuilder(args)` uses standard configuration initialization; the conventional environment key is `ConnectionStrings__DefaultConnection`, but its presence/value or effective precedence selection was **not inspected**. Environment, command-line overrides and the selected host configuration remain operator facts to confirm, not inferred secrets to retrieve.

[JobConfiguration:12](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Configurations/JobConfiguration.cs:12) maps unqualified `jobs`. Canonical [DDL:104](D:/CVFlow/docs/source-of-truth/DDL.sql:104) also creates unqualified jobs, with `id UUID PRIMARY KEY` and nullable `created_by UUID` at line 123. These sources do not prove that the deployed relation is in `public`, that the column exists there, or what search_path the application uses. No migration/DDL execution is proposed.

| Detail requiring operator confirmation | Required answer before connection |
|---|---|
| Environment and configuration source | Which API instance/environment the gate supports, and which existing approved source supplies DefaultConnection; **name only**, no credential value. |
| Target endpoint | Exact approved host/address or socket, port, existing relay path if any, TLS expectations, and confirmation that connecting does not require launching WSL/services/forwarders. No port 5432 or alternate database fallback. |
| Physical database | Exact database name matching the intended API target; production/shared versus isolated test status. Do not assume the historically used `cvflow_test` is the API target. |
| Schema/relation | Exact schema containing the intended jobs table and application search_path/unqualified-resolution behavior. Do not assume public. |
| PostgreSQL version | Actual server major version; canonical DDL targets PostgreSQL 16+. Drafts here target that catalog layout. |
| Application principal | Actual login role and effective role used by the API, including any pre-existing role-switch/inheritance behavior. Do not assume `cvflow_test_user` or postgres. |
| Inspection principal | The approved metadata-session role, whether it is the application login itself or another existing role, and the existing private credential mechanism. No new roles, grants, impersonation or SET ROLE. |
| Tool/session | Existing approved client and path, private authentication mechanism, startup behavior, timeout controls and sanitized output handling. No tool discovery by launching it, installation or credential handoff implementation in this task. |

All endpoint/database/schema/principal details above remain **UNRESOLVED — OPERATOR CONFIRMATION REQUIRED**. Operator approval of business policy does not authorize a database connection. A trust-authenticated connection, if that is the current cluster configuration, would not establish password correctness; this gate does not diagnose or repair authentication.

## 2. Separately approved session safeguards

Use a dedicated, bounded metadata session through the confirmed existing path/client. Do not start the API, workers, a test wrapper, an ORM initialization routine or a provisioning script. Use the operator's existing private credential mechanism without printing/copying passwords, secret-bearing arguments, URLs, connection strings or logs. Do not load credential files for this report or request their contents.

Before connecting, review the chosen client's behavior: suppress unreviewed startup scripts/automatic commands, avoid connection-string output, require stop-on-error, set a bounded connection timeout (proposed **5 seconds**, subject to the approved client), and provide cancellation/cleanup of this session only. Do not retry against another endpoint or start stopped infrastructure. Client startup role changes or SQL can invalidate the plan; stop until reviewed. No SET ROLE or security-policy change is included.

After connection, before catalog inspection:

```sql
BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY;
SET LOCAL statement_timeout = '5s';
SET LOCAL lock_timeout = '1s';
SET LOCAL idle_in_transaction_session_timeout = '30s';
```

These are **transaction-local** future safeguards, not configuration changes made now. Proposed wall-clock budget for the entire transaction: **60 seconds**, enforced by the approved client/operator; cancel and ROLLBACK on deadline. End even successful inspection with `ROLLBACK`. Disconnect/dispose the session in a finally/cleanup path. No COMMIT, application statement, DDL, lock on jobs, EXPLAIN ANALYZE, function-body execution or privilege mutation is included.

Use only the fixed catalog queries below, parameterized with confirmed non-secret schema/role names. `$1` and `$2` are **bound SQL parameters**, not psql textual substitution or shell interpolation. Review the chosen client's parameter support before approval. Do not place a password in any SQL parameter or use string-built SQL.

Stop on an error, timeout, unexpected database/role/version, non-read-only transaction, multiple/missing intended targets, unsuitable table kind, ambiguous application search_path, or unreviewed policy/trigger behavior. Do not suppress an error and mark the gate satisfied. Repeatable-read catalog observations describe a bounded snapshot; they do not prevent future schema/role changes or prove deployment-time compatibility indefinitely.

## 3. Draft metadata-only queries

Parameters are statement-local: Q1–Q4 use `$1` = confirmed target schema name; the Q5 role-only statement uses `$1` = confirmed application **effective database role name**; the Q5 privilege statement uses `$1` = confirmed target schema and `$2` = confirmed application effective role. Q0 has no bound parameters. Each query is executed separately in the same approved read-only transaction. No placeholder is assigned a guessed value here. All catalog relations/functions are explicitly pg_catalog-qualified. Do not execute DDL.sql: it contains extension/table creation and is not a read-only inspection script.

### Q0 — Confirm session/database identity before proceeding

```sql
SELECT pg_catalog.current_database() AS database_name,
       session_user AS inspection_login,
       current_user AS inspection_effective_role,
       pg_catalog.current_setting('server_version_num') AS server_version_num,
       pg_catalog.current_setting('transaction_read_only') AS transaction_read_only,
       pg_catalog.current_setting('transaction_isolation') AS transaction_isolation,
       pg_catalog.current_setting('search_path') AS inspection_search_path,
       pg_catalog.current_schema() AS inspection_current_schema,
       pg_catalog.current_setting('session_replication_role') AS replication_role;
```

These specifically whitelisted settings are identity/session metadata, not credential/environment dumps. Do not run SHOW ALL or enumerate configuration/environment values. If the inspection session is not the application session, its search_path/current_schema does **not** establish the API's resolution behavior. Confirm the application context separately through approved metadata evidence; do not assume identical defaults.

### Q1 — Resolve only the approved schema/table

```sql
SELECT n.oid AS schema_oid, n.nspname AS schema_name,
       c.oid AS relation_oid, c.relname AS relation_name,
       c.relkind, c.relpersistence,
       c.relrowsecurity AS row_security_enabled,
       c.relforcerowsecurity AS row_security_forced,
       c.relhasrules AS has_rewrite_rules,
       c.relispartition AS is_partition,
       pg_catalog.pg_get_userbyid(c.relowner) AS relation_owner,
       pg_catalog.pg_table_is_visible(c.oid) AS visible_in_inspection_search_path
FROM pg_catalog.pg_namespace AS n
JOIN pg_catalog.pg_class AS c ON c.relnamespace = n.oid
WHERE n.nspname = $1 AND c.relname = 'jobs';
```

Expected exactly one intended ordinary (`r`) or partitioned (`p`) table. Other kinds, inheritance/partition arrangements or rewrite/RLS behavior require review rather than silent acceptance. Visibility here is for this inspection session only. Record relation OID/schema/database with evidence time; do not query other schemas or application records to locate a convenient replacement target.

### Q2 — Two-column existence/type/nullability/default/generated flags

```sql
SELECT wanted.column_name, c.oid AS relation_oid,
       a.attnum, (a.attnum IS NOT NULL) AS column_exists,
       tn.nspname AS type_schema, t.typname AS type_name,
       (a.atttypid = 'pg_catalog.uuid'::pg_catalog.regtype) AS exact_uuid_type,
       a.attnotnull AS not_null,
       a.atthasdef AS catalog_has_default,
       (ad.oid IS NOT NULL) AS default_or_generation_entry_present,
       a.attidentity AS identity_mode,
       a.attgenerated AS generated_mode,
       EXISTS (
           SELECT 1 FROM pg_catalog.pg_constraint AS k
           WHERE k.conrelid = c.oid AND k.contype = 'p'
             AND k.conkey = ARRAY[a.attnum]
       ) AS single_column_primary_key
FROM (VALUES ('id'), ('created_by')) AS wanted(column_name)
CROSS JOIN pg_catalog.pg_namespace AS n
JOIN pg_catalog.pg_class AS c ON c.relnamespace = n.oid
LEFT JOIN pg_catalog.pg_attribute AS a
  ON a.attrelid = c.oid AND a.attname = wanted.column_name
 AND a.attnum > 0 AND NOT a.attisdropped
LEFT JOIN pg_catalog.pg_type AS t ON t.oid = a.atttypid
LEFT JOIN pg_catalog.pg_namespace AS tn ON tn.oid = t.typnamespace
LEFT JOIN pg_catalog.pg_attrdef AS ad
  ON ad.adrelid = a.attrelid AND ad.adnum = a.attnum
WHERE n.nspname = $1 AND c.relname = 'jobs'
ORDER BY wanted.column_name;
```

Missing-column rows are explicit if the target exists. Expect id present/exact UUID/not-null/single-column PK; creator present/exact UUID/nullable, without identity/generated behavior for normal explicit insert mapping. A UUID domain is not silently treated as exact UUID: report the discrepancy and review its constraints separately. Absence of target yields zero rows and is a stop, not two successful columns.

This query deliberately does not render `adbin` or evaluate default expressions. An explicit creator value ordinarily bypasses an ordinary omitted-column default, but generated behavior/triggers can conflict with that assumption. Canonical id default is UUID generation and creator has no default; physical discrepancies are recorded, not corrected.

### Q3 — Default/generated function dependencies, without expressions or execution

```sql
SELECT a.attname AS column_name, ad.oid AS definition_oid,
       pn.nspname AS referenced_function_schema,
       p.proname AS referenced_function_name,
       p.prosecdef AS security_definer,
       p.provolatile AS volatility
FROM pg_catalog.pg_namespace AS n
JOIN pg_catalog.pg_class AS c ON c.relnamespace = n.oid
JOIN pg_catalog.pg_attribute AS a
  ON a.attrelid = c.oid AND a.attnum > 0 AND NOT a.attisdropped
JOIN pg_catalog.pg_attrdef AS ad
  ON ad.adrelid = a.attrelid AND ad.adnum = a.attnum
LEFT JOIN pg_catalog.pg_depend AS d
  ON d.classid = 'pg_catalog.pg_attrdef'::pg_catalog.regclass
 AND d.objid = ad.oid
 AND d.refclassid = 'pg_catalog.pg_proc'::pg_catalog.regclass
LEFT JOIN pg_catalog.pg_proc AS p ON p.oid = d.refobjid
LEFT JOIN pg_catalog.pg_namespace AS pn ON pn.oid = p.pronamespace
WHERE n.nspname = $1 AND c.relname = 'jobs'
  AND a.attname IN ('id', 'created_by')
ORDER BY a.attname, pn.nspname, p.proname;
```

Function names/flags are metadata, not a behavioral verdict. Built-in/pinned dependencies may not all be represented; no listed dependency does not prove a constant or harmless default. Do not print pg_get_expr output, source, argument values or invoke a function to inspect its behavior. Unexpected/default-generated evidence stays **INCONCLUSIVE** until a separately approved sensitive-definition review can establish compatibility. Do not infer that any function named like UUID generation is trusted solely from its name.

### Q4 — INSERT/UPDATE triggers and structural behavior flags

```sql
SELECT tr.oid AS trigger_oid, tr.tgname AS trigger_name,
       tr.tgenabled AS enabled_mode, tr.tgisinternal AS internal_trigger,
       ((tr.tgtype::integer & 1) <> 0) AS row_trigger,
       ((tr.tgtype::integer & 2) <> 0) AS before_trigger,
       ((tr.tgtype::integer & 64) <> 0) AS instead_of_trigger,
       ((tr.tgtype::integer & 4) <> 0) AS fires_on_insert,
       ((tr.tgtype::integer & 16) <> 0) AS fires_on_update,
       tr.tgattr::text AS update_column_numbers,
       (tr.tgqual IS NOT NULL) AS has_when_condition,
       pn.nspname AS function_schema, p.proname AS function_name,
       p.prosecdef AS security_definer,
       tr.tgdeferrable, tr.tginitdeferred
FROM pg_catalog.pg_namespace AS n
JOIN pg_catalog.pg_class AS c ON c.relnamespace = n.oid
JOIN pg_catalog.pg_trigger AS tr ON tr.tgrelid = c.oid
JOIN pg_catalog.pg_proc AS p ON p.oid = tr.tgfoid
JOIN pg_catalog.pg_namespace AS pn ON pn.oid = p.pronamespace
WHERE n.nspname = $1 AND c.relname = 'jobs'
  AND ((tr.tgtype::integer & 4) <> 0 OR (tr.tgtype::integer & 16) <> 0)
ORDER BY tr.tgname;
```

Inspect all INSERT/UPDATE triggers, including statement-level and internal ones; a trigger need not be declared UPDATE OF created_by to change it. The numeric update-column list can be compared with Q2 attnum without reading application IDs. O/D/R/A enabled modes must be interpreted against the actual session replication role; do not change it. Conditions, trigger arguments and function/trigger definitions are deliberately omitted because they may contain sensitive literals. Enabled application write triggers, security-definer behavior, table rewrite rules or partition child triggers require a bounded further-review plan; this query alone cannot prove creator preservation. If jobs is partitioned/inherited, this single-relation plan is insufficient: stop rather than enumerate unrelated relations or approve writes from incomplete evidence.

### Q5 — Confirm the named application principal and catalog privileges

```sql
SELECT r.oid AS application_role_oid, r.rolname AS application_role,
       r.rolcanlogin AS can_login, r.rolinherit AS inherits_privileges
FROM pg_catalog.pg_roles AS r
WHERE r.rolname = $1;
```

For this role-only statement bind only the confirmed role name as `$1`; it does not take a schema parameter. This corrects the former unused-first-parameter mismatch; the privilege statement below retains its schema/role pair. This plan-only correction was authorized in Step 06 on 2026-10-04 and has not been executed or client-validated. Only this selected role's non-secret identity/capability fields are returned. Never select rolpassword, pg_authid, verifiers or all roles. A non-login effective role can be legitimate only if the operator confirms the application's pre-existing role mechanism; this gate will not SET ROLE to test it.

```sql
SELECT r.rolname AS application_role, n.nspname AS schema_name,
       c.oid AS relation_oid, a.attname AS column_name,
       requested.privilege,
       pg_catalog.has_database_privilege(
           r.oid, pg_catalog.current_database(), 'CONNECT') AS database_connect,
       pg_catalog.has_schema_privilege(r.oid, n.oid, 'USAGE') AS schema_usage,
       pg_catalog.has_column_privilege(
           r.oid, c.oid, a.attnum, requested.privilege) AS effective_column_privilege
FROM pg_catalog.pg_roles AS r
CROSS JOIN pg_catalog.pg_namespace AS n
JOIN pg_catalog.pg_class AS c ON c.relnamespace = n.oid
JOIN pg_catalog.pg_attribute AS a
  ON a.attrelid = c.oid AND a.attnum > 0 AND NOT a.attisdropped
CROSS JOIN (VALUES ('SELECT'), ('INSERT'), ('UPDATE')) AS requested(privilege)
WHERE r.rolname = $2 AND n.nspname = $1 AND c.relname = 'jobs'
  AND a.attname IN ('id', 'created_by')
ORDER BY a.attname, requested.privilege;
```

Q5 requires confirmed role/schema/columns from prior results; zero rows does not mean true privileges. These built-in privilege predicates account for effective ACL permissions, including applicable table-level/inherited/PUBLIC rights. They do not query jobs rows, issue INSERT/UPDATE or require SET ROLE.

SELECT on creator/id supports future metadata reads; INSERT supports explicit creation attribution. UPDATE applicability depends on the eventual EF write shape. No ownership-transfer operation is approved. If a blanket entity update would unnecessarily send created_by, prefer a separately reviewed mapping/write-shape solution that preserves creator; do not automatically request/grant UPDATE(created_by). A denied privilege must be reported, not repaired. Other job columns required by existing operations are outside this two-column gate.

End the transaction regardless of successful results:

```sql
ROLLBACK;
```

## 4. What these observations do and do not establish

Catalog column/privilege results can establish a **physical compatibility observation for a named role and snapshot**. They do not demonstrate:

- Successful password authentication, correct application configuration selection or existing relay/TLS correctness.
- Recruiter creator-only authorization, object isolation, cross-job candidate protection or Admin behavior: those are application checks still not wired.
- Successful EF INSERT/UPDATE, SQL translation, trigger behavior, RLS policy satisfaction, constraints on actual values or creator round-trip preservation.
- Whether current role inheritance/SET ROLE/defaults in the API match the inspection session, unless independently confirmed.
- Race-free or permanent compatibility after schema/privilege changes.

`has_column_privilege` true does not bypass RLS, trigger exceptions, read-only session restrictions or other runtime constraints. Inspection is READ ONLY deliberately, so actual writes are prohibited even when catalog predicates report write privileges. RLS/rewrite flags or unreviewed write triggers are reasons to retain **INCONCLUSIVE/BLOCKED**, not reasons to disable safeguards. The plan avoids pg_policy expressions and function bodies; any further sensitive-definition inspection needs explicit approval and sanitized output design.

## 5. Gate outcome and incompatibility handling

| Future observation | Required action |
|---|---|
| Correct target, ordinary intended table, exact UUID id/creator, compatible nullability and privileges, no unresolved generated/trigger/rule/RLS behavior | Record metadata evidence and time. Recommend whether existing-column mapping can proceed **subject to separate Phase 01B approval**; do not claim successful persistence. |
| Missing jobs or creator, incompatible type/nullability/identity/generated behavior, wrong schema/resolution or unknown application role | **BLOCKED.** Stop/ROLLBACK/disconnect. Prepare a separate remediation proposal; no migration, DDL, role grant or backfill automatically follows. |
| Unexpected default, trigger, rewrite rule, partition/inheritance or RLS evidence | **INCONCLUSIVE/BLOCKED.** Request separately scoped metadata/definition analysis without invoking behavior or exposing sensitive literals. No automatic schema PASS. |
| Permission denied, timeout, endpoint unavailable or session identity mismatch | **BLOCKED.** Preserve sanitized category/evidence only. Do not elevate, switch to postgres, start WSL/services, change networking, retry another database or repair credentials. |

Any proposal to add/alter a column, change default/trigger/privileges, backfill creators, alter authentication or run persistence tests requires its own review and authorization. Creator-null legacy jobs remain Admin-only; no inferred ownership assignment is permitted. This gate must not become a provisioning run.

## 6. Exact approval checklist before any connection

The operator must explicitly authorize the metadata execution as a **separate task** and confirm:

- [ ] API environment/configuration-source name and exact intended database, schema and jobs relation.
- [ ] Exact endpoint/port/transport/TLS expectations and an already available path requiring no WSL, relay, service or network-configuration changes; no fallback.
- [ ] Application login/effective role, inspection login/effective role, and known existing role/search_path behavior. All unresolved role/target details above resolved; no passwords supplied in chat/report.
- [ ] Existing approved client/tool and private credential mechanism, reviewed startup behavior, parameter binding and sanitized error/output handling. No credential-file content, environment dump, verifier or secret-bearing process arguments.
- [ ] Permission for **one bounded metadata-only session**, PostgreSQL 16-compatible catalogs, transaction READ ONLY, local 5s statement/1s lock/30s idle timeouts, 60s overall budget and rollback/disconnect cleanup.
- [ ] Exact Q0–Q5 whitelist and schema/role bound parameters. No app-table SELECT, default evaluation, trigger/function body invocation, SET ROLE, migrations, resets or provisioning.
- [ ] Immediate stop on mismatch/error/unavailable infrastructure or unsupported catalog/behavior; no automatic expansion to other tables, roles or privileged clients.
- [ ] Output limited to approved schema/column/role identities, structural flags, categorical privileges and sanitized result status. No raw defaults, condition/argument text, function source or secrets.
- [ ] Acknowledgment that schema evidence does not authorize Phase 01B source work or database-writing tests; those remain separately gated.

No connection command is provided with a guessed endpoint, role or credential. The future client invocation can be made concrete only after these non-secret target/mechanism confirmations and its execution authorization.

## Verification and learning boundary

SQL/query execution: **0**. Tests/build/runtime verification: **not executed**. Target/schema/principal facts: **UNVERIFIED; operator confirmation required**. Draft SQL has not been compiled or executed against a server; version-specific compatibility must be checked within the separately approved gate and failure must stop execution.

LEARN-001/LEARN-002: source/design preparation is not physical or security PASS. LEARN-006: historical tests cannot replace actual metadata/persistence evidence. No new learning candidate; no learning/rule/historical report changed.

**STOP. Phase 01B has not begun.**

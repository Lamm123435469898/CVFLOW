# Milestone 12 — Development database bootstrap plan

Date: 2026-10-05. Workspace: `D:\CVFlow`. Planning complete; execution not authorized. Canonical initialization proposal **READY FOR APPROVAL**, subject to the prerequisites below. This is not physical-schema or runtime acceptance.

## 1. Decisions and evidence boundary

The operator confirms PostgreSQL is hosted in WSL, remembers creating `cvflow_test`, wants a separate Development database, approves **the proposed name `cvflow_dev`**, and requires preservation of `cvflow_test`. This neither proves database existence/nonexistence nor authorizes creation, SQL, credentials, configuration, source changes or execution.

| Purpose | Intended database | Current evidence |
|---|---|---|
| Development | `cvflow_dev` | Operator-selected future target; existence, schema and runtime selection UNVERIFIED. |
| Integration tests | `cvflow_test` | Existing documented fixture target; current existence/state and exclusive use UNVERIFIED. Preserve it. |

All twelve required documents existed. Relevant project rules, Architecture, canonical DDL, database recovery/reconciliation, Milestone 10/11 handoffs and Phase 00 contract were reviewed. Current bootstrap, Job entity/mapping/service, metadata interface and authorizer were inspected. Source text is current evidence; historical reports are not fresh execution evidence. No secret-bearing configuration was opened.

## 2. Existing instance: assumptions versus facts

Historical reports identify Ubuntu-24.04, PostgreSQL 16/main, port 55432, PostgreSQL 16.15, test login `cvflow_test_user`, and Windows/WSL forwarding mechanisms. Step 07 contains operator socket/client observations. Milestone 11 records a failed Windows distribution listing (exit -1), not an accepted current state. None establishes today's cluster availability, database inventory, endpoint, role or Development settings. This milestone made no OS/network/database observation.

Use that existing instance only after separately approved confirmation. Do not repair or start stopped infrastructure, recover relays, choose an alternative instance, or fall back to port 5432. A local socket path could avoid relays only after ordinary Linux identity, approved client, local authentication and existing runtime prerequisites are confirmed. Historical client availability is not current proof.

## 3. Canonical initialization contract

Authority: [DDL.sql](D:/CVFlow/docs/source-of-truth/DDL.sql:41), [Architecture database section](D:/CVFlow/docs/source-of-truth/ARCHITECTURE.md:977). The actual DDL body defines **17 tables**, despite older header/core-table counts:

`users`, `jobs`, `job_requirements`, `candidates`, `resumes`, `resume_embeddings`, `screening_runs`, `candidate_screening_results`, `match_evidence`, `candidate_requirement_evaluations`, `candidate_decisions`, `interviews`, `interview_slots`, `ai_processing_jobs`, `interview_outbox`, `processed_webhook_events`, `audit_logs`.

The script starts its own transaction at line 41 and commits at 975. It creates extensions at 47–48, tables, constraints and indexes. Inspection found no database/role/schema creation, GRANT/REVOKE, ALTER/DROP/TRUNCATE, application-row writes, seed statements, triggers or external script execution. It is schema-changing SQL and therefore still needs separate execution approval. `IF NOT EXISTS` does not certify an existing object's definition or make re-execution safe.

Dependencies: installed `pgcrypto` and `vector` extension support, `gen_random_uuid()`, `vector(768)` and HNSW `vector_cosine_ops` index support (DDL:298/860). Architecture explicitly requires no uuid-ossp. Historical extension versions are not today's installation/privilege evidence. If either extension is unavailable or installation requires unapproved privileges, STOP; no package installation or automatic escalation.

The DDL uses unqualified names and sets no search_path. The minimum proposal is the standard **`public` schema**, explicitly approved and verified as the creation/resolution schema. Require a bounded bootstrap session search_path of `public`, no earlier writable schema shadowing, and approved schema ownership/CREATE rights. Do not assume public privileges or silently create another schema. Extension schemas and application resolution must also be checked. A different schema requires a new explicit plan, not rewritten canonical SQL.

The existing v3.2 hard-filter, v3.3 match-evidence, v3.4 evaluations and v3.5 users scripts already have their intended definitions represented in the current canonical body. Do not apply them after initialization: they can duplicate columns/constraints or attempt an obsolete type conversion. The automation ledger SQL is a proposal, outside this database bootstrap.

Fresh source clarification: the earlier recovery report's outbox “claim/lease metadata” wording is imprecise. Canonical outbox has attempt_count/next_attempt_at, not separate claim-token/lease columns. Current [InterviewPersistence](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Repositories/InterviewPersistence.cs:134) uses those existing fields for atomic claim, lease and generation fencing. Their absence is not evidence of an additional schema requirement. Historical reports remain unchanged.

## 4. Creation, role and authentication prerequisites

Before any connection the operator must name:

1. Exact existing distribution/cluster and approved transport/port; ordinary OS execution identity and existing SQL client.
2. An **explicit existing maintenance database** and authorized creation login. Creation cannot connect to the nonexistent cvflow_dev. No implicit/default `postgres` database or use of cvflow_test for this operation is allowed. If a maintenance target has not been explicitly approved, creation is BLOCKED.
3. Database owner/bootstrap principal, application principal, inspection principal and evaluated role; which already exist and which, if any, separately require creation or grants.
4. Authentication mechanism and private credential handoff, or an explicitly approved applicable existing peer mechanism; socket versus TCP/TLS expectations. No password disclosure, role substitution, SET ROLE or automatic elevation.
5. Schema/search_path, template, encoding/locale and extension placement/ownership. Prefer verified clean `template0` for fresh initialization; it is a creation template, not a connection fallback. Do not clone cvflow_test or copy application data.

An ordinary OS identity does not imply CREATE DATABASE authority. Recommend administrative/bootstrap ownership separate from a non-superuser Development application login, with only reviewed CONNECT/schema USAGE and required application DML rights. The application login must not receive CREATEDB/CREATEROLE, bootstrap DDL authority or new rights on cvflow_test. Proposed role names and exact grants require operator approval; do not reuse cvflow_test_user as an assumed Development identity. If no suitable existing principals exist, stop for explicitly scoped role/credential authorization before creation.

Historical trust-authentication exposure remains unresolved current evidence. A trust-authenticated connection cannot prove a password or principal isolation. Distinct role names alone cannot prevent impersonation through permissive local/TCP trust. Authentication validation/remediation is a separate approval boundary; this plan grants no HBA change, credential rotation or bypass. No claim of security isolation until effective authentication and privileges are independently accepted.

## 5. Deterministic future sequence and failure handling

Every stage below is a proposal, not authorization granted by this report.

| Gate | Exact future scope and stop condition |
|---|---|
| 1 — Operator contract | Approve named cvflow_dev creation proposal with all prerequisites in section 4. Unknown instance, principal, authentication or maintenance target blocks execution. |
| 2 — Availability | Separately approved bounded status/identity checks on existing infrastructure. If unavailable, stop; startup/relay repair needs another approval. |
| 3 — Creation | Approved maintenance-target connection; confirm its server/role identity, catalog-only exact-name nonexistence check; create only cvflow_dev with approved owner/template/locale. If it exists, stop without adopting/resetting it. Treat a concurrent name conflict as stop, not retry. Disconnect after bounded observation. No other database alteration. |
| 4 — Initialization | Separate approval for the reviewed canonical file and allowed session safeguards. Connect explicitly to cvflow_dev; confirm current_database exactly, expected server/login/effective role/schema/search_path. Check for unexpected preexisting application objects. Apply unchanged DDL once through approved client, stop-on-error and finite observation/lock/statement budgets. Honor the script's own BEGIN/COMMIT; do not wrap database creation or blindly nest a transaction around it. |
| 5 — Metadata acceptance | Separate bounded catalog-only read-only repeatable-read inspection; target check first, stop-on-mismatch, native bindings for identifiers used as data, rollback/disconnect. Verify full inventory and focused ownership requirements in section 6. No rows or verifiers. |
| 6 — Configuration | Separate Development-only private configuration authorization after schema acceptance. No API startup is included. |
| 7 — Batch 1 | Separate exact source/build/offline-test approval after schema acceptance, per handoff. |
| 8 — Relational tests | Separate database-writing test approval, isolated test target and reviewed reset scope; never cvflow_dev. |

CREATE DATABASE is outside the schema transaction. DDL failure can leave a created but uninitialized database; it does not authorize DROP/recreate. Stop, preserve evidence and propose separately approved catalog reconciliation. A lost COMMIT acknowledgement or uncertain client cleanup means outcome unknown; no blind rerun. Existing IF NOT EXISTS clauses cannot repair that uncertainty. Owner/role/grant actions outside the initialization transaction have separate rollback limits. No automatic deletion of a created database, roles or secrets.

## 6. Compatibility acceptance, not assumed compatibility

| Layer | Evidence and required next proof |
|---|---|
| Canonical design | jobs.id UUID PK (104–105); jobs.created_by nullable UUID, no default/user FK (123); users.id UUID (76); jobs creator index (958). No ownership backfill or new FK authorized. |
| EF/application | Job currently lacks CreatedBy; JobConfiguration omits it (36); JobService creation lacks actor attribution (19). Nullable mapping and early ownership enforcement are future Batch 1 changes. App-generated IDs coexist with canonical UUID default. |
| Physical | Entire cvflow_dev existence/schema/columns/defaults/triggers/privileges/extensions UNKNOWN. Verify exact schema-qualified relations and unqualified jobs resolution for the application principal. |
| Runtime | No persistence, authentication, access-control or startup execution performed. Metadata privileges do not prove successful inserts/updates or authorized API behavior. |

Physical acceptance must cover all 17 tables, extensions and relevant PK/FK/unique/check/index definitions, including Job child links (requirements/resumes/runs/decisions/interviews), run/result and interview/slot paths. Candidate has no global Job owner; do not invent one. Inspect creator UUID/nullability/default/generated/trigger behavior and schema/principal column SELECT/INSERT/UPDATE privileges without data reads. Check unexpected inherited/shadow objects and role-owned search_path behavior.

Existing SchemaInspector Q0–Q5 is jobs-focused, has a closed AuthenticationGate and fixed runtime assumptions. Its historical compilation is not execution approval; it cannot yet certify the full bootstrap. Additional catalog scope/client/authentication enablement, if needed, requires separate review and source/execution approval. Do not bypass the gate with another client. Retain bounded deadlines, exact provider-task ownership and terminal cleanup-failure behavior.

No application seed/EnsureCreated/Migrate startup path was found in inspected src. DDL supplies schema defaults but no login accounts. Tables must exist before reachable persistence/workers operate. A fresh empty users table does not provide a recruiter login; later account provisioning is separately authorized, with no default Admin/password proposed. [Program.cs:40](D:/CVFlow/src/CVFlow.Api/Program.cs:40) registers five hosted workers: do not launch the API to initialize or verify this schema.

## 7. Development-only configuration and test protection

[Program.cs:15/23](D:/CVFlow/src/CVFlow.Api/Program.cs:23) reads `ConnectionStrings:DefaultConnection` through CreateBuilder; absence throws. [Infrastructure DI:15](D:/CVFlow/src/CVFlow.Infrastructure/DependencyInjection.cs:15) passes it to Npgsql/EF. No explicit database/schema selection or custom provider was found. Standard application precedence is command line, environment, configured Development user secrets, environment JSON, base JSON; the winning current provider is UNKNOWN.

Recommend an explicitly approved dedicated Development process session using `ConnectionStrings__DefaultConnection`, supplied through private handoff, with an explicit Development host environment. Alternatively use the existing Development user-secrets convention only after confirming provider support; do not initialize new project settings without approval. Neither mechanism guarantees zero exposure: environment credentials exist in process memory/environment, and user-secrets are not an encrypted production vault. Never print a value, dump providers with values, or put a secret-bearing assignment in history/source/reports. Verify selected provider type/key and locally parsed allowlisted target metadata only, under separate scope; no credential serialization. Conflicting higher-priority command-line settings or an unknown winning target mean STOP.

Pin database cvflow_dev, approved host/socket/port/role/schema explicitly. Require positive server identity before any later application effects. Current source has no database-name isolation gate; these are procedural safeguards, not an implemented fail-closed runtime guarantee. Do not change JWT/Gemini/Gmail/n8n settings or start workers/live providers as part of configuration approval.

Tests use a separate TestConnectionHelper selector. It has a source port default of 5432, while existing wrappers pin 55432; never use that fallback. Require explicit approved test database/endpoint/role and independent target verification before any writing test. Existing test reset fixtures must never run against cvflow_dev. Even known cvflow_test is not permission to reset historical/shared state: operator must approve its isolation, fictional data and cleanup. Do not copy test credentials/state into Development. Separation on one cluster is not privilege/authentication isolation by itself.

## 8. Completion and remaining prerequisites

Milestone 12 planning COMPLETE; isolation plan COMPLETE; Creator-only Batch 1 PREPARED conditionally. Canonical script is statically suitable for a fresh bootstrap approval; physical schema, role/authentication, infrastructure and application compatibility remain UNVERIFIED. Immediate next action: operator approval of the exact Stage 1 bootstrap contract listed in the companion handoff, before any operation.

Only the two Milestone 12 reports were created. No database connection/creation, SQL, WSL, network/service operation, credential access, source/configuration modification, build or test occurred. Historical test/build evidence was not rerun.

AGENT LEARNINGS APPLIED: LEARN-001 keeps plan completion distinct from runtime acceptance; LEARN-006 requires meaningful isolated relational assertions before PostgreSQL claims. NEW LEARNING CANDIDATES: none; learning documents unchanged.

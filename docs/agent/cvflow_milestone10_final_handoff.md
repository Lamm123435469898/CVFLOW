# Milestone 10 — final handoff

Date: 2026-10-04. **MILESTONE 10 — COMPLETE: bounded investigation/reporting finished. Environment discovery and physical-schema acceptance remain blocked/unverified; no implementation performed.**

## Executive summary

Recovered the current canonical database design and four existing SQL evolution scripts. Canonical DDL contains 17 table definitions, nullable jobs.created_by UUID with no creator default or user FK, and the recruitment pipeline's Job/Candidate/result/decision/interview links. Its older v3.1.2 header/counts are not a deployment ledger. No standalone ERD or earlier NOT NULL creator design was found; original history is only partially recoverable.

Fresh source reconciliation confirms eight grouped authorization gaps: missing creator property/mapping, missing creation attribution, absent production metadata reader, absent authorizer DI, unguarded recruiter operations, indirect candidate-read ordering, caller-supplied application audit actors, and incomplete generic-error/no-op enforcement. Rechecked route/guard evidence supports retaining the existing 16-route inventory. Existing policy primitives do not protect unwired operations.

One bounded Windows-only WSL listing failed with exit -1. No current distribution/cluster/socket state was accepted, no retry or distribution entry/start occurred. Historical PostgreSQL 16/main/55432/cvflow_test evidence is not current Development configuration.

SchemaInspector source and DLL match Step 09I compilation evidence; no new static blocker identified. It was not rebuilt or run. Authentication remains closed; Linux UID/runtime, exact target, inheritance/default semantics and physical persistence remain unresolved.

The Batch 1 implementation proposal is decision-ready but conditional on compatible physical schema and separate approval. The smallest next milestone is a **non-secret operator declaration of the effective Development target**. No database connection, SQL, credential access, source edit, test, build or service change occurred.

## Evidence matrix

| Area | Result | Confidence | Evidence |
|---|---|---|---|
| Original DDL | Current canonical design recovered; history partial | High for current source, limited for chronology | [DDL.sql:2](D:/CVFlow/docs/source-of-truth/DDL.sql:2); 17 definitions; four SQL revisions in recovery report. |
| ERD | Standalone artifact NOT FOUND; textual architecture relationships exist | Scoped search evidence only | docs/src/root artifact filename search; [Architecture:192](D:/CVFlow/docs/source-of-truth/ARCHITECTURE.md:192), 238. No fabricated original diagram. |
| EF mapping | Job Guid PK/jobs table; no creator mapping; unqualified schema | High static | [Job:8](D:/CVFlow/src/CVFlow.Domain/Entities/Job.cs:8), [JobConfiguration:12](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Configurations/JobConfiguration.cs:12), 36. |
| Creator attribution | Not implemented for Job creation | High static | [JobService:19](D:/CVFlow/src/CVFlow.Application/Jobs/JobService.cs:19): no actor/creator, repository-only constructor. |
| WSL PostgreSQL | Operator confirms platform; cluster details historical only; fresh list failed | Low for current state | `wsl.exe --list --verbose`, child exit -1; TASK023E/Step05A/Step07/Step08 distinguished in gate report. |
| Development database | UNVERIFIED | Unknown | DefaultConnection key/source path exists; no secret-bearing value inspected, no runtime identity. |
| Physical schema | EVIDENCE INSUFFICIENT | Unknown | All eleven required facts UNKNOWN for intended Development target. No Q0–Q5 result. |
| SchemaInspector | Compiled in 09I, not executed; no new static blocker | Historical executed build plus fresh integrity evidence | Six source/project hashes and 84,480-byte DLL hash match 09I; auth gate closed, no rebuild. |
| Creator-only implementation | Primitives exist; production enforcement absent; Batch 1 proposed only | High static, runtime unverified | Current global call/DI search and rechecked 16 routes; [09H](D:/CVFlow/docs/agent/cvflow_creator_only_phase01b_readiness.md) reused. |

## Confirmed gaps and design discrepancies

Eight source-backed authorization gap groups are enumerated with anchors in [EF reconciliation](D:/CVFlow/docs/agent/cvflow_database_ef_reconciliation.md). No gap is labeled a demonstrated live exploit: no API or database was run. HTTP Job DTOs do not accept owner fields, and current unmapped creator is not explicitly overwritten by ordinary updates. Future mapping makes creator preservation a required verification case.

DDL header/count drift, plain SQL revision provenance limitations, the misleading creator-default mapping comment, absent audit mapping and scalar-only ScreeningRun Job mapping are recorded separately. They do not authorize schema changes, an audit redesign or a new relationship policy. No earlier ERD creator-nullability conflict was demonstrated. No tenant/grant/ownership-transfer design introduced.

## Focused Batch 1 proposal — not implemented

Implement the minimal **Create Job → owned Get Job** slice, then complete existing Update/Status enforcement in the same approved source package. Four existing routes only:

| Route | Required boundary / acceptance |
|---|---|
| POST `/api/jobs` | Require valid trusted Recruiter/Admin actor before entity/persistence; assign creator from server actor; no owner DTO field. |
| GET `/api/jobs/{id:guid}` | Minimal metadata policy check before full Job read; foreign/missing generic 404. |
| PUT `/api/jobs/{id:guid}` | Same early guard; update allowed fields only; creator unchanged, including Admin updates of legacy records. |
| PATCH `/api/jobs/{id:guid}/status` | Guard before protected reads, writes and unchanged-status/no-op success; creator unchanged. |

Exact likely source files, all proposed:

1. `D:\CVFlow\src\CVFlow.Domain\Entities\Job.cs`: nullable Guid creator with creation-only attribution; legacy null retained, no transfer method.
2. `D:\CVFlow\src\CVFlow.Infrastructure\Persistence\Configurations\JobConfiguration.cs`: map **verified existing** created_by column, UUID/nullability intent; no migration/backfill. Do not guess schema or alter other mappings.
3. `D:\CVFlow\src\CVFlow.Application\Jobs\JobService.cs`: required existing IJobAccessAuthorizer dependency; trusted creation actor; guards before protected reads/effects in three other methods.
4. **NEW** `D:\CVFlow\src\CVFlow.Infrastructure\Persistence\Queries\JobAccessMetadataReader.cs`: AsNoTracking scalar Job `{JobId, CreatedBy?}` and run/interview parent JobId projections using existing interface. Missing record distinct from existing null creator; no full Job/PII/CV/User join.
5. `D:\CVFlow\src\CVFlow.Infrastructure\DependencyInjection.cs`: scoped real reader and existing authorizer; preserve ICurrentUser registration and no bypass constructors/fakes.
6. `D:\CVFlow\src\CVFlow.Api\Controllers\JobsController.cs`: only needed fixed generic 404 normalization/catch compatibility, preserving HTTP DTOs/validation.
7. **Conditional only** `D:\CVFlow\src\CVFlow.Infrastructure\Jobs\JobRepository.cs`: minimal creator-preservation write adjustment if mapping review shows current full Update would mark creator writable; do not change unrelated persistence.

No additional DbContext hook is necessary just to discover the configuration: ApplyConfigurationsFromAssembly already exists. No new authentication system or schema table. Existing creator equality/Admin/null/missing policy remains unchanged.

### Exact focused test file proposal

No tests run in Milestone 10. NEW paths are proposals, not existing artifacts:

- **NEW** `D:\CVFlow\tests\CVFlow.Application.Tests\Jobs\JobCreationIdentityTests.cs` — trusted Recruiter/Admin creator, request/direct-call attribution boundary, denied creation zero persistence.
- **NEW** `D:\CVFlow\tests\CVFlow.Application.Tests\Auth\JobOperationsAuthorizationTests.cs` — Get/Update/Status actor/resource matrix, call-order spies, no-op denial and creator preservation.
- **NEW** `D:\CVFlow\tests\CVFlow.Infrastructure.Tests\Queries\JobAccessMetadataReaderOfflineTests.cs` — shape/minimality/missing-vs-null intent; offline tests cannot prove SQL execution or positive materialization.
- **NEW** `D:\CVFlow\tests\CVFlow.Infrastructure.Tests\Jobs\JobOwnershipModelTests.cs` — offline EF model nullable UUID/column mapping and write-behavior intent, no connection.
- Update existing `D:\CVFlow\tests\CVFlow.Api.Tests\Controllers\JobsControllerTests.cs` only as needed; isolated synthetic dependencies verify fixed responses and protected-call ordering.
- Retain current `D:\CVFlow\tests\CVFlow.Application.Tests\Auth\JobAccessAuthorizerTests.cs`, `D:\CVFlow\tests\CVFlow.Api.Tests\Auth\HttpContextCurrentUserTests.cs` and `RecruitmentAccessExceptionFilterTests.cs`; source changes only if Batch 1 requires compatibility.
- Update `D:\CVFlow\tests\CVFlow.Infrastructure.Tests\Jobs\JobRepositoryTests.cs` for separately approved real round-trip creator attribution/preservation. Existing reset fixture writes/deletes application data and is excluded from offline/metadata approvals.

Future offline DI test: isolated ServiceCollection with synthetic configuration and fake external effects, but **real authorizer/metadata reader registrations**, verify required constructor resolution without starting API/hosted workers or opening any connection. Do not call the application's default configuration loader or resolve secrets. A fake reader in production DI or mocked controller alone is not enforcement acceptance.

### Acceptance matrix

Use fictional Recruiter A/Job A, Recruiter B/Job B, Admin, Legacy null creator and Missing Job. Require:

- Own Job success; foreign/missing **same fixed generic 404 status/body**, no identifier/owner/PII reason. Admin can access existing Jobs including Legacy; Admin cannot access Missing. Recruiter cannot access Legacy.
- Missing/invalid actor → 401; authenticated unsupported role → 403; both before metadata/protected dependency calls. Preserve validated raw-sub precedence and bearer identity hook.
- Create stamps actual server GUID for Recruiter **and Admin**. No body/query/header owner input and no caller-supplied creator permit. Denied create has zero Add/Save calls.
- Denied Get/Update/Status performs permitted minimal metadata only; no full Job read, mutation or side effect. Already unchanged status does not bypass authorization.
- Allowed Update/Status preserves creator; legacy null is not reassigned; no transfer/backfill. Positive assertions verify persisted/returned attribution, not merely lack of exception.
- Real DI registrations mandatory; no optional gate, unguarded overload or cached permit. Metadata distinguishes null creator from missing Job and reads parents fresh.
- Physical positive SELECT/INSERT/UPDATE and SQL translation/round-trip creator preservation require separately approved isolated relational tests. Catalog grants and offline model tests cannot prove these outcomes.

Source patch/build/offline tests need their own exact approval. Physical-schema compatibility must be established first for source mapping/persistence completion. Original Phase 01B foundation approval does not silently include later endpoint rollout; this proposed four-route package includes that expanded core-service scope and must be named explicitly. The other twelve routes plus direct service entry points remain separately planned in 09H; do not certify full isolation after Batch 1.

Preserve background worker raw persistence and claim/finalization paths; no fabricated HttpContext/Admin actor. Public interview-token and webhook HMAC/idempotency boundaries unchanged. Metadata authorization does not atomically fence external DB writers; preserve current transactions, no speculative distributed locking or AI-spanning transaction. If concurrent ownership transfer becomes a requirement, stop for separate policy/persistence review.

## Decision tree and next milestone

| Case | Required action | Current applicability |
|---|---|---|
| A: sufficient current Development schema evidence | Review compatible evidence, then request exact Batch 1 source approval; never auto-implement. | Not reached. |
| B: target known, schema unknown | Propose exact bounded Q0-first catalog-only session with named identities, approved auth/client/TLS/available route, read-only repeatable-read limits and rollback. | Conditional after operator target declaration. |
| **C: target unknown** | Obtain minimum non-secret target confirmation; do not guess database/schema or default to cvflow_test. | **Current case.** |
| D: verified incompatibility | Record exact physical finding; request minimal compatible remediation plan, no automatic DDL/reset/backfill. | No incompatible physical finding established. |

**Exactly ONE next recommended milestone: operator declaration of the effective Development database target, using non-secret fields only.** This resolves the first actionable uncertainty and allows a properly targeted inspection approval; no further build audit is needed.

Suggested declaration (no passwords/connection strings):

```text
API environment / launch profile / content root:
Winning DefaultConnection provider name:
Intended database / existing endpoint or socket / port / cluster:
Exact jobs schema / application unqualified resolution or search_path:
Application login / effective role:
Is this the historical cvflow_test instance, or a separate Development target?:
```

This is an operator confirmation request for the **next** milestone, not an instruction to reveal configuration values or permission to connect. If a fact is unknown, state unknown rather than guessing. No new Step 10A/10B/10C roadmap invented.

## Remaining necessary approvals

After target confirmation, separately scope current OS availability/ordinary execution identity if needed, approved native-binding client/runtime and private authentication mechanism/TLS. Inspector currently refuses all authentication and fixes Linux UID 1000/socket/55432/major16; no bypass or substitute client is authorized. Any required auth-source change or infrastructure startup needs its own scope; no package installation or system repair is implied.

Then explicitly approve the one named database/schema/principal **catalog-only** Q0–Q5 session, deadlines/stop-on-mismatch/rollback and remaining Q1-I/default/search_path coverage. Approval does not include app-row reads, ALTER ROLE/HBA/privilege changes, schema mutation, reset or database-writing regressions. Trust-authenticated connection success would not validate passwords.

Only compatible physical evidence plus exact separate Batch 1 source/build/offline-test approval may advance implementation. Positive database-writing regressions and later twelve-route protection remain separate approvals. Public beta/deployment/live providers are excluded while confirmed authorization gaps remain.

## Scope verification and report inventory

Only these four authored files created; no existing file modified:

1. [Database design recovery](D:/CVFlow/docs/agent/cvflow_database_design_recovery.md)
2. [Database/EF reconciliation](D:/CVFlow/docs/agent/cvflow_database_ef_reconciliation.md)
3. [WSL/schema verification gate](D:/CVFlow/docs/agent/cvflow_wsl_schema_verification_gate.md)
4. [This final handoff](D:/CVFlow/docs/agent/cvflow_milestone10_final_handoff.md)

No temporary scripts/SQL files, application/inspector source edits, EF mapping changes, migrations, tests/builds, SQL, database connections, inspector execution, credential/secret access, network probes, WSL distribution startup/entry, PostgreSQL/relay/service changes, installation or deployment. The sole WSL operation was the failed bounded Windows listing; all subsequent work was local read-only source/document analysis and report creation. No raw connection strings, authentication environment values, verifiers or real CV/application records were read.

AGENT LEARNINGS APPLIED: LEARN-001 — failed host discovery and unknown physical facts remain explicit despite completed reporting; LEARN-006 — historical counts/static tests/compilation are not runtime security acceptance; LEARN-007 — resetting database fixtures excluded from metadata/offline work. No learning registry modification or speculative new lesson.

**STOP. Await explicit approval before any database execution or application implementation.**

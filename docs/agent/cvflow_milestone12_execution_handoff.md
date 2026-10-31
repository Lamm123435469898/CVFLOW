# Milestone 12 — execution handoff

Date: 2026-10-05. Workspace: `D:\CVFlow`. **Planning COMPLETE; no execution authorized or performed.**

## 1. Executive summary and completed work

The operator-selected future Development target is cvflow_dev, separate from preserved cvflow_test. The [bootstrap plan](D:/CVFlow/docs/agent/cvflow_milestone12_dev_bootstrap_plan.md) defines fresh initialization, roles/authentication decisions, configuration isolation, catalog acceptance and failure handling. The unchanged canonical DDL is suitable for proposing initialization of an empty approved database: 17 tables, pgcrypto/vector, no data seeds or destructive statements, and the listed SQL revisions already incorporated. Readiness for approval is not deployed-schema compatibility.

Current source still lacks Job.CreatedBy mapping/attribution, a production metadata reader, DI wiring and service ownership guards. Existing creator-only primitives and approved policy can support the four-route Batch 1 after physical acceptance. No new ownership rules are needed.

Fresh work: inspected required documents, canonical SQL and focused bootstrap/authorization/outbox source; wrote exactly two reports. Historical results were not rerun. No database, configuration or application artifact changed.

## 2. Current state

| Item | Status |
|---|---|
| PostgreSQL in WSL | Operator-confirmed platform; current runtime/instance availability UNVERIFIED. |
| Ubuntu-24.04 / 16/main / 55432 | Historical clues only; no fresh check this milestone. |
| cvflow_dev | Proposed name selected; existence UNVERIFIED, not created here. |
| cvflow_test | Documented historical fixture target; preserved, no connection/reset. |
| Development configuration | Effective provider/target UNKNOWN; DefaultConnection source trace confirmed. |
| Canonical initialization | READY FOR APPROVAL with named prerequisite gates; not executed or physically accepted. |
| Authentication / principal isolation | Current mechanism/privileges UNVERIFIED; historical trust exposure is not resolved by a different database name. |
| SchemaInspector | Historical build only; closed AuthenticationGate; no execution. Full bootstrap coverage exceeds current jobs-focused Q0–Q5. |
| Creator-only Batch 1 | PREPARED plan, implementation/persistence acceptance gated. |

## 3. One immediate next action: approve the Stage 1 bootstrap contract

Operator must fill and explicitly approve this **non-secret** contract. UNKNOWN means the affected execution remains blocked; silence is not approval. This is the next decision, not a request to run discovery commands now.

```text
Proposed database: cvflow_dev; preserve cvflow_test
Exact existing WSL distribution / PostgreSQL cluster:
Approved existing transport / port:
Ordinary OS execution identity:
Existing approved SQL client and runtime:
Explicit existing maintenance database (no fallback):
Creation login and approved CREATE DATABASE authority:
Database owner / bootstrap principal:
Development application principal:
Inspection principal / evaluated application role:
Authentication and private handoff method; TCP TLS or Unix socket:
Schema / application search_path (proposal: public / public):
Creation template / encoding / locale (proposal: verified clean template0):
Extension placement / bootstrap privileges:
Existing roles only, or exact separately approved role/grant actions:
Approval scope: Stage 1 contract; no automatic startup, DDL or tests
```

Do not include passwords, verifiers, connection strings, environment values or secret files. Approving only this contract does not execute creation: Stage 2 availability/catalog identity scope and Stage 3 creation must be explicitly granted. A combined later approval may name those exact bounded stages after prerequisites are settled; schema initialization remains separate.

The maintenance target is essential because cvflow_dev cannot be a connection target until created. Do not select postgres implicitly, connect to cvflow_test for convenience, or create another maintenance database. If no approved existing maintenance target/creator is known, STOP for that decision.

## 4. Future execution handoff — proposed, not currently approved

1. Accept the Stage 1 contract and exact privileges/authentication boundary. No HBA/role/password actions are implied.
2. Under separate availability authorization, confirm the named existing cluster and client without automatic startup/repair. Historical failed WSL listing is not permission for retries or infrastructure recovery.
3. Under exact creation/catalog authorization, connect only to the named maintenance target, verify server/login identity, inspect catalog nonexistence of cvflow_dev and create only that database with chosen owner/template/locale. Existing name or ambiguity means STOP; no adoption, reset or overwrite. No grants or role changes unless separately itemized.
4. Under separate schema-init approval, connect explicitly to cvflow_dev and verify exact database/server/role/schema/search_path. Check empty intended application namespace and installed extension capability. Apply only `D:\CVFlow\docs\source-of-truth\DDL.sql`, unchanged, once with bounded stop-on-error client behavior. Respect its own transaction; no folded migration reruns.
5. Under separate catalog-only approval, verify physical inventory, extensions, relation/schema identity, jobs.id UUID PK, nullable jobs.created_by UUID/default/generated/trigger behavior, users.id, parent constraints/indexes, application resolution/search_path and column privileges. Read-only repeatable-read with bounded timeouts; check identity first; rollback/disconnect. No application-row reads. Catalog grants do not prove persistence. Additional coverage or inspector authentication changes require their own approval, not a removed gate.
6. Under separate configuration approval, supply a private Development-only DefaultConnection using existing configuration mechanisms. Verify winning provider and allowlisted target metadata without values/secret logging. Do not launch API/workers as a configuration check. Keep test selectors independent and explicit; no alternate/default database or port.
7. After accepted schema/configuration prerequisites, obtain exact Batch 1 source/build/offline-test approval for section 5.
8. After offline acceptance, obtain separate isolated test-database writing/reset authorization for section 6. Never use cvflow_dev or implicitly authorize resetting cvflow_test.

On failure, stop the affected stage and record bounded sanitized evidence. Creation is not rolled back by a later DDL transaction. Uncertain COMMIT/disposal outcomes need separately approved metadata reconciliation, not blind replay or DROP/recreate. No process/backend termination, service repair or automatic credentials/privilege changes.

## 5. Creator-only Phase 01B Batch 1 — exact source preparation

Policy from [Phase 00](D:/CVFlow/docs/agent/cvflow_creator_only_phase00_contract.md) remains authoritative: trusted Recruiter identity equals creator; Admin can access existing Jobs including legacy NULL ownership; absent/foreign produce the same generic 404. Invalid actor is 401, unsupported role 403. No client owner field, tenant model, transfer/backfill or new schema rule.

Only these existing routes enter Batch 1:

| Route | Required behavior |
|---|---|
| POST /api/jobs | Require trusted valid Recruiter/Admin actor before entity persistence; stamp creator from server actor. |
| GET /api/jobs/{id:guid} | Authorize minimal metadata before full Job read/return. |
| PUT /api/jobs/{id:guid} | Authorize before protected reads/mutations; update allowed fields, preserve creator. |
| PATCH /api/jobs/{id:guid}/status | Authorize before read/write or unchanged-status no-op success; preserve creator. |

Implementation sequence under future source approval:

1. `D:\CVFlow\src\CVFlow.Domain\Entities\Job.cs`: nullable Guid CreatedBy, trusted creation assignment, no owner transfer; retain legacy null.
2. `D:\CVFlow\src\CVFlow.Infrastructure\Persistence\Configurations\JobConfiguration.cs`: map the physically accepted existing created_by UUID nullable column; remove misleading default-attribution assumption. No migration/FK/backfill.
3. New `D:\CVFlow\src\CVFlow.Infrastructure\Persistence\Queries\JobAccessMetadataReader.cs`: implement existing interface with AsNoTracking scalar JobId/CreatedBy and run/interview JobId projections; distinguish missing records from existing null owner. No candidate/CV/user joins.
4. `D:\CVFlow\src\CVFlow.Infrastructure\DependencyInjection.cs`: register scoped real metadata reader and existing JobAccessAuthorizer, retaining trusted ICurrentUser; no optional/fake authorization in production.
5. `D:\CVFlow\src\CVFlow.Application\Jobs\JobService.cs`: mandatory authorizer; RequireRecruitmentActor before create; RequireJobAccessAsync before Get/Update/Status protected repository operations. No caller-supplied actor or bypass constructor.
6. `D:\CVFlow\src\CVFlow.Api\Controllers\JobsController.cs`: only necessary missing/foreign generic 404 normalization, preserving DTOs/validation and typed filter behavior.
7. Conditional `D:\CVFlow\src\CVFlow.Infrastructure\Jobs\JobRepository.cs`: only if needed to ensure mapped creator is not modified by full Update; inspect actual EF write behavior and prove preservation.

Keep raw background-worker persistence, public interview token and webhook/HMAC boundaries unchanged; do not invent a background Admin identity. The other twelve recruiter routes are outside Batch 1 and remain uncertified. Batch 1 cannot establish whole-backend recruiter isolation or public-demo safety.

## 6. Future focused acceptance tests

Use fictional Recruiter A/Job A, Recruiter B/Job B, Admin, legacy NULL owner and missing Job. Security tests must exercise the actual authorizer with fake metadata/effect spies, not mock authorization as the only evidence.

| Level / proposed files | Required meaningful assertions |
|---|---|
| Offline creation — new `D:\CVFlow\tests\CVFlow.Application.Tests\Jobs\JobCreationIdentityTests.cs` | Recruiter/Admin server GUID persisted; caller cannot spoof creator; invalid/unsupported actor causes zero Add/Save. |
| Offline service — new `D:\CVFlow\tests\CVFlow.Application.Tests\Auth\JobOperationsAuthorizationTests.cs` | Owner allows; foreign/legacy denies Recruiter; Admin allows existing including NULL; absent Admin denies. Guard precedes full reads/writes/effects and denied no-op success; updates retain owner. |
| Offline mapping — new `D:\CVFlow\tests\CVFlow.Infrastructure.Tests\Jobs\JobOwnershipModelTests.cs` | Nullable UUID column mapping and write-preservation model intent; no connection. |
| Offline reader — new `D:\CVFlow\tests\CVFlow.Infrastructure.Tests\Queries\JobAccessMetadataReaderOfflineTests.cs` | Minimal projection/missing-vs-null behavior where testable; no false claim of provider execution. |
| In-process API — existing `D:\CVFlow\tests\CVFlow.Api.Tests\Controllers\JobsControllerTests.cs` | Four routes, real service enforcement, fixed equal foreign/missing 404 body/status; invalid401/unsupported403; protected-call counters and returned owner-approved fields. No real host workers/providers. |
| Offline DI / existing primitive tests | Real reader/authorizer required registrations resolve with reviewed synthetic dependencies; no API launch/connection or real settings. Retain JobAccessAuthorizer, HttpContextCurrentUser and RecruitmentAccessExceptionFilter tests. |
| Separately approved relational — existing `D:\CVFlow\tests\CVFlow.Infrastructure.Tests\Jobs\JobRepositoryTests.cs` and focused reader coverage | Actual creator round-trip, update/null preservation, SQL metadata projection and application-principal privileges on an isolated explicitly approved test target. Review reset fixture before running; no Development target. |

Offline source/test setup review must exclude database-connected fixtures, workers, storage/live AI/automation and secret loading. Builds/restores/tests need explicit scope and local tooling/cache review; no solution-wide wrapper shortcut. Existing historical counts prove neither these new assertions nor current database compatibility. A new empty Development database supplies no recruiter login; account provisioning and database-writing tests are separate approvals, never a default credential seed.

## 7. Blockers, scope and final handoff

Execution prerequisites remain: named current instance/availability, maintenance database, creator authority, ordinary identity/client, owner/app/inspection principals, authentication/private handoff, public/search_path/template acceptance, extension capability and physical inspection coverage. Historical trust exposure and test-source port fallback require explicit handling; neither was changed. Effective Development configuration and runtime schema behavior remain unknown.

**Immediate next action:** approve and complete the Stage 1 non-secret bootstrap contract in section 3. No implementation, database operation or infrastructure recovery follows without its exact later approval.

Reports created: `D:\CVFlow\docs\agent\cvflow_milestone12_dev_bootstrap_plan.md` and `D:\CVFlow\docs\agent\cvflow_milestone12_execution_handoff.md` only. Database created NO; PostgreSQL connected NO; DDL executed NO; application source/configuration modified NO; WSL/network/services executed NO; secrets accessed NO; builds/tests executed NO. No migrations, reset helpers, live providers, frontend or deployment. STOP after reporting.

AGENT LEARNINGS APPLIED: LEARN-001 — planning versus runtime evidence kept separate; LEARN-006 — proposed tests specify actual behavior/side-effect assertions, not historical pass counts. NEW LEARNING CANDIDATES: none.

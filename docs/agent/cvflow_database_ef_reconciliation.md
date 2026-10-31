# Milestone 10 — DDL / entity / EF / application reconciliation

Date: 2026-10-04. **Static reconciliation COMPLETE for Job ownership and its authorization parent paths.** Broader table implementation observations are limited to inspected source; no full physical-schema validation. No source/test/configuration change, build or execution.

## Reconciliation matrix

| Element | Canonical DDL | Domain / EF evidence | Application behavior | Physical database / classification |
|---|---|---|---|---|
| jobs.id | [DDL:105](D:/CVFlow/docs/source-of-truth/DDL.sql:105): UUID PK, UUID default. | [Job:8](D:/CVFlow/src/CVFlow.Domain/Entities/Job.cs:8): Guid; [configuration:14](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Configurations/JobConfiguration.cs:14): PK/id/ValueGeneratedNever, no explicit type. | [JobService:21](D:/CVFlow/src/CVFlow.Application/Jobs/JobService.cs:21) generates GUID. | UNVERIFIED. Client generation vs DB default is an EXPECTED INTENTIONAL DIFFERENCE, not a proven mismatch. UUID mapping intent follows Guid/Npgsql conventions. |
| jobs.created_by | [DDL:123](D:/CVFlow/docs/source-of-truth/DDL.sql:123): nullable UUID, no default/FK. | Job has no CreatedBy; JobConfiguration:36 omits it. | Create saves without creator; no owner checks on Get/Update/Status. | PHYSICAL SCHEMA UNVERIFIED + CONFIRMED IMPLEMENTATION GAP. |
| Job → User | Creator is semantic GUID, no declared jobs→users FK. | No creator property/navigation/FK. [UserConfiguration:13](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Configurations/UserConfiguration.cs:13) maps users/email uniqueness separately. | JWT server identity exists, but creation does not use it. | No physical ownership guarantee. Missing declared FK is a current design fact, not permission to invent one. |
| Job → ScreeningRun | [DDL:346](D:/CVFlow/docs/source-of-truth/DDL.sql:346): required UUID FK, RESTRICT. | [ScreeningRun:9](D:/CVFlow/src/CVFlow.Domain/Entities/ScreeningRun.cs:9): Guid JobId, nullable creator at 12; configuration:21 maps required job_id, but no explicit EF relationship declaration there. | StartScreening uses Job ID; recruiter run queries read persisted run.JobId without ownership authorization. | Physical FK UNVERIFIED. Scalar mapping vs absent EF relationship is a source representation difference; intentionality INSUFFICIENT EVIDENCE. Do not claim DB FK absent. |
| Job → Interview | [DDL:578](D:/CVFlow/docs/source-of-truth/DDL.sql:578): required UUID FK, RESTRICT. | [Interview:10](D:/CVFlow/src/CVFlow.Domain/Entities/Interview.cs:10): JobId; CreatedBy nullable at 13. [configuration:64](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Configurations/InterviewConfiguration.cs:64) declares Job FK/RESTRICT. | Approval reads full interview and may return already-approved success before any creator guard. | PHYSICAL SCHEMA UNVERIFIED; CONFIRMED IMPLEMENTATION GAP in application authorization. |
| Candidate / Resume → Job | candidates is shared; resumes.job_id required, candidate_id nullable ([DDL:248](D:/CVFlow/docs/source-of-truth/DDL.sql:248)). | Resume/Job/Candidate models and configurations present; DbSets at context:16–17. | Upload checks Job existence, then storage/parsing enqueue. Candidate data must follow an authorized job-specific relationship, not global ID. | Schema UNVERIFIED; existence is not ownership. |
| Run → results → evidence | Required run/candidate/result/requirement links; unique pairs ([DDL:381](D:/CVFlow/docs/source-of-truth/DDL.sql:381), 430, 478). | Result/evidence/evaluation entities/configurations and DbSets present. | Review and Copilot use run ID, but globally fetch candidate before candidate-in-run lookup. | Source read-order/enforcement gaps confirmed; deployed constraints and successful query semantics UNVERIFIED. |
| Decision → User/Job/Candidate | [DDL:533](D:/CVFlow/docs/source-of-truth/DDL.sql:533): user_id required FK; job/candidate links required. | CandidateDecision Guid fields; configuration:58–71 declares three relationships. | Service accepts raw actorUserId; controller supplies trusted current user, direct callers can provide other IDs. | HTTP actor spoofing through an owner DTO is not established; direct-service attribution gap is confirmed. |
| Audit table coverage | [DDL:832](D:/CVFlow/docs/source-of-truth/DDL.sql:832): audit_logs. | No audit entity/configuration/DbSet found in inspected source; current context has 16 DbSets against 17 DDL tables. | No claim of implemented audit persistence. | Table deployment UNVERIFIED. Infrastructure-table omission is a mapping coverage difference, not an authorization-remediation dependency or proof of required audit behavior. |

## Answers to the ten required questions

1. Job.CreatedBy: **absent** (`Domain/Entities/Job.cs:6` through constructor).
2. Intended creator nullability: **nullable UUID**; matches approved legacy-null/Admin policy, not proven deployed.
3. JobConfiguration creator mapping: **absent**, explicitly omitted at 36.
4. Server-derived creation attribution: **absent**. JobService:14 depends only on repository; Create:19 does not consult current user/authorizer.
5. HTTP creator input: [CreateJobRequest:5](D:/CVFlow/src/CVFlow.Api/Models/CreateJobRequest.cs:5), UpdateJobRequest and application CreateJobInput/UpdateJobInput contain title/department/description only. **No creator field binds or influences creation today**. Unknown-property behavior was not executed; lack of attribution must not be described as a demonstrated HTTP owner-spoof exploit.
6. Ordinary updates: JobService:40/54 modifies mapped title/department/description/status. Since creator is currently unmapped, these paths do not explicitly set that column. [JobRepository:36](D:/CVFlow/src/CVFlow.Infrastructure/Jobs/JobRepository.cs:36) calls DbSet.Update, so **future mapped creator preservation needs deliberate tests/write semantics**. Current physical trigger behavior and overwrite risk remain unverified.
7. Production metadata reader: **absent**. Existing [interface](D:/CVFlow/src/CVFlow.Application/Auth/IJobAccessMetadataReader.cs) is a primitive contract, not a real reader.
8. Production authorizer registration: **absent**. Program registers ICurrentUser at 54 and Infrastructure registers repositories/query services; neither registers IJobAccessAuthorizer/IJobAccessMetadataReader.
9. Existing recruiter services invoke guards: **no**. Global source search finds the authorizer/interfaces only in `Application/Auth`, no service call sites. Role attributes cannot substitute for ownership.
10. Children resolve authorization through authoritative Job: **primitive supports this, production operations do not call it**. Run and interview IDs resolve parents in JobAccessAuthorizer:37/49 only when used; no resource-enforcement integration yet.

## Eight confirmed authorization gaps

These grouped findings are the count used in the final handoff; they are not eight separate proven live exploits.

| # | Source-backed gap / evidence | Minimal correction candidate |
|---|---|---|
| 1 | Creator property/mapping absent: Job:8; JobConfiguration:36. | Nullable creator mapped to physically verified existing column; no schema mutation. |
| 2 | Creation attribution missing: JobService:19–27. | Require trusted actor before persistence and stamp actual server GUID, including Admin. |
| 3 | Only metadata contract exists; no production reader. | Minimal AsNoTracking Job creator and run/interview parent scalar projections; no PII joins. |
| 4 | Production policy DI absent: Program/Infrastructure.DependencyInjection. | Scoped existing authorizer plus real reader; no optional bypass/test fake. |
| 5 | Sixteen current recruiter routes lack effective ownership enforcement. | Required service/query guards before full protected reads/mutations/side effects. Reuse [09H matrix](D:/CVFlow/docs/agent/cvflow_creator_only_phase01b_readiness.md) whose route attributes and guard absence were rechecked, without repeating the full audit. |
| 6 | Indirect query order: [RecruiterReviewQueryService:76](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Queries/RecruiterReviewQueryService.cs:76) candidate before result:85; [CopilotContextQueryService:42](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Queries/CopilotContextQueryService.cs:42) candidate before membership:51. | Authorize authoritative run parent and check candidate relationship before global PII/context access. |
| 7 | Raw application actor arguments: [CandidateDecisionService:22](D:/CVFlow/src/CVFlow.Application/Decisions/CandidateDecisionService.cs:22), [InterviewApplicationService:30](D:/CVFlow/src/CVFlow.Application/Interviews/InterviewApplicationService.cs:30). | Derive actor internally in later approved batch; preserve persistence audit arguments. |
| 8 | Error/no-op enforcement incomplete: JobsController:49 ordinary bare 404; ScreeningRunsController:140 exception-message 404; InterviewApplicationService:65 approved return without guard. | Generic indistinguishable foreign/missing responses; mandatory guard before no-op success/outbox. |

Current role/identity primitive is not a ninth gap: HttpContextCurrentUser validates trusted GUID identity, token hook and typed access filter exist; JobAccessAuthorizer implements Recruiter equality/Admin/null/missing rules. They are deliberately not yet wired. Historical 73 unit passes remain historical, not rerun.

## Classification and bounded correction plan

DESIGN CONFLICT: stale DDL counts/version header and JobConfiguration default-attribution comment conflict with actual canonical body/approved creation semantics; no early ERD conflict demonstrated. CONFIRMED IMPLEMENTATION GAP: eight grouped source findings above. PHYSICAL SCHEMA UNVERIFIED: all deployed columns/constraints/schema/privileges. EXPECTED INTENTIONAL DIFFERENCE: app-generated Job ID vs DDL default, technical audit table not represented as a core domain object. INSUFFICIENT EVIDENCE: exact deployment history, EF-only versus DB-enforced run FK intent, effective schema/configuration and trigger effects.

The existing Batch 1 remains sufficient: creator entity/mapping, real minimal reader/DI, trusted creation and Job Get/Update/Status guards. Exact proposed files/tests and approval gates are in the final handoff. Later twelve routes remain unprotected until their separately approved rollout; do not certify an intermediate backend as creator-isolated.

Testing evidence inspected: [JobRepositoryTests:20](D:/CVFlow/tests/CVFlow.Infrastructure.Tests/Jobs/JobRepositoryTests.cs:20) resets application data before tests, then tests title/ID persistence using the current model without creator assertions. It must not be run as metadata inspection. Existing primitive/adapter/filter tests use fictional resources; no execution occurred. No EF migration/snapshot found; existing plain SQL revisions are documented separately. LEARN-001/006 keep source evidence distinct from PostgreSQL/runtime acceptance; no source change.

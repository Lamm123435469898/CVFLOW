# Step 09H — Creator-only implementation readiness

Date: 2026-10-04. **PHASE 01B IMPLEMENTATION PLAN READY — NOT IMPLEMENTED.** Fresh static source review; no tests, application execution, database access or Phase 01B source changes. This verdict means the conditional implementation plan is actionable, not that physical-schema prerequisites or endpoint security acceptance passed.

The approved Creator-only v1 policy remains authoritative: authenticated Recruiter may access a Job only when creator equals the trusted actor GUID; Admin may access any existing Job, including null-creator legacy Jobs. Children inherit the authoritative parent Job. Missing/invalid identity is 401; unsupported role 403; foreign/missing resources share generic 404. No tenant tables, grant model, ownership transfer or additional business rules are proposed.

## 1. Current authorization architecture

| Component | Fresh source evidence | Effective limitation |
|---|---|---|
| JWT pipeline | [Program.cs:74](D:/CVFlow/src/CVFlow.Api/Program.cs:74): inbound claim mapping disabled, OnTokenValidated calls the identity adapter at 77; signature/issuer/audience/lifetime checks retained; sub and ClaimTypes.Role selected at 94–95; authentication precedes authorization at 124–125. | Valid identity/role does not establish resource access. Runtime middleware acceptance was not rerun. |
| Token identity | [JwtTokenGenerator.cs:36](D:/CVFlow/src/CVFlow.Infrastructure/Auth/JwtTokenGenerator.cs:36): server user ID in sub, enum role in role claim. [UserRole.cs](D:/CVFlow/src/CVFlow.Domain/Enums/UserRole.cs): Recruiter/Admin. | No key/configuration values inspected. |
| Trusted actor | [HttpContextCurrentUser.cs](D:/CVFlow/src/CVFlow.Api/Auth/HttpContextCurrentUser.cs): authenticated principal, raw sub before mapped NameIdentifier, malformed primary does not fall back; empty/invalid GUID denied. Roles evaluated on that principal. Registered scoped at Program.cs:54. | Request body/query/header identity is not trusted. |
| Policy primitive | [JobAccessAuthorizer.cs:16](D:/CVFlow/src/CVFlow.Application/Auth/JobAccessAuthorizer.cs:16): actor/role checked before metadata; Job at 31, run at 37, interview at 49. Fresh minimal metadata; missing and null-owner resources distinguished; existing-job requirement retained for Admin. | Global source search finds no invocation by existing recruiter services/controllers. |
| Metadata contract | [IJobAccessMetadataReader.cs](D:/CVFlow/src/CVFlow.Application/Auth/IJobAccessMetadataReader.cs): JobId/nullable creator; minimal nullable parent metadata. | Concrete database reader absent; no production reader/authorizer DI registration. |
| HTTP failures | [RecruitmentAccessExceptionFilter.cs](D:/CVFlow/src/CVFlow.Api/Auth/RecruitmentAccessExceptionFilter.cs): typed failures become fixed 401/403/404 without resource details. Registered in Program. | Does not protect services that never call the authorizer. Existing ordinary NotFound/null/message branches still need normalization during rollout. |
| Service composition | [Program.cs:30](D:/CVFlow/src/CVFlow.Api/Program.cs:30) registers Job/analysis/requirements/upload/screening/decision services; [Infrastructure/DependencyInjection.cs:26](D:/CVFlow/src/CVFlow.Infrastructure/DependencyInjection.cs:26) registers repositories/review/copilot/interview services. | No automatic ownership filter/interceptor was found. `src/CVFlow.Application/DependencyInjection.cs` is absent; registrations are in the actual paths above. |

The Phase 01A report records **historical 73 PASS** for selected primitive/adapter/filter tests. Current test source exists at `tests/CVFlow.Application.Tests/Auth/JobAccessAuthorizerTests.cs`, `tests/CVFlow.Api.Tests/Auth/HttpContextCurrentUserTests.cs` and `tests/CVFlow.Api.Tests/Auth/RecruitmentAccessExceptionFilterTests.cs`. These exercise fictional actors, policy, claim precedence and sanitized status mapping. `AuthorizationCoverageTests.cs` checks role attributes, not object ownership. None was executed during this milestone. Historical counts are not endpoint acceptance.

## 2. EF ownership mapping and physical-schema gate

| Question | Source fact | Physical status |
|---|---|---|
| Job ID | [Job.cs:8](D:/CVFlow/src/CVFlow.Domain/Entities/Job.cs:8) uses Guid; [JobConfiguration.cs:14](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Configurations/JobConfiguration.cs:14) maps PK id with ValueGeneratedNever. Npgsql convention implies UUID intent; no explicit UUID column-type declaration here. | Actual relation/type UNVERIFIED. |
| Creator | Job has **no CreatedBy property**. Configuration at 36 explicitly omits created_by. No shadow creator mapping was found. | Actual column UNVERIFIED. Application currently neither persists nor reads ownership. |
| Canonical DDL | [DDL.sql:104](D:/CVFlow/docs/source-of-truth/DDL.sql:104) defines jobs; at 123, created_by UUID is nullable and has no creator-producing default. | Canonical definition is not proof of deployed schema. Configuration comment about defaults does not establish creator attribution. |
| Table/schema | JobConfiguration:12 uses ToTable("jobs") without schema. [CVFlowDbContext.cs:38](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/CVFlowDbContext.cs:38) applies entity configurations. No explicit default schema/global Job authorization filter found. | Actual schema/unqualified resolution/search_path UNVERIFIED. Do not guess public or change mapping schema without confirmation. |
| Configuration | Program:23–24 reads key ConnectionStrings:DefaultConnection, passed to Infrastructure/Npgsql. Only source/key names reviewed. | No connection string, secret store or environment credential values read. Effective Development target/principal/transport not established. |
| Persistence | [JobRepository.cs:20](D:/CVFlow/src/CVFlow.Infrastructure/Jobs/JobRepository.cs:20): Add/Save; Get uses ID only at 26; Update at 36 applies DbSet.Update then Save. | No owner predicate. Future mapping must preserve creator across full-entity updates. Runtime round-trip/write behavior UNVERIFIED. |
| Migrations | No migration/model-snapshot evidence establishing deployed creator compatibility found in the inspected source inventory. | Do not infer column absence; no migration/backfill/reset authorized. |

Before creator persistence/reader wiring: require current operator evidence or separately approved catalog-only inspection of the exact intended database, schema/relation, inspection principal and application principal. Confirm id UUID, created_by UUID/nullability, defaults/generated behavior/triggers, schema/search_path and relevant column SELECT/INSERT/UPDATE privileges. Catalog privileges do not prove runtime persistence. Historical cvflow_test results are not Development schema evidence. Missing/incompatible column or unknown target means **STOP**, request a separately reviewed schema plan; never silently create/backfill it.

SchemaInspector compilation is currently blocked by its project guard; even a corrected build would not authorize a connection. AuthenticationGate remains closed and any approved future credential mechanism/SQL execution is a separate boundary.

## 3. Sensitive endpoint coverage

All 16 routes below have Recruiter/Admin role authorization, but **no effective Creator-only guard in their traced controller/service/query path**. Priority P0 denotes candidate PII, mutations or side effects; P1 denotes remaining protected reads. Both must be fixed before a public beta. Controller anchors establish exact routes; service anchors identify first protected operations. No GET job-list, DELETE job, or additional review endpoint is invented.

| # | HTTP route; controller/action | Authoritative parent / current guarded status | Protected operation and placement requirement | Proposed test / priority |
|---|---|---|---|---|
| 1 | POST `/api/jobs`; [JobsController.Create:32](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:32) | New Job; trusted actor gate/attribution missing | [JobService.CreateJobAsync:19](D:/CVFlow/src/CVFlow.Application/Jobs/JobService.cs:19) creates at 21, saves at 27. Require actor before constructing/persisting; stamp actual actor, not client owner. | Creation identity, zero denied writes; P0 |
| 2 | GET `/api/jobs/{id:guid}`; JobsController.Get:44 | id; missing | JobService.GetJobAsync:32 reads full Job at 34. Guard first. | Owner/Admin/null/foreign/missing; P1 |
| 3 | PUT `/api/jobs/{id:guid}`; JobsController.Update:55 | id; missing | JobService.UpdateJobAsync:40 reads at 42, writes at 49. Guard before both; creator unchanged. | Mutation/call order/creator preservation; P0 |
| 4 | PATCH `/api/jobs/{id:guid}/status`; JobsController.ChangeStatus:69 | id; missing | JobService.ChangeJobStatusAsync:54 reads at 56, writes at 61. Guard before writes and unchanged-status success. | Status/no-op denial; P0 |
| 5 | POST `/api/jobs/{id:guid}/analyze`; JobsController.Analyze:98 | id; missing | [AnalyzeJobDescriptionService:25](D:/CVFlow/src/CVFlow.Application/Jobs/Analysis/AnalyzeJobDescriptionService.cs:25) full Job read at 27 then processing enqueue. Guard before JD/AI job access. | Zero queue insertion on denial; P0 |
| 6 | GET `/api/jobs/{id:guid}/requirements`; JobsController.GetRequirements:117 | id; missing | [JobRequirementService:23](D:/CVFlow/src/CVFlow.Application/Jobs/Requirements/JobRequirementService.cs:23) full Job then requirements read. Guard first. | Versioned read isolation; P1 |
| 7 | PUT `/api/jobs/{id:guid}/requirements`; JobsController.EditRequirements:129 | id; missing | JobRequirementService.SaveEditedVersionAsync:66 reads at 68, saves at 103. Guard before reads/version conflict/write. | Versions/concurrency/zero denied writes; P0 |
| 8 | POST `/api/jobs/{id:guid}/requirements/confirm`; JobsController.ConfirmRequirements:161 | id; missing | JobRequirementService.ConfirmVersionAsync:108 reads at 110 then confirms. Guard before reads, already-confirmed/no-op behavior. | Confirmation/no-op denial; P0 |
| 9 | POST `/api/jobs/{id:guid}/screening-runs`; JobsController.StartScreeningRun:186 | id; missing | [StartScreeningService:35](D:/CVFlow/src/CVFlow.Application/Screening/StartScreeningService.cs:35): Job/requirements/eligibility then run+AI persistence. Guard before eligibility; retain job-specific candidate checks. | Cross-job candidate substitution, queue/write isolation; P0 |
| 10 | POST `/api/jobs/{jobId:guid}/resumes`; [ResumesController.Upload:26](D:/CVFlow/src/CVFlow.Api/Controllers/ResumesController.cs:26) | jobId; existence-only | [UploadResumeService.UploadAsync:42](D:/CVFlow/src/CVFlow.Application/Resumes/UploadResumeService.cs:42): existence at 44, request enumeration at 51, storage at 104, duplicate lookup at 126, persistence later. Guard before enumeration/storage/hash/idempotency; controller's stream projection is deferred. | No file stream/storage/queue on denial; compensation preserved; P0 |
| 11 | GET `/api/screening-runs/{runId:guid}/results`; [ScreeningRunsController.GetResults:47](D:/CVFlow/src/CVFlow.Api/Controllers/ScreeningRunsController.cs:47) | persisted run.JobId; missing | [RecruiterReviewQueryService:22](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Queries/RecruiterReviewQueryService.cs:22): full run at 24, results at 33, candidate name/email projection at 50–51. Resolve minimal parent and authorize before protected query. | Run→Job/PII suppression; P0 |
| 12 | GET `/api/screening-runs/{runId:guid}/results/{candidateId:guid}`; ScreeningRunsController.GetResultDetail:62 | persisted run.JobId plus result membership; missing | RecruiterReviewQueryService:65 reads run at 67, global candidate at 76 **before** membership/result at 85. Authorize parent then validate candidate-in-run before PII/resume/evidence. | Cross-run/candidate substitution; P0 |
| 13 | POST `/api/screening-runs/{runId:guid}/candidates/{candidateId:guid}/copilot/ask`; ScreeningRunsController.AskCopilot:91 | persisted run.JobId plus membership; missing | [RecruiterCopilotService.AskAsync:33](D:/CVFlow/src/CVFlow.Application/Copilot/Services/RecruiterCopilotService.cs:33): context before AI. [CopilotContextQueryService:23](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Queries/CopilotContextQueryService.cs:23) reads run 28/candidate 43 before membership 52, parsed CV 64. Guard both public service/context entry points before protected reads/provider; normalize message-based 404 at controller 140. | Context/AI call order, direct context invocation; P0 |
| 14 | POST `/api/jobs/{jobId:guid}/candidates/{candidateId:guid}/decision`; [CandidatesController.RecordDecision:64](D:/CVFlow/src/CVFlow.Api/Controllers/CandidatesController.cs:64) | jobId plus screened candidate relationship; missing | [CandidateDecisionService:19](D:/CVFlow/src/CVFlow.Application/Decisions/CandidateDecisionService.cs:19): screening predicate at 28, write at 34. Controller supplies current user, but service accepts raw actorUserId. Authorize first; derive audit actor internally. | Job/candidate relation and actor spoof denial; P0 |
| 15 | POST `/api/interviews`; [InterviewsController.Create:35](D:/CVFlow/src/CVFlow.Api/Controllers/InterviewsController.cs:35) | body jobId plus candidate decision; missing | [InterviewApplicationService.CreateInterviewAsync:30](D:/CVFlow/src/CVFlow.Application/Interviews/InterviewApplicationService.cs:30): latest decision 36, caller-supplied createdBy, save 55. Guard Job before decision, derive creator internally; Shortlist remains required. | Ownership, relationship, slots/audit attribution; P0 |
| 16 | POST `/api/interviews/{interviewId:guid}/approve`; InterviewsController.Approve:92 | persisted interview.JobId; missing | InterviewApplicationService.ApproveInterviewAsync:59 full read 61; already-approved return 65–68; outbox follows. Minimal-parent guard must precede full read **and no-op** and outbox. | Foreign approved interview denied, zero outbox writes; P0 |

The publicly callable `JobRequirementService.GetRequirementsByVersionAsync:121` has no HTTP route but also needs an application guard. Protecting only controllers would leave direct service callers unprotected.

## 4. Confirmed gaps and bounded uncertainty

1. **Attribution/mapping gap:** no Job creator property, mapping, creation stamp or metadata reader. Minimal correction: nullable creator, explicit existing-column mapping, trusted creation path and minimal AsNoTracking projection reader. Missing record must remain distinct from legacy null creator. Do not add a creator field to HTTP DTOs.
2. **Enforcement gap:** services currently consult ID/existence/business state, not the Phase 01A authorizer. Required constructor injection and early guards are necessary; avoid optional dependencies, bypass constructors and permissive fakes in production DI.
3. **Child-resource/PII gap:** review/context queries read full records without parent authorization; global candidate is read before result membership. Use the authorizer-returned parent, revalidate child relationships in subsequent queries and reject substitution before PII/AI. Existing matching joins constrain some returned data; they do not establish recruiter ownership.
4. **Direct-call audit identity gap:** decision/interview creation accept actor arguments. Controller identity is server-derived, but direct service calls can provide arbitrary IDs. Remove those parameters from public application interfaces during the approved decision/interview batch; persistence still receives the service-derived actor.
5. **Error/no-op gap:** fixed filter exists, but current null NotFound and Copilot exception-message responses differ. Normalize syntactically valid foreign/missing resource responses to identical generic 404. Keep typed access failures outside per-file/catch translations. Guard before already-approved and other no-op branches. Equal status/body does not prove timing indistinguishability.
6. **Persistence/TOCTOU uncertainty:** fresh metadata checks do not atomically fence concurrent DB writers changing parent/creator or deleting a Job. No transfer API is proposed. Preserve current transactions; do not hold locks across AI calls. If concurrent ownership changes must be supported, require separate persistence/concurrency design, not an invented locking mechanism here.

### Worker, public and webhook boundaries

`ScreeningProcessingWorker.cs:106` uses `IJobRequirementPersistence.GetRequirementsByVersionAsync`, not the recruiter application wrapper. Keep internal worker claim/finalization and persistence access independent of HttpContext; do not fabricate an Admin actor for background workers. The interview dispatcher retains approval/current-decision checks; no dispatcher configuration, execution or provider activation is included.

[PublicInterviewsController.cs:17](D:/CVFlow/src/CVFlow.Api/Controllers/PublicInterviewsController.cs:17) is anonymous token-based access. InterviewApplicationService token validation at 90/112 precedes candidate/interview checks. Preserve this approved capability contract rather than attaching Recruiter ownership guards to candidate booking methods. The n8n webhook uses its separate HMAC/timestamp/idempotency boundary; this proposal does not change it. Source inspection does not prove current provider/dispatcher runtime configuration, and no real integration was invoked.

## 5. Maximum three future implementation batches

These are **proposed approval packages**, not a redefinition of canonical historical phase names. Original Phase 01B covers deferred creator mapping/persistence, concrete metadata reader and DI; later endpoint rollout belonged to subsequent phases. Combining core endpoint protection below requires explicit expanded source approval. No batch is authorized by this report.

### Batch 1 — ownership foundation and smallest create → get slice

Implement creation/attribution and owned GET first; complete existing PUT/status guards in the same package. Four endpoints (#1–4). Prerequisite: verified compatible physical schema and separately approved source/build/offline-test scope.

Exact likely files:

- `D:\CVFlow\src\CVFlow.Domain\Entities\Job.cs` — nullable Guid creator; trusted creation attribution; retain legacy null; no transfer operation.
- `D:\CVFlow\src\CVFlow.Infrastructure\Persistence\Configurations\JobConfiguration.cs` — explicitly map existing created_by UUID nullable; schema only if confirmed and approved; do not generate a migration.
- `D:\CVFlow\src\CVFlow.Application\Jobs\JobService.cs` — mandatory authorizer; trusted actor on creation; Job guards before full reads and changes.
- **NEW** `D:\CVFlow\src\CVFlow.Infrastructure\Persistence\Queries\JobAccessMetadataReader.cs` — scalar Job creator and run/interview parent projections, AsNoTracking; no candidate/CV/description join.
- `D:\CVFlow\src\CVFlow.Infrastructure\DependencyInjection.cs` — scoped reader/authorizer registrations using existing Phase 01A contracts.
- `D:\CVFlow\src\CVFlow.Api\Controllers\JobsController.cs` — only necessary generic missing-resource response normalization, not business logic.
- `D:\CVFlow\src\CVFlow.Infrastructure\Jobs\JobRepository.cs` — conditional narrowly scoped change **only if** mapping review shows full Update can alter creator; enforce creator preservation without changing other update semantics.

Proposed tests (NEW unless already existing): `tests/CVFlow.Application.Tests/Jobs/JobCreationIdentityTests.cs`, `tests/CVFlow.Application.Tests/Auth/JobOperationsAuthorizationTests.cs`, `tests/CVFlow.Infrastructure.Tests/Queries/JobAccessMetadataReaderOfflineTests.cs`, `tests/CVFlow.Infrastructure.Tests/Jobs/JobOwnershipModelTests.cs`; update existing `tests/CVFlow.Api.Tests/Controllers/JobsControllerTests.cs` and `tests/CVFlow.Infrastructure.Tests/Jobs/JobRepositoryTests.cs` source only as required. Real JobRepository execution remains separately DB-gated. Existing primitive/adapter/filter tests remain intact.

Acceptance: trusted Recruiter/Admin creator stored in entity; body/query/header cannot choose owner; no identity means no persistence; owned GET succeeds, foreign/missing generic 404; Admin can read null legacy; update/status never transfer/reset creator; metadata shape is minimal and missing/null distinction preserved; production DI has no test fake/optional bypass. Offline model tests prove mapping intent, not deployed compatibility or round-trip SQL.

Risk/rollback: newly mapped column affects all Job materialization and update paths; stop on incompatible schema. Revert only this reviewed source patch if necessary; no automatic database rollback/backfill. Reverting guards reopens exposure and is not a safe public-beta state.

### Batch 2 — pipeline, screening review and Copilot

Nine endpoints (#5–13), plus direct historical-requirements method. Depends on Batch 1 foundation; does not declare complete isolation before Batch 3.

Exact likely source files:

- `D:\CVFlow\src\CVFlow.Application\Jobs\Analysis\AnalyzeJobDescriptionService.cs`
- `D:\CVFlow\src\CVFlow.Application\Jobs\Requirements\JobRequirementService.cs`
- `D:\CVFlow\src\CVFlow.Application\Resumes\UploadResumeService.cs`
- `D:\CVFlow\src\CVFlow.Application\Screening\StartScreeningService.cs`
- `D:\CVFlow\src\CVFlow.Infrastructure\Persistence\Queries\RecruiterReviewQueryService.cs`
- `D:\CVFlow\src\CVFlow.Application\Copilot\Services\RecruiterCopilotService.cs`
- `D:\CVFlow\src\CVFlow.Infrastructure\Persistence\Queries\CopilotContextQueryService.cs`
- `D:\CVFlow\src\CVFlow.Api\Controllers\JobsController.cs`, `ResumesController.cs`, `ScreeningRunsController.cs` — only necessary failure normalization/catch compatibility.

Use constructor-injected authorizer; Job guard before Job/requirements/file/eligibility/enqueue access; run guard before review/context reads; confirm candidate result belongs to that authorized run before global candidate/parsed CV access. Preserve upload compensation, requirement versions, eligibility, scoring/citations and worker routing. Do not redesign raw persistence used by workers.

Tests: extend NEW `JobOperationsAuthorizationTests.cs`; NEW `tests/CVFlow.Application.Tests/Auth/CopilotAuthorizationTests.cs` and `tests/CVFlow.Infrastructure.Tests/Queries/RecruiterQueryAuthorizationOfflineTests.cs`; update existing `tests/CVFlow.Application.Tests/Copilot/RecruiterCopilotServiceTests.cs`, API Jobs/Resumes/ScreeningRuns controller tests and `tests/CVFlow.Infrastructure.Tests/Queries/RecruiterReviewQueryServiceTests.cs` as needed. Positive relational query tests and existing StartScreening/Copilot integration tests are source-compatibility work only until separately approved database execution.

Acceptance: denied calls perform no protected reads, stream access, storage, writes, queue insertion or AI invocation; result/candidate swapping cannot expose another run's data; owner/Admin positive behavior and historical requirements preserved; direct context and version service calls protected; generic 404 matches missing/foreign valid IDs. Negative query tests can use a deliberately unusable context to prove guard order; positive SQL translation remains unverified without relational tests.

Risk/rollback: changing query order and exception flow can affect existing responses; narrowly preserve valid business errors after access approval. Constructor updates must not create bypass overloads. Review a batch diff and revert source only on regression; keep public exposure contained while any unguarded routes remain.

### Batch 3 — decisions, interview creation/approval and final coverage

Three endpoints (#14–16). Depends on foundation and screened candidate relationships; public token/webhook/worker paths unchanged.

Exact likely source files:

- `D:\CVFlow\src\CVFlow.Application\Decisions\CandidateDecisionService.cs`
- `D:\CVFlow\src\CVFlow.Application\Interfaces\ICandidateDecisionService.cs`
- `D:\CVFlow\src\CVFlow.Api\Controllers\CandidatesController.cs`
- `D:\CVFlow\src\CVFlow.Application\Interviews\InterviewApplicationService.cs`
- `D:\CVFlow\src\CVFlow.Application\Interfaces\IInterviewApplicationService.cs`
- `D:\CVFlow\src\CVFlow.Api\Controllers\InterviewsController.cs`

Remove caller-supplied actor/createdBy application parameters, update every call site, derive audit attribution from trusted authorizer actor. Guard Job before decision/Shortlist reads; retain Shortlist rule for Admin too. Guard interview's authoritative parent before full read, Approved no-op and outbox enqueue. No old unguarded overload. Preserve candidate token booking and atomic slot behavior.

Tests: NEW `tests/CVFlow.Application.Tests/Auth/DecisionInterviewAuthorizationTests.cs`, NEW `tests/CVFlow.Api.Tests/Controllers/CreatorOnlyAuthorizationApiTests.cs`; update existing `tests/CVFlow.Application.Tests/Interviews/InterviewApplicationServiceTests.cs`, `tests/CVFlow.Infrastructure.Tests/Decisions/CandidateDecisionServiceTests.cs`, `tests/CVFlow.Api.Tests/Controllers/CandidateDecisionApiTests.cs`, `InterviewsControllerTests.cs`; constructor/call-site compatibility in `tests/CVFlow.Api.Tests/Integration/Automation/InterviewOutboxDispatcherTests.cs` only if required. The latter and other DB-connected tests must not be executed under an offline approval.

Acceptance: denied decision/interview calls cause no persistence/outbox/no-op success; audit identity cannot be spoofed by direct callers; foreign interview whose status is already Approved still returns generic 404; unrelated candidate substitution denied; valid owner/Admin behavior, Shortlist and existing token/booking behavior retained. A final route matrix covers all 16 paths using synthetic identities and fake providers, not actual services/credentials.

Risk/rollback: application signature changes require all legitimate callers/tests to compile; no change to HTTP owner fields since none are added. Shared interview service has public methods; ensure guards affect recruiter operations only. No automatic outbox/schema/service rollback.

## 6. Common acceptance and explicit authorization boundaries

Use fictional Recruiter A/Job Alpha, Recruiter B/Job Beta, Admin, null-creator Legacy and Missing; distinct runs/interviews; a candidate legitimately shared across two jobs plus candidates with no relationship. Test own/foreign/Admin/null/missing for every applicable operation. Require:

1. Invalid/missing actor and unsupported role deny before metadata/full data/effects; actual bearer/filter synthetic HTTP verification is separate from attribute reflection.
2. Foreign and missing syntactically valid identifiers have equal generic 404 status/body, including missing parent/result and mixed identifiers. No resource/creator/PII reason in denial bodies. Admin cannot bypass missing resources.
3. Positive assertions verify returned data and correct audit creator, not just an absence of exceptions; negative assertions verify call order and zero protected effects. Existing business validations remain after the access boundary.
4. Missing/null metadata is distinct; authoritative parent returned by the primitive is used consistently. No reusable permits/cached grants/client owner GUIDs.
5. Creator retained through ordinary update/status; no legacy backfill/transfer; no new schema, endpoints or tenant model.
6. Scoped DI resolves real implementations; every intended public service method is guarded. Historical unit passes do not certify a partial rollout.

**Approval still required:** exact physical target/principal/schema evidence or separately bounded metadata inspection; the selected source batch and expanded endpoint scope; application build and specified isolated offline tests; separately any database-writing regression/positive relational/HTTP runtime validation. Metadata-only approval is not permission for resets or writes. Credential/authentication mechanism and inspector execution need their own approval; building it does not open that gate. No WSL/provider/n8n/deployment or public beta activation is included. Do not expose candidate/recruiter data while known coverage gaps remain.

Files changed by 09H: **only this report**. Application source, tests, EF mappings and configuration unchanged. No database/SQL, WSL, network, secrets, runtime or tests accessed/executed. LEARN-001/LEARN-006 applied to evidence separation; no new authorization rule or unexecuted PASS claim.

**PHASE 01B IMPLEMENTATION PLAN READY — NOT IMPLEMENTED. Physical-schema compatibility and full resource isolation remain UNVERIFIED.**

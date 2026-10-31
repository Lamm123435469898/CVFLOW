# Creator-only authorization v1 — Phase 00 contract and impact analysis

Date: 2026-10-03. Task: BACKEND-SECURITY / CREATOR-ONLY-AUTHORIZATION-V1.

**Phase 00 only: report prepared from current source. No source edits, builds or tests.** The operator's attached request approves POL-01–POL-10 and explicitly requires separate approval before Phase 01. This report specifies proposed changes; none are implemented. No database, WSL, network, credential, provider or service operation occurred. The only file created is this report.

**Readiness:** the source-level contract is sufficiently defined to propose a small remediation. Mapping/persisting `jobs.created_by` against the deployed database remains **BLOCKED pending physical-schema evidence and separate authorization**. Phase 01 is not authorized by the policy approval alone. No security acceptance PASS is claimed.

## 1. Source reconciliation and evidence

Governing request: [attached phased remediation instruction](C:/Users/ADMIN/.codex/attachments/1a9535a5-9771-4cc4-99d2-5d8a3e734e97/Pasted%20text.txt), especially sections 0, 2, 4 and Phase 00. Read the [existing audit](D:/CVFlow/docs/agent/cvflow_recruiter_resource_authorization_audit.md), PRD, Architecture, relevant DDL, master prompt, implementation rules and agent learnings; inspected current controllers, application interfaces/services, query/repository implementations, DI and affected test setup. No AGENTS.md was found by the workspace search; the preceding audit also checked ancestor/report paths.

| Evidence | Reconciliation with approved policy |
|---|---|
| [Architecture §33](D:/CVFlow/docs/source-of-truth/ARCHITECTURE.md:919) | Authorized Jobs and related resources only; the new operator-approved creator-only/Admin policy concretizes this requirement. No canonical document rewrite is performed. |
| [PRD authentication](D:/CVFlow/docs/source-of-truth/PRD.MD:71), [scope](D:/CVFlow/docs/source-of-truth/PRD.MD:58), [business rules](D:/CVFlow/docs/source-of-truth/PRD.MD:149) | JWT/roles remain; no multi-tenancy or sharing; existing shortlist, confirmation, concurrency and automation rules continue to apply to Admin as well as Recruiter. |
| [Implementation rules authorization/identity](D:/CVFlow/docs/agent/IMPLEMENTATION_RULES.md:1081) | Server-derived identity and protected-resource permission required; client IDs cannot become identity authority. |
| [Canonical jobs DDL](D:/CVFlow/docs/source-of-truth/DDL.sql:99) | `created_by UUID` exists in canonical definition, nullable, without a creator-producing default. No grant table is needed for the approved policy. |
| [Job entity](D:/CVFlow/src/CVFlow.Domain/Entities/Job.cs:6), [EF configuration](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Configurations/JobConfiguration.cs:36), [creation](D:/CVFlow/src/CVFlow.Application/Jobs/JobService.cs:19) | Entity/mapping omit creator; creation supplies no actor. The comment claiming database defaults handle omitted fields is insufficient for creator attribution: the canonical column has no such default. |
| [Current-user abstraction](D:/CVFlow/src/CVFlow.Application/Auth/ICurrentUser.cs:9), [adapter](D:/CVFlow/src/CVFlow.Api/Auth/HttpContextCurrentUser.cs:27) | Trusted GUID identity exists, but the interface has no role capability. Role must come from the validated server principal, not a new argument or request field. |
| [Program auth/DI](D:/CVFlow/src/CVFlow.Api/Program.cs:30), [Infrastructure DI](D:/CVFlow/src/CVFlow.Infrastructure/DependencyInjection.cs:26) | Current registrations resolve unguarded services/queries. No resource authorizer is registered. JWT validates signature/issuer/audience/lifetime and uses server role claims. |

**Differences from the audit:** no remediation of F01–F05 was found in the relevant current call paths. Routes still match the audit's 16 actions. The important change is authoritative **policy approval**, superseding the audit's POLICY UNDEFINED conclusion for future implementation. Historical audit/report files remain unchanged. Re-read source establishes the current behavior; historical line numbers are not used as proof of a new implementation. Small reference correction: InterviewPersistence approval method begins at line 60 and slot selection at line 85; the audit linked inside their bodies at 65/91. No source change is inferred from that citation discrepancy.

## 2. Approved behavioral contract

For each recruiter application entry point:

1. Resolve authenticated identity from the trusted scoped current-user adapter. Missing identity, malformed/empty GUID or absent authenticated context fails with the application equivalent of **401**, before metadata reads/effects.
2. Require Recruiter or Admin using the validated principal's roles. Unsupported authenticated roles fail **403**, before resource metadata lookup. Admin still requires a valid authenticated GUID.
3. Resolve only minimal authoritative parent metadata. A missing Job, Run, Interview or parent Job fails **404**. Admin cannot authorize a nonexistent object.
4. Admin may use existing operations on any existing Job, including null-creator jobs. Recruiter requires non-null `Job.CreatedBy == actor.UserId`; otherwise **404**. A GUID.Empty creator grants no valid caller access.
5. Related resources use that parent's Job grant, never Candidate-global permission or a supplied alternate JobId. A candidate attached to both Alpha and Beta is authorized independently through each job.
6. Only then load job content, candidate personal fields, resumes, requirements, screening evidence or decisions, or perform file/queue/AI/write/outbox effects. Preserve relationship/business checks after access succeeds. Authorization must precede no-op/idempotent success.

Job creation has no existing parent: require valid trusted Recruiter/Admin actor, populate `created_by` with that actor's actual ID, including for Admin. Do not add creator/owner fields to request DTOs or an ownership-transfer operation. Nullable creator is retained to represent legacy records; do not backfill.

No business-policy deviation is proposed. Application identity/role enforcement supplements, rather than replaces, API JWT/RBAC. Workers, public invitation token methods and signed integration callbacks retain their existing trust boundaries.

## 3. Exact endpoint and application impact matrix

All 16 actions currently have Recruiter/Admin controller role restrictions. `None` in the actor column means no trusted actor reaches the application operation today; controller role enforcement still applies. Proposed guard locations are inside the service/query method, before its first protected read/effect.

| # / phase | Method and exact route; controller evidence | Current actor and entry point | Proposed authorization placement and preserved behavior |
|---|---|---|---|
| 01 / 01 | POST `/api/jobs` — [JobsController:31](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:31) | None; JobService.CreateJobAsync:19 | Require trusted actor before new Job/AddAsync; write its ID to creator. Keep validation/201/Job response DTO. |
| 02 / 02 | GET `/api/jobs/{id:guid}` — [43](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:43) | None; JobService.GetJobAsync:32 | Job guard before ID-only full Job read/DTO. |
| 03 / 02 | PUT `/api/jobs/{id:guid}` — [54](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:54) | None; JobService.UpdateJobAsync:40 | Job guard before full lookup/mutation/save; creator cannot change through input. |
| 04 / 02 | PATCH `/api/jobs/{id:guid}/status` — [68](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:68) | None; JobService.ChangeJobStatusAsync:54 | Job guard before lookup/status mutation; retain syntax/status validation. |
| 05 / 02 | POST `/api/jobs/{id:guid}/analyze` — [97](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:97) | None; AnalyzeJobDescriptionService.AnalyzeJobDescriptionAsync:25 | Job guard before description read/queue insert; preserve authorized JD errors/202. |
| 06 / 02 | GET `/api/jobs/{id:guid}/requirements` — [116](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:116) | None; JobRequirementService.GetLatestRequirementsAsync:23 | Job guard before Job/requirement read. |
| 07 / 02 | PUT `/api/jobs/{id:guid}/requirements` — [128](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:128) | None; JobRequirementService.SaveEditedVersionAsync:66 | Job guard before full lookup/requirement write; preserve base-version check/new version/history. |
| 08 / 02 | POST `/api/jobs/{id:guid}/requirements/confirm` — [160](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:160) | None; JobRequirementService.ConfirmVersionAsync:108 | Job guard before lookup/confirmation; maintain versioned confirmation transaction. |
| 09 / 02 | POST `/api/jobs/{id:guid}/screening-runs` — [185](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:185) | None; StartScreeningService.StartScreeningAsync:35; body CandidateIds | Job guard before full Job/requirements/candidate eligibility queries/run+queue insert. Keep closed-job/confirmed-version and parsed-resume eligibility checks. |
| 10 / 02 | POST `/api/jobs/{jobId:guid}/resumes` — [ResumesController:24](D:/CVFlow/src/CVFlow.Api/Controllers/ResumesController.cs:24) | None; UploadResumeService.UploadAsync:42 | Job guard before requests enumeration/file streams/storage/persistence. Existing deferred file projection must stay deferred until permission succeeds. Preserve upload validation and compensation behavior. |
| 11 / 03 | GET `/api/screening-runs/{runId:guid}/results` — [ScreeningRunsController:46](D:/CVFlow/src/CVFlow.Api/Controllers/ScreeningRunsController.cs:46) | None; RecruiterReviewQueryService.GetScreeningResultsAsync:22 | Resolve Run→Job + creator metadata, authorize before full run/results/candidate join. Preserve ordering/resume-job scoping. |
| 12 / 03 | GET `/api/screening-runs/{runId:guid}/results/{candidateId:guid}` — [61](D:/CVFlow/src/CVFlow.Api/Controllers/ScreeningRunsController.cs:61) | None; RecruiterReviewQueryService.GetScreeningResultDetailAsync:65 | Run guard first; validate result membership before global candidate PII lookup. Missing membership/candidate yields generic 404. Preserve historical requirements/result evidence filters. |
| 13 / 03 | POST `/api/screening-runs/{runId:guid}/candidates/{candidateId:guid}/copilot/ask` — [81](D:/CVFlow/src/CVFlow.Api/Controllers/ScreeningRunsController.cs:81) | None; RecruiterCopilotService.AskAsync:33 → CopilotContextQueryService.GetContextAsync:23 | Mandatory run guard at both independently callable boundaries; context query checks membership before PII/CV text. Keep Completed-run, parsed-resume ambiguity and grounding checks. No AI on denied/missing pair. |
| 14 / 04 | POST `/api/jobs/{jobId:guid}/candidates/{candidateId:guid}/decision` — [CandidatesController:63](D:/CVFlow/src/CVFlow.Api/Controllers/CandidatesController.cs:63) | JWT actor passed as argument; CandidateDecisionService.RecordDecisionAsync:19 | Job guard first; actor for persistence derived from same trusted scoped identity, not caller argument. Preserve completed-screening eligibility, candidate lock/history/no-op. |
| 15 / 04 | POST `/api/interviews` — [InterviewsController:34](D:/CVFlow/src/CVFlow.Api/Controllers/InterviewsController.cs:34) | JWT actor argument; InterviewApplicationService.CreateInterviewAsync:30; body JobId/CandidateId | Job guard before latest decision read/slot creation; creator from trusted identity. Preserve exact job/candidate Shortlist and slot validation. |
| 16 / 04 | POST `/api/interviews/{interviewId:guid}/approve` — [91](D:/CVFlow/src/CVFlow.Api/Controllers/InterviewsController.cs:91) | Controller checks actor but drops it; InterviewApplicationService.ApproveInterviewAsync:59 | Resolve Interview→Job, guard before full interview read/already-approved return/state check/outbox transaction. |

**Additional relevant application entries discovered/confirmed:**

- [JobRequirementService.GetRequirementsByVersionAsync:121](D:/CVFlow/src/CVFlow.Application/Jobs/Requirements/JobRequirementService.cs:121) is publicly callable through IJobRequirementService although no controller route exposes it. Add the Phase 02 guard; do not protect only the three HTTP requirement methods.
- [CopilotContextQueryService.GetContextAsync:23](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Queries/CopilotContextQueryService.cs:23) and both review query methods are independently callable application interfaces. Their current Infrastructure location does not excuse a missing application contract guard. Constructor-inject the Application authorizer and enforce it there; no new query facade is necessary.
- No new relevant HTTP actions were found. There is no implemented reviewId, candidate profile/download/edit, standalone requirement-ID or GET interview-by-ID route. Request baseVersion and expectedVersion are concurrency inputs, not authority.
- CandidateEligibilityService and raw persistence interfaces are internal infrastructure capabilities used after guarded orchestration, not recruiter application use cases. Do not make them public HTTP authorization substitutes or introduce an unrestricted application overload to preserve tests.

### Boundaries explicitly excluded from recruiter gates

[ScreeningProcessingWorker:83](D:/CVFlow/src/CVFlow.Api/Workers/ScreeningProcessingWorker.cs:83) resolves raw IJobRequirementPersistence; line 106 reads historical requirements directly. It does not call JobRequirementService.GetRequirementsByVersionAsync. Protecting that application method therefore need not fabricate a worker actor or change worker persistence.

[InterviewOutboxDispatcherWorker](D:/CVFlow/src/CVFlow.Api/Workers/InterviewOutboxDispatcherWorker.cs:40) uses IInterviewPersistence and ICandidateDecisionPersistence, not recruiter application methods. Keep approval/active/shortlist delivery checks and existing claim fences. Do not add a fake Admin actor to worker scopes.

[PublicInterviewsController](D:/CVFlow/src/CVFlow.Api/Controllers/PublicInterviewsController.cs:15) calls InterviewApplicationService.GetAvailableSlotsAsync and SelectSlotAtomicAsync using invitation tokens. Only CreateInterviewAsync/ApproveInterviewAsync receive recruiter guards. Dependency construction must not require a live JWT; an absent HttpContext denies recruiter methods when called but must not prevent legitimate token methods. Preserve token/candidate/interview matching and SQL slot/interview/version predicates.

[N8nWebhooksController](D:/CVFlow/src/CVFlow.Api/Controllers/N8nWebhooksController.cs:27) uses signature/timestamp validation and raw persistence. No actor/grant changes there. None of these exclusions permits recruiter callers to select a bypass mode.

## 4. Smallest proposed shared boundary

**Reuse ICurrentUser; add one narrow authorizer and one narrow metadata read abstraction.** Existing IJobRepository returns a complete Job (including description), and existing interview/run read methods return full entities. Using them for pre-access resolution would read more than the approved metadata requirement. Expanding several unrelated repositories or adding global EF filters is unnecessary.

Proposed contracts (design names, not created files):

- Extend ICurrentUser with `bool IsInRole(string role)`, implemented solely by HttpContextCurrentUser against its authenticated validated ClaimsPrincipal. Preserve current nonempty GUID resolution. No request role/ID argument and no per-call allow boolean.
- `IJobAccessAuthorizer`: synchronous `Guid RequireRecruitmentActor()` plus `Task RequireJobAccessAsync(Guid jobId, CancellationToken)`, `Task<Guid> RequireRunAccessAsync(Guid runId, CancellationToken)` and `Task<Guid> RequireInterviewAccessAsync(Guid interviewId, CancellationToken)`. Indirect methods return the authorized authoritative JobId, not a reusable grant token. Each call takes resource ID only and independently resolves the scoped actor.
- `IJobAccessMetadataReader`: nullable **record** for existing job `{ JobId, CreatedBy? }`, nullable parent JobId projections for run/interview. A missing record is distinct from an existing null-creator job; returning only Guid? creator would conflate them and break Admin legacy access. Reject empty/unknown parents.
- Application `JobAccessAuthorizer` performs the approved role/creator/null rules and throws typed, sanitized failures. Infrastructure `JobAccessMetadataReader` uses AsNoTracking scalar projections (`id`, `created_by`, `job_id`) only. No Candidate/User/Resume join, description, CV, notes or audit snapshot is needed.
- `RecruitmentAccessException` carries a closed failure kind: Unauthenticated, UnsupportedRole or ResourceNotFound. Foreign resources and absent resources use the **same** ResourceNotFound kind/message; never include resource IDs, creator or candidate existence in exception output. Do not derive this exception from existing ArgumentException/InvalidOperationException/KeyNotFoundException branches which return business messages.
- API `RecruitmentAccessExceptionFilter` maps only this typed failure to 401/403/404, with one generic 404 result; existing business exceptions continue through existing handlers **after** successful authorization. This provides one mapping for all recruiter controllers rather than repeated catches. A registered filter is needed; merely defining an exception does not change HTTP behavior.

Ordinary job-related public method signatures can remain unchanged; constructor injection carries trusted identity through the authorizer. Decision `actorUserId` and interview `createdBy` method parameters are removed at Phase 04 (with interface/controller/test updates) so direct callers cannot spoof audit identity. Persistence methods retain their actor arguments: guarded services supply the server-derived actor. No old unguarded overload or optional authorization dependency is retained.

Phase 01 introduces the primitive and guards **job creation only**. Phases 02–04 wire remaining guards as listed. Adding the primitive does not mean existing unmodified actions become protected. Do not certify the backend mid-rollout as creator-isolated.

### Identity validation detail

JWT bearer currently validates token integrity/lifetime but does not require GUID sub in OnTokenValidated. HttpContextCurrentUser catches invalid sub only where consulted. Phase 01 should reuse the adapter's GUID resolver in a server-side token-validation hook, rejecting a missing/invalid identity before role authorization, so malformed identity produces 401 even when a role claim is present. Preserve raw-sub/NameIdentifier precedence and all current JWT settings. The authorizer also checks identity/roles for direct application calls and synthetic non-JWT contexts. No JWT role or identity is inferred from a request DTO. API role attributes remain in place.

### Race and trusted-code limits

No approved API changes creator or transfers ownership. A preliminary check still does not prove atomic authorization: another administrative database writer could change creator/parent relationships or delete a parent between reads and effects. Keep metadata reads fresh, avoid actor/grant caches, and verify that subsequent queries use the authoritative parent and same resource. Preserve existing transactions/concurrency; a second preliminary check is not equivalent to a transaction fence. If concurrently mutable ownership must be supported, stop for a separately scoped persistence design/approval. Do not hold transactions across AI/network calls. Source-level no-reassignment scope reduces the race surface but does not guarantee database immutability.

An application guard protects supported use-case entry points, not arbitrary malicious code with raw DbContext access or a replaced DI container. Do not claim raw internal persistence is a sandbox for untrusted plugins. New application/API paths must use the guarded boundary; workers remain explicitly trusted internal consumers.

## 5. Physical-schema gate

**Canonical schema supports the design without a new column; deployed schema support is NOT ESTABLISHED.** No database connection was made. No EF migration/snapshot proving the deployed Job creator column was found in the source inventory. Historical [TASK023E verification](D:/CVFlow/docs/agent/task023e_postgresql_verification_report.md:4) reports successful database tests, not current `jobs.created_by` type/nullability/mapping compatibility. Current JobRepository tests use a model that omits creator, so their historical success cannot prove the column exists. `CREATE TABLE IF NOT EXISTS` in DDL also does not repair an older existing table.

Before Phase 01 creator persistence/metadata mapping, require operator-supplied evidence or **separately approved read-only schema inspection** of the exact intended CVFlow database/schema: relation identity, `jobs.id`, `jobs.created_by` existence/type UUID/nullability, relevant defaults/generated behavior or triggers affecting creator, and ability of the configured application principal to read/write that existing column. Inspect metadata only; no application rows, secrets or ownership backfill. Do not run existing reset/provisioning scripts to obtain this evidence.

If creator column is absent/incompatible, stop; do not generate/apply a migration under Phase 01 approval. Request a separately reviewed schema plan. If column is compatible, a nullable `Guid? CreatedBy` entity mapping can use it without a schema mutation, retaining null legacy values. Physical round-trip persistence remains unverified until separately approved isolated database tests. Offline EF model metadata checks prove mapping intent only.

The policy is already approved; do not request its approval again. The missing physical evidence and phase execution authorization are separate gates. Pure policy/unit work can be scoped separately if the operator elects to defer schema inspection, but must not be reported as completed creator persistence.

## 6. Exact proposed file impact by phase

Paths below are proposed future changes. **No listed source/test file was edited in Phase 00.** New files are marked NEW. Names may be finalized in the approved phase report; changing the policy/boundary needs review.

| Phase | Exact file | Minimum change |
|---|---|---|
| 01 | [ICurrentUser.cs](D:/CVFlow/src/CVFlow.Application/Auth/ICurrentUser.cs) | Add trusted IsInRole capability; no ASP.NET dependency. |
| 01 | [HttpContextCurrentUser.cs](D:/CVFlow/src/CVFlow.Api/Auth/HttpContextCurrentUser.cs) | Resolve roles from validated principal; share existing GUID resolver with JWT validation hook. |
| 01 | [Job.cs](D:/CVFlow/src/CVFlow.Domain/Entities/Job.cs) | Add nullable creator attribution compatible with legacy null; no transfer method. |
| 01, schema gated | [JobConfiguration.cs](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Configurations/JobConfiguration.cs) | Map existing creator column explicitly after physical compatibility established; no migration. |
| 01 then 02 | [JobService.cs](D:/CVFlow/src/CVFlow.Application/Jobs/JobService.cs) | Required authorizer constructor; Phase 01 actor/creator for Create only; Phase 02 guards other three operations. |
| 01 NEW | `D:\CVFlow\src\CVFlow.Application\Auth\IJobAccessAuthorizer.cs` | Narrow guarded use-case contract. |
| 01 NEW | `D:\CVFlow\src\CVFlow.Application\Auth\IJobAccessMetadataReader.cs` | Minimal job-access record and parent projection contract. |
| 01 NEW | `D:\CVFlow\src\CVFlow.Application\Auth\JobAccessAuthorizer.cs` | Fixed creator-only/Admin/null policy with scoped current-user dependency. |
| 01 NEW | `D:\CVFlow\src\CVFlow.Application\Exceptions\RecruitmentAccessException.cs` | Typed 401/403/generic-404 failure; no protected details. |
| 01 NEW, schema gated | `D:\CVFlow\src\CVFlow.Infrastructure\Persistence\Queries\JobAccessMetadataReader.cs` | Project Job creator and Run/Interview JobId only. |
| 01 NEW | `D:\CVFlow\src\CVFlow.Api\Auth\RecruitmentAccessExceptionFilter.cs` | Consistent typed failure mapping; never return exception details. |
| 01 | [Program.cs](D:/CVFlow/src/CVFlow.Api/Program.cs) | Register scoped authorizer and exception filter; identity-validation hook. Retain role/JWT boundaries. |
| 01 | [DependencyInjection.cs](D:/CVFlow/src/CVFlow.Infrastructure/DependencyInjection.cs) | Register scoped metadata reader; no worker/provider registration changes. |
| 02 | [AnalyzeJobDescriptionService.cs](D:/CVFlow/src/CVFlow.Application/Jobs/Analysis/AnalyzeJobDescriptionService.cs) | Required authorizer, pre-JD/pre-queue guard. |
| 02 | [JobRequirementService.cs](D:/CVFlow/src/CVFlow.Application/Jobs/Requirements/JobRequirementService.cs) | Guard all four public methods, including historical version read. |
| 02 | [UploadResumeService.cs](D:/CVFlow/src/CVFlow.Application/Resumes/UploadResumeService.cs) | Required authorizer; check before enumerating input/try loops that could swallow access errors. |
| 02 | [StartScreeningService.cs](D:/CVFlow/src/CVFlow.Application/Screening/StartScreeningService.cs) | Required authorizer; guard before protected lookup/eligibility/run queue work. |
| 03 | [RecruiterReviewQueryService.cs](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Queries/RecruiterReviewQueryService.cs) | Guard both query entries; membership-first candidate loading. |
| 03 | [CopilotContextQueryService.cs](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Queries/CopilotContextQueryService.cs) | Mandatory run access before context; membership before candidate; sanitized missing-pair behavior. |
| 03 | [RecruiterCopilotService.cs](D:/CVFlow/src/CVFlow.Application/Copilot/Services/RecruiterCopilotService.cs) | Guard AskAsync before context/AI; avoid existing message-based not-found translation for access failures. |
| 03 | [ScreeningRunsController.cs](D:/CVFlow/src/CVFlow.Api/Controllers/ScreeningRunsController.cs) | Generic not-found mapping for missing membership; retain authorized context/business/provider error contract. |
| 04 | [CandidateDecisionService.cs](D:/CVFlow/src/CVFlow.Application/Decisions/CandidateDecisionService.cs), [ICandidateDecisionService.cs](D:/CVFlow/src/CVFlow.Application/Interfaces/ICandidateDecisionService.cs) | Guard first; remove actor argument from application operation; trusted actor still passed to persistence. |
| 04 | [CandidatesController.cs](D:/CVFlow/src/CVFlow.Api/Controllers/CandidatesController.cs) | Update service call, keep trusted response actor; generic missing relation mapping before current conflict branch. |
| 04 | [InterviewApplicationService.cs](D:/CVFlow/src/CVFlow.Application/Interviews/InterviewApplicationService.cs), [IInterviewApplicationService.cs](D:/CVFlow/src/CVFlow.Application/Interfaces/IInterviewApplicationService.cs) | Guard two recruiter methods, remove supplied creator argument; leave public-token method signatures/semantics unchanged. |
| 04 | [InterviewsController.cs](D:/CVFlow/src/CVFlow.Api/Controllers/InterviewsController.cs) | Update creation call; replace string-based missing-interview handling with typed generic 404; preserve authorized 409/422 errors. |

No necessary production changes identified for JobsController/ResumesController signatures under the scoped-identity design: the registered exception filter handles access failures, and services enforce them. No changes needed to ordinary IJobRepository/JobRepository signatures; entity mapping supplies creator on Add. IJobRequirementService, IStartScreeningService, IUploadResumeService, IRecruiterReviewQueryService, ICopilotContextQueryService and IRecruiterCopilotService operation signatures can remain unchanged. Their implementations/constructors change. Do not add role/actor parameters to those interfaces.

Raw JobRequirementPersistence, ResumePersistence, ScreeningRunPersistence, CandidateDecisionPersistence, InterviewPersistence and their interfaces keep transaction/worker semantics. A specific later race fix could require persistence edits, but is not silently included. CVFlowDbContext already applies configurations; no additional model hook is necessary. No request/response DTO, migration, schema, canonical document, credential wrapper, B5, n8n or frontend change is proposed.

## 7. Test, mock, constructor and DI impact

Constructor changes are mandatory and must not be softened to optional guard/default bypass parameters. Existing direct construction sites and mocks require explicit fictional current-user/access fixtures. A fake authorizer is suitable for old business-unit isolation, but security tests must exercise the **real** authorizer against a fake metadata reader; otherwise they only test a mocked allow/deny assumption.

| Existing exact files | Impact / execution boundary |
|---|---|
| [JobsControllerTests.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/JobsControllerTests.cs), [JobsControllerRequirementTests.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/JobsControllerRequirementTests.cs), [JobsControllerScreeningTests.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/JobsControllerScreeningTests.cs) | JobService constructed through DI or directly (requirement test line 26). Supply scoped identity/authorizer; fictional Job creators must match positive-test actors. Mock-only controller tests do not validate application enforcement. |
| [FakeJobRepository.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Helpers/FakeJobRepository.cs), [TestAuthHandler.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Helpers/TestAuthHandler.cs), [SafeWebApplicationFactory.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Helpers/SafeWebApplicationFactory.cs) | Reuse existing identity mechanism; add isolated fake metadata reader rather than expanding ordinary repository API. Safe factory removes IHostedService, but does not remove real database/AI/storage registrations by itself. Every selected test must replace reachable live dependencies. |
| [JwtPipelineTests.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/JwtPipelineTests.cs), [RbacTests.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/RbacTests.cs), [AuthorizationCoverageTests.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/AuthorizationCoverageTests.cs) | Check malformed GUID hook, 401/403 distinctions and retained endpoint boundaries. Reflection attributes or decoded-token assertions are insufficient for resource acceptance. JWT tests may use fictional signing keys in a reviewed in-memory host; never load real secrets. |
| [ScreeningRunsControllerTests.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/ScreeningRunsControllerTests.cs), [CopilotApiTests.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/CopilotApiTests.cs), [RecruiterCopilotServiceTests.cs](D:/CVFlow/tests/CVFlow.Application.Tests/Copilot/RecruiterCopilotServiceTests.cs) | Update constructor/setup and generic missing/denied errors; service test constructor line 29 gains authorizer. Use fake context/AI and assert AI never called on denial. |
| [CandidateDecisionApiTests.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/CandidateDecisionApiTests.cs), [InterviewsControllerTests.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/InterviewsControllerTests.cs), [InterviewApplicationServiceTests.cs](D:/CVFlow/tests/CVFlow.Application.Tests/Interviews/InterviewApplicationServiceTests.cs), [PublicInterviewsControllerTests.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/PublicInterviewsControllerTests.cs) | Remove application actor arguments from mock expressions; preserve audit actor assertions and token boundary. Interview unit constructor line 28 gains authorizer. Test public methods with no authenticated recruiter and valid synthetic invitation inputs. |
| [ResumesControllerTests.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/ResumesControllerTests.cs) | Mocked upload operation stays signature compatible; add separate real-service in-process tests with fake storage/persistence and deferred-input spy. |
| [JobRepositoryTests.cs](D:/CVFlow/tests/CVFlow.Infrastructure.Tests/Jobs/JobRepositoryTests.cs), [StartScreeningServiceIntegrationTests.cs](D:/CVFlow/tests/CVFlow.Infrastructure.Tests/Persistence/StartScreeningServiceIntegrationTests.cs), [RecruiterReviewQueryServiceTests.cs](D:/CVFlow/tests/CVFlow.Infrastructure.Tests/Queries/RecruiterReviewQueryServiceTests.cs), [CopilotContextQueryServiceIntegrationTests.cs](D:/CVFlow/tests/CVFlow.Infrastructure.Tests/Persistence/Queries/CopilotContextQueryServiceIntegrationTests.cs), [CandidateDecisionServiceTests.cs](D:/CVFlow/tests/CVFlow.Infrastructure.Tests/Decisions/CandidateDecisionServiceTests.cs), [InterviewOutboxDispatcherTests.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Integration/Automation/InterviewOutboxDispatcherTests.cs) | Source/constructor compatibility may need updates in the relevant phases, but execution remains BLOCKED: real DB/reset dependencies. The dispatcher integration test directly creates InterviewApplicationService at line 66 and must not gain a bypass constructor. |

Proposed new offline test files, subject to the phase's approval:

- Phase 01: `D:\CVFlow\tests\CVFlow.Application.Tests\Auth\JobAccessAuthorizerTests.cs`, `D:\CVFlow\tests\CVFlow.Application.Tests\Jobs\JobCreationIdentityTests.cs`; `D:\CVFlow\tests\CVFlow.Api.Tests\Auth\HttpContextCurrentUserTests.cs`, `D:\CVFlow\tests\CVFlow.Api.Tests\Auth\RecruitmentAccessExceptionFilterTests.cs`; isolated fake metadata/current-user helpers under the corresponding test project. Creator EF model metadata test may inspect the model without opening a connection; any round-trip test remains separately gated.
- Phase 02: `D:\CVFlow\tests\CVFlow.Application.Tests\Auth\JobOperationsAuthorizationTests.cs`, with fake repositories/storage/eligibility/queues and call-order spies.
- Phase 03: `D:\CVFlow\tests\CVFlow.Application.Tests\Auth\CopilotAuthorizationTests.cs` and `D:\CVFlow\tests\CVFlow.Infrastructure.Tests\Queries\RecruiterQueryAuthorizationOfflineTests.cs`. The latter can prove denied guards precede DbContext access using a deliberately unusable context; it cannot prove successful SQL behavior. Positive query integration stays BLOCKED without an approved relational environment.
- Phase 04: `D:\CVFlow\tests\CVFlow.Application.Tests\Auth\DecisionInterviewAuthorizationTests.cs`.
- Phase 05: `D:\CVFlow\tests\CVFlow.Api.Tests\Controllers\CreatorOnlyAuthorizationApiTests.cs`, parameterized over applicable routes with fake live dependencies and fictional identities/resources.

Before any future command: inspect project/test initialization and selected reachable dependency graphs, confirm no reset fixtures or real hosted workers can execute, disable automatic restore/network operations, and establish available tooling/cache. Do not run solution-wide suites or these existing wrappers as an offline shortcut. [PostgreSqlTestDatabase.ResetAsync:74](D:/CVFlow/tests/CVFlow.Infrastructure.Tests/Persistence/PostgreSqlTestDatabase.cs:74) deletes application rows and must remain unexecuted. Test counts in historical TASK023E reports are not fresh evidence here.

## 8. Denial and response mapping

For syntactically valid resource requests, unauthorized-existing and nonexistent targets produce the **same 404 status and generic body**, such as `{ "error": "Resource not found." }`, without resource/candidate/creator IDs, policy reason or exception message. The proposed filter serializes a fixed response, not the exception contents. Normalize existing null returns/missing-parent/missing-pair branches on recruiter routes to that same result during their phase; otherwise framework NotFound and custom exception responses can diverge.

Missing/malformed identity maps 401; authenticated unsupported role maps 403. Direct application calls receive typed equivalent failures; they do not need HttpContext or a controller to deny. Integration/token routes retain existing 401/other contracts and must not be swept into recruiter changes.

Resource-independent malformed-input validation can still return existing 400 before the action; it must behave identically for absent and foreign resources and reveal no resource-dependent information. Resource-dependent business checks occur after access: preserve existing authorized 400/409/422/provider errors. Missing candidate/run membership uses generic 404 rather than a global candidate-existence message. Copilot's authorized pending-run/ambiguous-resume/invalid-context error behavior remains; authorization executes before those distinctions.

Typed access failures must escape upload per-file catches, Copilot message-based catch filters and controller InvalidOperationException/ArgumentException branches. Keep them distinct rather than translating denied access into 400, 409 or 500. Logs for denied/absent requests must not contain candidate PII, ownership values or differences exposed to clients; detailed exception logging is unnecessary. Do not promise timing indistinguishability: query latency may differ. Equal status/body alone is not a proof of zero side channel.

## 9. Precise acceptance cases — planned, not executed

Fictional fixtures: Recruiter A owns Alpha; Recruiter B owns Beta; Admin X owns a newly created Gamma but can access all existing jobs; Legacy has null creator. Candidate Shared has valid relationships/results in both Alpha and Beta; other candidates belong only to their respective job. Distinct runs/interviews map authoritatively to each job. No real CV or keys.

| Case / phase | Positive or negative assertion |
|---|---|
| Identity / 01 | Missing context, unauthenticated principal, missing/empty/malformed GUID: 401, no metadata/write calls. Valid unsupported role: 403, no metadata calls. Admin without valid ID: 401. Preserve raw-sub-first resolution; a malformed primary must not silently become another identity via fallback. |
| Primitive / 01 | A→Alpha and B→Beta allowed; A→Beta/B→Alpha denied generic not-found; both denied Legacy; Admin allows Alpha/Beta/Legacy; absent Job denied for Admin as well. Unknown parent/empty parent denied. |
| Attribution / 01 | Recruiter-created Job stores recruiter ID; Admin-created Job stores Admin ID. Body/query/header spoof creator ignored/not bound; direct creation cannot supply arbitrary creator. Missing actor causes zero Add/Save. Null legacy creator retained. |
| Fixed role semantics / 01 | Actual principal IsInRole is authoritative. A caller cannot claim Admin through a use-case argument or request field. If validated principal contains Admin and Recruiter, Admin grant applies; unsupported roles never grant. |
| All Job actions / 02 | Exercise all nine Job-ID operations including upload plus historical-version direct method for owner, foreign recruiter, Admin, null legacy and absent targets. Denied calls touch only permitted metadata; zero full-job/requirements/eligibility reads, writes, storage or queue insertions. |
| Upload / 02 | Denial occurs before deferred input enumeration/OpenReadStream and fake SaveFileAsync. Authorized upload retains existing validations and compensation; no authorization exception becomes a per-file rejection. |
| Screening membership / 02 | Authorized Alpha + Beta-only candidateIds rejected by existing eligibility; Shared through Alpha allowed according to existing parsing/confirmation rules; access to Alpha does not grant initiating Beta. |
| Run routes / 03 | Foreign valid run+candidate pair denied before PII/CV/evidence/AI; list denied with runId alone. Same Shared candidate under foreign Beta remains denied. Missing run and foreign run produce equal HTTP status/body. |
| Context/query direct calls / 03 | Direct review list/detail and direct GetContextAsync cannot skip guard; invalid/denied actor precedes any DbContext protected query. Missing membership rejected before Candidate PII query. Positive relational query behavior separately BLOCKED, not inferred from mocks. |
| Authorized Copilot / 03 | Completed authorized pair with unambiguous synthetic resume uses fake AI exactly as before; authorization denial and missing pair invoke AI zero times; citation validation still applies. |
| Decision / 04 | Foreign valid screened pair denied before screened query/lock/write; authorized pair keeps existing eligibility/audit behavior. Identical prior decision does not permit unauthorized no-op success. Direct application call cannot spoof audit user. |
| Interview create / 04 | Authorized exact job/candidate Shortlist creates interview/slots with trusted creator; foreign valid Shortlist denied without decision read/write; Admin must satisfy Shortlist/slot validation. |
| Interview approve / 04 | Foreign interview denies before full read/outbox; missing/foreign same 404; already-approved foreign interview still denied. Authorized already-approved preserves no-op; approved action retains transactional outbox creation. |
| Token/webhook isolation / 04–05 | No recruiter context does not block valid synthetic public-token operation; wrong candidate/foreign slot/tampered token still rejected. HMAC callback validation remains independent. Use in-process fake requests only; no real webhook delivery. |
| Aggregate / 05 | In-memory HTTP checks for all 16 actions and role/JWT/denial body equality; assert protected output and call counts, not just status codes. Direct service/query tests remain part of acceptance. Missing deployed relational proof is explicitly BLOCKED. |

Positive tests must assert returned fields/audit actor and expected mutations; negative tests must assert no protected dependency calls or effects, including response/no-op success prevention. Constructor compilation or mocked controller responses cannot substitute for application enforcement. Phase reports give actual executed PASS/FAIL/BLOCKED counts, not a preserved historical count.

## 10. Phase gates, blockers and operator approval

| Gate | Current status | Required next evidence/authorization |
|---|---|---|
| Creator-only/Admin/legacy/404 policy | Approved by the attached user instruction | No policy reapproval needed. |
| Phase 00 report | Prepared by fresh source inspection | Operator review; no executable acceptance claim. |
| Existing physical creator column | **UNVERIFIED / persistence BLOCKED** | Operator-supplied current metadata evidence or separately approved read-only inspection of the intended database/schema/principal. No app-row reads, provisioning or reset. |
| Phase 01 source/tests | **NOT STARTED; awaiting explicit approval** | Approve identity/creator primitive and exact relevant proposed files/offline tests, subject to schema gate. Any incompatible schema requires a separate plan. |
| Phase 02–05 | **NOT STARTED; separately gated** | Specific approval and accepted predecessor; re-inspect repository/test safety each phase. |
| Database round-trip/relational acceptance | **BLOCKED in current offline scope** | Separate isolated fictional-data integration plan and execution authorization; never count fake tests as database proof. |

No missing business-policy decision blocks the narrow creator-only design. Remaining information is physical schema/principal compatibility and the verified offline execution/dependency inventory for the specifically approved test phase. Source can be planned now; schema mapping/persistence must stop at that prerequisite if evidence remains unavailable.

**Requested next authorization:** approve **Phase 01 only**, conditional on verified existing-column compatibility, or authorize a separate read-only physical-schema metadata check first. Approval must not be interpreted as permission for Phase 02, migrations, DB writes, WSL, live integrations, credentials, canonical-document rewrites or ownership backfill. If the operator prefers pure offline primitive preparation while schema evidence is pending, explicitly scope that as partial Phase 01; creator persistence remains blocked.

**STOP confirmed:** this invocation ends after Phase 00. No Phase 01 implementation or test execution has begun. Source security remediation remains unimplemented; B5/A02/A03 and C/D/E mappings/statuses are untouched.

## Verification and learnings

- Fresh evidence: source/document inspection and report preparation only. Build/test/runtime/database/provider verification: not executed.
- Tests executed: **0**; executed PASS **0**, FAIL **0**. Future creator round-trip/relational acceptance: **BLOCKED** pending separate evidence/authorization; not an executed test count.
- Compatibility risks: mandatory constructor additions, new DI dependencies, decision/interview application signature changes, fixture creators/roles, exception catch ordering, legacy null records, mixed public/recruiter service methods and ownership races. No broad refactor proposed.
- LEARN-001: do not equate report/source readiness with test PASS. LEARN-002: adversarial security proof needs actual executed tests. LEARN-006: inspect meaningful assertions and reset setup rather than historical counts. No new learning candidate; learning files unchanged.

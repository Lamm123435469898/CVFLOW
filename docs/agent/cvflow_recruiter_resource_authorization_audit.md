# CVFlow recruiter resource authorization audit

Date: 2026-10-03. Mode: read-only source audit; this report is the only created file.

**Conclusion:** the inspected recruiter routes enforce authenticated Recruiter/Admin roles, but their effective application/query/persistence paths do not enforce caller-to-job access. Candidate/run/job relationship checks exist and prevent several mismatched-ID operations; they do not establish the recruiter's permission to access the parent resource. This is a source-confirmed authorization gap against Architecture section 33. A cross-user exploit was not executed. The concrete access-grant policy is **POLICY UNDEFINED** in the reviewed canonical sources.

No API, build, test, database query, WSL, provider, network probe, migration or service was run. No application source, tests, credentials, configuration or historical evidence were modified. Runtime exploitation, deployed exposure and security acceptance remain **UNVERIFIED**. Historical suite totals are not evidence that object authorization works.

## 1. Governing requirements and access model

Read the master prompt, implementation rules, agent learnings, feature map, PRD, Architecture and relevant canonical DDL, then traced the current source. No AGENTS.md was found in the workspace or checked ancestor/report directories. Key requirements:

| Source | Existing requirement; interpretation boundary |
|---|---|
| [PRD authentication use cases](D:/CVFlow/docs/source-of-truth/PRD.MD:71) | Login checks credentials/account status; protected resources require JWT; Recruiter/Admin permissions are server-side. |
| [PRD scope](D:/CVFlow/docs/source-of-truth/PRD.MD:58) | Multi-tenancy is outside MVP scope. It must not be introduced as an assumed fix. |
| [Architecture section 33](D:/CVFlow/docs/source-of-truth/ARCHITECTURE.md:919) | Authenticated recruiter identity; authorization at Application/API boundary; recruiters may access only authorized Jobs and related resources. |
| [DDL Job notes and table](D:/CVFlow/docs/source-of-truth/DDL.sql:99) | `jobs.created_by` records authenticated recruiter identity; actual authorization is at application/API layer. The column is nullable, with no access-grant rule in this definition. |
| [Feature map authentication](D:/CVFlow/docs/agent/FEATURE_MAP.md:194) | Protected recruitment features require authentication; no creator/assignment/access matrix is specified here. |
| [PRD business rules](D:/CVFlow/docs/source-of-truth/PRD.MD:149) | Requirement confirmation, human decisions, shortlist eligibility, slot concurrency and automation isolation apply independently of resource authorization. |

**POLICY UNDEFINED:** no canonical definition found for creator-only access, shared recruiter access, explicit assignment, separate read/write grants, Admin access to every job, or handling legacy jobs without a creator. Architecture's authorized-resource restriction is explicit; the rule determining authorization is not. `created_by` is attribution, not an automatically established grant. Candidate assignment in [Architecture INV-07](D:/CVFlow/docs/source-of-truth/ARCHITECTURE.md:1200) means `Interview.candidate_id`, not recruiter assignment. Worker claim ownership is also unrelated to recruiter access.

### Identity propagation and alternate enforcement checks

1. [AuthService](D:/CVFlow/src/CVFlow.Application/Auth/AuthService.cs:25) verifies credentials and `IsActive` before token issuance. [JwtTokenGenerator](D:/CVFlow/src/CVFlow.Infrastructure/Auth/JwtTokenGenerator.cs:37) emits server-derived `sub` and role claims.
2. [Program.cs](D:/CVFlow/src/CVFlow.Api/Program.cs:71) validates signing key, issuer, audience and lifetime, preserves raw claims, and maps role claims. Authentication precedes authorization at lines 120–121. `AddAuthorization()` at line 95 adds no resource-specific policy/handler.
3. [HttpContextCurrentUser](D:/CVFlow/src/CVFlow.Api/Auth/HttpContextCurrentUser.cs:27) requires authenticated identity and a nonempty GUID, resolving raw `sub` then NameIdentifier at lines 60–72. Candidate decision and interview controllers use it. Jobs, upload and screening/review controllers do not pass an actor to their services.
4. The decision controller passes the authenticated actor to decision persistence; interview creation passes it as `createdBy`. These values provide attribution. Approval validates that an actor exists but passes only `interviewId` to the service.
5. [Application registrations](D:/CVFlow/src/CVFlow.Api/Program.cs:30) and [Infrastructure registrations](D:/CVFlow/src/CVFlow.Infrastructure/DependencyInjection.cs:26) select the implementations inspected below, without authorization decorators. Review/Copilot registrations are at lines 45–48; interviews at 57–59. The configured Copilot AI implementation is Gemini (line 40); its actual availability was not checked.
6. Source searches found no resource `AuthorizeAsync`, authorization handler, custom authorization/action filter, global actor query filter or per-caller database role/session setup. [CVFlowDbContext](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/CVFlowDbContext.cs:7) receives options, not identity, and applies entity configurations. No `HasQueryFilter` was found in source. Canonical DDL contains no RLS/CREATE POLICY rule. Running PostgreSQL policy/privilege state was **not inspected**, so an unobserved deployment control cannot be certified or ruled out. None is wired as recruiter-specific protection in the reviewed code.

## 2. Endpoint-to-resource authorization matrix

**R/A** below means the existing controller-level `[Authorize(Roles = "Recruiter,Admin")]`, not permission on an individual object. **Missing** means no caller/resource check in the traced effective source path. Identity column distinguishes actor propagation from role enforcement. There are 16 recruiter actions, 15 accepting an existing resource identifier; creation is included to assess attribution.

| Method and exact route | Identity reaching operation | Effective chain and existing relationship/business checks | Resource-level authorization before protected operation |
|---|---|---|---|
| POST `/api/jobs` | R/A; no actor | [JobsController:31](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:31) → [JobService:19](D:/CVFlow/src/CVFlow.Application/Jobs/JobService.cs:19) → JobRepository.Add. Creates Job without creator identity. | No existing object to authorize; creation entitlement is role-only. Creator attribution missing (F04). |
| GET `/api/jobs/{id:guid}` | R/A; no actor | [Controller:43](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:43) → [JobService:32](D:/CVFlow/src/CVFlow.Application/Jobs/JobService.cs:32) → [JobRepository:25](D:/CVFlow/src/CVFlow.Infrastructure/Jobs/JobRepository.cs:25), ID-only FindAsync. Returns Job fields. | **Missing** (F02). |
| PUT `/api/jobs/{id:guid}` | R/A; no actor | [Controller:54](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:54) → [JobService:40](D:/CVFlow/src/CVFlow.Application/Jobs/JobService.cs:40) → ID lookup/update/save. | **Missing** before mutation (F02). |
| PATCH `/api/jobs/{id:guid}/status` | R/A; no actor | [Controller:68](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:68) validates status → [JobService:54](D:/CVFlow/src/CVFlow.Application/Jobs/JobService.cs:54), ID lookup/change/save. | **Missing** (F02). Status validation is not access control. |
| POST `/api/jobs/{id:guid}/analyze` | R/A; no actor | [Controller:97](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:97) → [AnalyzeJobDescriptionService:25](D:/CVFlow/src/CVFlow.Application/Jobs/Analysis/AnalyzeJobDescriptionService.cs:25). Job exists/description required; enqueue at line 46. | **Missing** before reading JD/enqueueing work (F02). |
| GET `/api/jobs/{id:guid}/requirements` | R/A; no actor | [Controller:116](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:116) → [JobRequirementService:23](D:/CVFlow/src/CVFlow.Application/Jobs/Requirements/JobRequirementService.cs:23) → JobRequirementPersistence.GetLatestRequirementsAsync:104; job/version predicates. | **Missing** before returning requirements (F02). |
| PUT `/api/jobs/{id:guid}/requirements` | R/A; no actor | [Controller:128](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:128) → [service:66](D:/CVFlow/src/CVFlow.Application/Jobs/Requirements/JobRequirementService.cs:66) → [persistence:125](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Repositories/JobRequirementPersistence.cs:125). Job lookup, base-version concurrency, new version tied to route job. | **Missing** (F02). No arbitrary requirement ID accepted by this edit path. |
| POST `/api/jobs/{id:guid}/requirements/confirm` | R/A; no actor | [Controller:160](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:160) → [service:108](D:/CVFlow/src/CVFlow.Application/Jobs/Requirements/JobRequirementService.cs:108) → [persistence:187](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Repositories/JobRequirementPersistence.cs:187). Current base-version check, job-scoped clone/confirmation. | **Missing** (F02). |
| POST `/api/jobs/{id:guid}/screening-runs` | R/A; no actor; body `CandidateIds` | [Controller:185](D:/CVFlow/src/CVFlow.Api/Controllers/JobsController.cs:185) → [StartScreeningService:35](D:/CVFlow/src/CVFlow.Application/Screening/StartScreeningService.cs:35) → CandidateEligibilityService → ScreeningRunPersistence.SaveScreeningRunAndJobAsync:19. Job/closed-state/confirmed-requirement checks; parsed resumes bind eligible candidates to job. | **Missing** before loading job/requirements/eligibility and creating run/queue work (F02). Candidate substitution outside job is checked. |
| POST `/api/jobs/{jobId:guid}/resumes` | R/A; no actor; multipart files | [ResumesController:24](D:/CVFlow/src/CVFlow.Api/Controllers/ResumesController.cs:24) → [UploadResumeService:42](D:/CVFlow/src/CVFlow.Application/Resumes/UploadResumeService.cs:42) → JobRepository.Exists; file validation/storage at line 104 → [ResumePersistence:18](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Repositories/ResumePersistence.cs:18), resume + queue transaction. | **Missing** before storing file/creating resume and queue work (F02). Existence/file checks do not authorize target job. |
| GET `/api/screening-runs/{runId:guid}/results` | R/A; no actor | [ScreeningRunsController:46](D:/CVFlow/src/CVFlow.Api/Controllers/ScreeningRunsController.cs:46) → [RecruiterReviewQueryService:22](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Queries/RecruiterReviewQueryService.cs:22). ID-only run lookup; result-run join; resume candidate/job predicate. Returns names, emails, scores/ranks and IDs. | **Missing** (F01); run's JobId never becomes a caller-access decision. |
| GET `/api/screening-runs/{runId:guid}/results/{candidateId:guid}` | R/A; no actor | [Controller:61](D:/CVFlow/src/CVFlow.Api/Controllers/ScreeningRunsController.cs:61) → [query:65](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Queries/RecruiterReviewQueryService.cs:65). Candidate/result pair required; job/version requirements and result-scoped evidence. Returns candidate name/email, evaluations/evidence. | **Missing** (F01); mismatch returns null/404, but candidate loaded before pair check (F05). |
| POST `/api/screening-runs/{runId:guid}/candidates/{candidateId:guid}/copilot/ask` | R/A; no actor; question only | [Controller:81](D:/CVFlow/src/CVFlow.Api/Controllers/ScreeningRunsController.cs:81) → [RecruiterCopilotService:33](D:/CVFlow/src/CVFlow.Application/Copilot/Services/RecruiterCopilotService.cs:33) → [CopilotContextQueryService:23](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Queries/CopilotContextQueryService.cs:23). Completed run/result pair/unique parsed resume for candidate+job/historical requirements required; AI invocation at service line 59. | **Missing** before candidate/CV context read and AI invocation (F01). Citation validation is not caller authorization. |
| POST `/api/jobs/{jobId:guid}/candidates/{candidateId:guid}/decision` | R/A; JWT actor passed | [CandidatesController:63](D:/CVFlow/src/CVFlow.Api/Controllers/CandidatesController.cs:63) → [CandidateDecisionService:20](D:/CVFlow/src/CVFlow.Application/Decisions/CandidateDecisionService.cs:20) → [CandidateDecisionPersistence:84](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Repositories/CandidateDecisionPersistence.cs:84), requires completed screening for candidate+job → RecordDecisionAsync:30. Candidate lock, append/audited actor or identical-decision no-op. | **Missing** (F03). Actor attribution and completed screening do not grant access. |
| POST `/api/interviews` | R/A; JWT actor passed as creator; body `JobId`, `CandidateId` | [InterviewsController:34](D:/CVFlow/src/CVFlow.Api/Controllers/InterviewsController.cs:34) → [InterviewApplicationService:30](D:/CVFlow/src/CVFlow.Application/Interviews/InterviewApplicationService.cs:30) → latest job/candidate decision must be Shortlist → [InterviewPersistence:40](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Repositories/InterviewPersistence.cs:40), create interview/slots. | **Missing** (F03). Eligibility is not actor permission. |
| POST `/api/interviews/{interviewId:guid}/approve` | R/A; actor existence checked; actor not passed | [Controller:91](D:/CVFlow/src/CVFlow.Api/Controllers/InterviewsController.cs:91) → [InterviewApplicationService:59](D:/CVFlow/src/CVFlow.Application/Interviews/InterviewApplicationService.cs:59) → ID-only interview lookup, approval/status checks → [InterviewPersistence:65](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Repositories/InterviewPersistence.cs:65), approval + outbox. | **Missing** before lookup/approved no-op or approval/queue mutation (F03). |

No implemented recruiter `reviewId` route, independent candidate profile/download/edit endpoint, or GET interview-by-ID action was found in the current controller inventory. Review uses `runId` + `candidateId`; the interview creation Location URI does not establish a GET action. Returned resume/requirement/decision/outbox IDs are not automatically additional callable APIs. Request versions are concurrency inputs, not authorization evidence.

### Adjacent boundaries: checks performed elsewhere

These routes must not be classified as recruiter APIs with a missing role attribute:

| Route | Effective boundary and evidence | Audit conclusion |
|---|---|---|
| GET `/api/interviews/public/slots` | [PublicInterviewsController:15](D:/CVFlow/src/CVFlow.Api/Controllers/PublicInterviewsController.cs:15) has AllowAnonymous (despite also having Authorize). Invitation token supplied; [InterviewTokenService:41](D:/CVFlow/src/CVFlow.Application/Interviews/InterviewTokenService.cs:41) validates HMAC and expiry, obtains interview/candidate IDs; [InterviewApplicationService:88](D:/CVFlow/src/CVFlow.Application/Interviews/InterviewApplicationService.cs:88) checks candidate matches and interview status/approval. Persistence limits slots to that interview. | Explicit token-scoped access exists in source; no recruiter BOLA claim or fresh security PASS. |
| POST `/api/interviews/public/select-slot` | Same invitation capability plus body slot/version. [Service:110](D:/CVFlow/src/CVFlow.Application/Interviews/InterviewApplicationService.cs:110) checks token/interview/candidate; [InterviewPersistence:91](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Repositories/InterviewPersistence.cs:91) UPDATE includes slot ID **and interview ID**, available status and version. | Foreign slot substitution is constrained by SQL, not just controller input validation. Preserve in remediation; runtime unverified. |
| POST `/api/webhooks/n8n/interview-events` | [N8nWebhooksController:27](D:/CVFlow/src/CVFlow.Api/Controllers/N8nWebhooksController.cs:27) is anonymous by design but checks enabled integration and signature/timestamp over raw body before persistence. Supplied SlotId must be booked for specified interview; duplicate-event logic applies. | Integration credential is the trust boundary, not recruiter job grants. This is not evidence that recruiter approval is authorized. Full webhook security/compromised integration-key scope is outside this audit. |

## 3. Ranked findings and identifier-substitution analysis

Severity describes potential impact when deployed with protected records and an authenticated recruiter who should lack access to the target job. Exposure is source-reachable through the listed routes; no public listener, accounts, deployment settings, data or exploit were inspected. Existing role restrictions reduce anonymous exposure. GUID unpredictability is not an object authorization check.

### F01 — High: screening/review/Copilot lack caller-to-job permission checks

**Confirmed by effective source path.** ScreeningRunsController passes only IDs to review/Copilot services. Review query loads run by ID at line 26 and joins candidates; names/emails are projected at lines 50–51, with detailed PII/evidence returned at lines 153–154 and surrounding DTO construction. No caller criterion exists in these dependencies.

CopilotContextQueryService loads run at line 30, candidate at line 44 and pair at line 53, then candidate/job resume at line 65. Context includes name and full parsed resume text at lines 134–135. RecruiterCopilotService line 59 passes this context to the configured AI abstraction without actor permission. An externally functioning provider was not demonstrated; the pre-provider authorization omission is confirmed.

Substituting a valid foreign `runId` with its valid candidate permits the source path to proceed, assuming ordinary data/provider prerequisites. The list route needs only runId. Substituting just an unrelated candidate in an otherwise valid run does **not** return that candidate's detail or proceed to AI: result membership is required. Membership and grounding checks are valuable but do not fix whole-resource substitution.

### F02 — High: role-only target job access and mutation

**Confirmed by effective source path.** JobService constructor at line 14 receives only IJobRepository; read/update/status operations query solely by ID. JobRepository line 27 uses FindAsync without actor access restriction. Requirements, JD analysis, upload and screening dependencies also lack actor/authorizer input or ambient identity.

A valid target JobId can reach job/requirement reads and edits, status change, requirement confirmation, JD queue creation, resume/file storage and screening queue creation, subject to each operation's ordinary validation. CandidateEligibilityService [line 32](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Repositories/CandidateEligibilityService.cs:32) rejects candidate IDs without a parsed resume for that job. This constrains cross-job candidate injection; it does not deny an unauthorized recruiter operating on a complete foreign job/candidate set. The upload issue is unauthorized attachment/write, not a demonstrated original-CV download route.

### F03 — High: authenticated actor attribution does not authorize decisions/interview actions

**Confirmed by effective source path.** CandidatesController line 94 passes the JWT actor. CandidateDecisionService checks screened eligibility, and persistence line 66 records the actor in the new decision; neither uses it to establish job access. Existing pair matching protects against unscreened candidate/job substitution, not changing another job's valid decisions.

Interview creation uses latest Shortlist for the exact job/candidate pair and records caller as creator. It does not check permission on that pair's job. Approval validates caller identity at controller line 96 but drops that identity at line 103; service retrieves arbitrary interviewId and writes approval/outbox without authorizing its JobId. Thus approval attribution/eligibility cannot be treated as access control. Queueing a foreign approved action is the source-level impact; actual email/calendar delivery was not tested or assumed enabled.

### F04 — Medium: canonical job creator attribution is not populated by application creation

**Confirmed source/DDL discrepancy; no claim about existing database rows.** DDL lines 100 and 123 expect authenticated recruiter attribution in `jobs.created_by`. [Job entity](D:/CVFlow/src/CVFlow.Domain/Entities/Job.cs:6) has no creator; JobService lines 19–28 receives no actor. [JobConfiguration](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Configurations/JobConfiguration.cs:37) explicitly omits created_by. The canonical column is nullable and has no creator-producing default. Application creation therefore supplies no recruiter identity for that column. An undocumented running trigger was not investigated.

This impairs attribution and makes a proposed future creator-based rule impossible to apply reliably to current creates without changes. It does not establish that creator-only is the approved policy. Do not backfill owners from guesses, first decisions, interview creators or current operators. ScreeningRun has optional CreatedBy but StartScreeningService's creation similarly does not supply it; neither field currently enforces access.

### F05 — Low additional impact: candidate reads and existence distinctions before membership/access denial

**Confirmed ordering; narrower leak assessment remains unverified.** Review detail loads candidate globally at query line 78 before requiring candidate/run result at line 87. A mismatched pair returns null; no mismatched candidate DTO leak is demonstrated. Copilot similarly reads candidate before the result check and throws distinct missing-candidate versus missing-result messages; ScreeningRunsController's validation catch returns the exception message as 409. This can distinguish existence/relationship states to a role-authorized caller. Prioritize the missing parent permission checks; then resolve authorized membership before loading candidate personal fields and use the approved denial/not-found response contract.

### Unresolved questions, not confirmed vulnerabilities

- Which recruiters may access each job, for which operations? Does Admin have broader rights? Are candidate fields shared across jobs or only visible through an authorized job relationship? **POLICY UNDEFINED.**
- Are running-database controls or deployment restrictions different from source/DDL? No connection was authorized; unknown. The application contains no observed per-user DB context establishing recruiter resource isolation.
- Actual cross-user HTTP outcomes, record availability and provider/network exposure require separately authorized verification. This report establishes missing source checks, not an executed attack or a CVSS score.
- Active account status is checked at login. No per-request account/access revocation hook was observed in the bearer setup. Whether immediate token revocation is required is a separate policy question, not invented here.

## 4. Existing test evidence and limits

Only test **source** was inspected. Executed tests: **0**. Fresh runtime/security PASS: **none**.

| Existing test source | Meaningful coverage present in source | What it does not demonstrate |
|---|---|---|
| [JobsControllerTests:26](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/JobsControllerTests.cs:26) | HTTP tests replace repository with FakeJobRepository and use a Recruiter identity; CRUD/validation assertions. | Two recruiters with distinct target access; denial before repository read/write. |
| [ScreeningRunsControllerTests:33](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/ScreeningRunsControllerTests.cs:33) | Direct controller tests with mocked queries, DTO and error mappings. | ASP.NET authorization execution or real resource access checks. |
| [RecruiterReviewQueryServiceTests:33](D:/CVFlow/tests/CVFlow.Infrastructure.Tests/Queries/RecruiterReviewQueryServiceTests.cs:33) and line 94 | Real PostgreSQL-oriented Arrange/Act/Assert for ordering/detail/evaluation/evidence. Initialization resets test DB. | Caller authorization: service/test calls receive no actor. Must not run in this audit. |
| [CopilotContextQueryServiceIntegrationTests:81](D:/CVFlow/tests/CVFlow.Infrastructure.Tests/Persistence/Queries/CopilotContextQueryServiceIntegrationTests.cs:81) | Completed context, missing/pending run, ambiguous resume, missing evidence assertions. | Recruiter-to-job access; tests are database-connected and were not run. |
| [CandidateEligibilityServiceTests:68](D:/CVFlow/tests/CVFlow.Infrastructure.Tests/Persistence/CandidateEligibilityServiceTests.cs:68) | Ineligible candidate rejection and duplicate normalization. | Whether the recruiter may access the job. |
| [CandidateDecisionApiTests:185](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/CandidateDecisionApiTests.cs:185) and line 231 | JWT actor cannot be replaced by body/query; mocked service returns decisions; actor B response carries actor B. | Cross-recruiter grant denial. Actor B test asserts attribution, not foreign-resource isolation. |
| [InterviewsControllerTests:73](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/InterviewsControllerTests.cs:73) and line 146 | Authentication/role rejection and mocked interview creation/approval response mapping. | Actual caller permission on job/interview. |
| [CopilotApiTests:171](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/CopilotApiTests.cs:171), [JwtPipelineTests:189](D:/CVFlow/tests/CVFlow.Api.Tests/Controllers/JwtPipelineTests.cs:189) | Authentication, roles and actor/claim handling have test source. | Role-level tests cannot certify object-level authorization. |

## 5. Minimum remediation options — proposal only

1. **Approve the concrete access policy first.** Specify job access grants, read/write distinctions if any, Admin semantics, cross-job candidate visibility, new-job entitlement and legacy null-creator handling. Confirm an authoritative existing assignment/access source if one exists outside the reviewed files. Do not retrofit multi-tenancy or treat audit creator as an approved grant.
2. **Use the smallest shared enforcement boundary compatible with that policy.** Prefer a narrowly scoped application resource check using server-derived identity so direct application callers cannot bypass a controller-only fix. Compare an existing-policy-backed check with an ASP.NET resource handler before selecting any new abstraction. No suitable resource authorization dependency was found here. A controller-only guard can be smaller initially but must cover every action, and leaves direct service callers unprotected unless explicitly restricted.
3. **Resolve indirect identifiers to their authoritative parent before protected data reads.** For runId/interviewId, read only minimal relationship metadata needed for authorization, then check the caller's approved job access. Apply candidate/run or candidate/job membership checks as well. The mere existence of a Candidate or a previous Shortlist is never the caller's grant.
4. **Place checks before effects and idempotent responses.** Job changes, requirement writes, file storage, queue inserts, candidate locks/decisions, interview creation and approval/outbox must be denied first. Copilot must authorize before assembling CV context or invoking AI. Authorization also precedes already-approved/identical-decision no-op success. Define denial semantics consistently; approve 403 versus existence-hiding 404 rather than inventing it.
5. **Restore documented creator attribution separately.** If approved, use the authenticated caller to populate existing DDL fields through mapping/service changes; no schema change is assumed necessary merely to map `jobs.created_by`. Attribution repair alone fixes none of F01–F03. Legacy attribution/grants cannot be reconstructed without an approved authoritative source.
6. Preserve existing role/JWT validation, relationship filters, historical requirement scoping, slot token binding, SQL interview/slot predicate, concurrency and outbox boundaries. Access revocation races should be evaluated against the approved policy; avoid a long transaction encompassing AI/network work.

Until access policy and enforcement are resolved, do not certify a public backend containing real candidate data as isolated between recruiters. A browser-only fictional-data showcase can remain independent of this backend; no deployment or configuration action is authorized by this report.

## 6. Offline regression-test plan — not executed or implemented

Use fictional users Recruiter A/B and Admin X, jobs Alpha/Beta, runs RunAlpha/RunBeta, candidates CandidateAlpha/CandidateBeta, interviews InterviewAlpha/InterviewBeta and synthetic CV text only. An explicit test authorizer may return allow/deny decisions to verify enforcement mechanics; these fixture decisions do not establish product ownership policy. Production-policy tests must follow operator-approved rules.

| Planned check | Required assertion |
|---|---|
| Every matrix action with denied Beta access | Denial before protected reads/mutations; spies report zero file writes, queue/outbox inserts, decision writes and AI calls. Permit only the minimal relationship metadata needed to identify the parent. |
| Valid foreign run/candidate pair | Recruiter A denied review list/detail and Copilot for Beta even when pair membership is valid; no name/email/CV/evidence in response or logs. |
| Mixed identifiers | Alpha run + Beta candidate; Alpha job + Beta candidateIds; Alpha job + Beta interview creation pair; Beta interview approval. Parent access and relationship checks are both necessary. No fallback to global Candidate identity. |
| Candidate related to both jobs | Access through Alpha must not imply access through Beta. Expected personal-field visibility follows approved policy, not a guessed universal rule. |
| Allowed access and unsupported roles | Approved access preserves existing DTO/status/version behavior; unauthenticated and unsupported-role callers remain denied. Admin uses only approved semantics. |
| Direct application invocation | Services cannot proceed with missing/invalid caller or denied resource grant even without an HTTP controller. Caller-supplied identity cannot replace authenticated context. |
| No-op/idempotent paths | Denied caller cannot obtain success from an already-approved interview or identical previous decision. Zero writes is insufficient if protected response still succeeds. |
| Creator attribution | New job stores trusted authenticated actor; body/query spoofing cannot supply creator. Null/legacy creator behavior follows an approved explicit decision. |
| Denial/error handling | Nonexistent and unauthorized targets follow approved response contract; no internal details or candidate existence distinctions beyond that contract. |
| Adjacent token/integration boundaries | Preserve invalid/expired/mismatched invitation rejection and foreign-slot rejection; do not apply recruiter identity requirements to candidate capability endpoints. Use synthetic keys only in any future tests. |

Begin with in-process unit tests and an ASP.NET in-memory test host only if separately approved, removing hosted workers and substituting persistence/storage/AI/network clients to prevent real connections. Confirm fake boundaries before execution. EF InMemory/mocks cannot establish PostgreSQL translation, database constraints or effective deployed authorization. A later isolated relational/API verification phase needs separate approval and fictional data; existing database-reset fixtures must not be invoked casually. No tests were added or run for this report.

## 7. Required approvals and stopping boundary

**Exact next task:** operator decision on the job access policy and authoritative grant source, followed by a separately scoped source patch proposal covering all matrix actions, actor propagation and pre-effect enforcement. Clarifying policy precedes implementing a new grant model.

Explicit approval is required for:

- Ownership/assignment/shared-access and Admin policy decisions, operation-specific grants, candidate cross-job visibility, legacy null-creator handling and denial HTTP contract.
- Any controller/service/repository/auth registration changes, creator mapping changes and new/updated tests; specify source files and offline-only execution scope.
- Any new schema/grant store, migration, ownership backfill or document-level architecture change if existing approved data cannot support the selected policy. None is implied by this audit.
- Database-connected regression fixtures, API runtime tests, account/grant operations, provider calls or deployment/exposure changes. Such execution needs separate environment/data/effect authorization.

No implementation, privileged action, test execution or security acceptance is authorized or performed here. No TASK023F.3 C/D/E1–E3 mapping is inferred. Stop after this report.

## Agent learnings applied

- LEARN-001: report source audit separately from unexecuted build/tests/runtime; no passing acceptance status.
- LEARN-002: security-sensitive source reasoning is not adversarial runtime proof.
- LEARN-006: inspect test Arrange/Act/Assert and scope rather than treating historical counts as authorization evidence.

New learning candidates: none; no new runtime verification failure occurred in this audit.

# JD/AI budgets, publication compatibility and account-session hardening

Date: 2026-10-29. Authority: user requested implementation of re-audit items 1, 2 and 3. The user separately chose **retention undecided; design/testing only, no deletion implementation**. This report supersedes affected source-status findings in `project_reaudit_2026-10-29.md`; it does not rewrite historical evidence.

## Outcome and boundaries

| Requested item | Delivered | Still open |
|---|---|---|
| 1 — Input/AI-work controls | Shared input limits, HTTP body bounds, actor-wide recruiter AI throttle, supported JD enqueue coalescing, bounded screening batches and worker guards | PostgreSQL coalescing acceptance; durable monetary/global quotas; equivalent screening-run coalescing |
| 2 — Publication/self-check compatibility | Same criterion/content budget at edit, provider output, publication and self-check; clear UI guidance and review/republish path for oversized legacy versions | Actual PostgreSQL publication-transaction regression; existing public snapshots were not inspected or repaired |
| 3 — Accounts and CV lifecycle | Mandatory current-account/session-version validation, own-account logout-all, client generation-race fix; concrete verification/recovery and data-lifecycle design | Persisted PostgreSQL revocation acceptance; email verification/recovery implementation; retention/withdrawal/deletion policy and implementation |

**Source and scoped synthetic checks passed. Public release remains blocked. Item 3 is partial, not complete.** No schema, HBA, credential, privilege, networking configuration, deployment, n8n or live-provider change was performed. No PostgreSQL connection, WSL launch or production-service startup/restart occurred; only the isolated HTTP/browser fixtures described below were started. No real CV was accessed; no retention/deletion action was implemented. Existing application hosts were not restarted.

## Input and work contract

`RecruitmentInputLimits` is the shared server contract. Lengths are UTF-16 units, not model tokens or spend estimates:

| Boundary | Limit |
|---|---|
| JD | 20,000; nonempty required for analysis/publication, still optional for private Draft creation |
| Requirement version | 1–20 criteria |
| Category / criterion / rule value | 100 / 2,000 / 1,000 |
| Aggregate category + criterion + rule-value content | 20,000 |
| Job JSON body / Copilot JSON body | 256 KiB / 16 KiB |
| Screening run | 100 candidate identifiers maximum; no implicit whole-Job truncation |
| Stored screening payload | 16 Ki UTF-16 units and at most 100 array entries; empty UUIDs rejected |

Create/update validate before persistence and before mutating the loaded Job. Analysis validates before queueing; the real worker and Gemini adapter independently guard legacy/direct callers before provider work. Provider-extracted criteria outside the budget are rejected, including null elements; the former silent category truncation is removed. Completion persistence also rejects oversized extracted versions. Manual editing validates before saving a new version. Existing versions are not deleted or rewritten.

Publication checks the same budget inside the existing Job-locked transaction before changing publication/revision; invalid versions return a fixed 409 message. The private evaluator validates criterion shape before profile/embedding work, including oversized legacy criterion text. The frontend limits fields/addition count, reports aggregate errors and blocks incompatible publication. A synthetic browser test loads 21 historical criteria, verifies publication is disabled, removes one, saves/confirms the new version, and verifies publication requires a separate action.

Recruiter Analyze, screening and Copilot share the `recruiter-ai` policy: five requests/minute per authenticated actor, no queue. Switching Job/run/path does not reset it; one actor does not consume another actor's partition. Existing login/marketplace/self-check thresholds remain unchanged. This is process-local throttling, **not durable cross-instance daily spend enforcement**.

Analysis now uses `EnqueueJobAnalysisAsync`: lock the existing parent Job, verify its current description, reuse Pending/Processing analysis, otherwise insert/commit one queue row. No schema/index is added, no old duplicates are deleted. The supported application route uses this method across API instances; generic repository enqueue and isolated fixture seeding do not establish a global database uniqueness constraint. Runtime lock/concurrency behavior is not proved by mocks.

`POST /api/jobs/{id}/analyze` acknowledges `202 { processingJobId, status: "Accepted" }`, rather than falsely claiming a reused Processing row is Pending. Poll existing processing metadata for actual state. Source callers were checked and the acceptance harness compiled against current assemblies.

Screening rejects oversized explicit/resolved candidate sets and historical criteria before run/queue persistence. The worker independently rejects oversized older queued payloads/criteria before candidate semantic work. Whole-Job selection currently resolves eligible IDs before its count check; this is not a bounded database-query/memory guarantee. React offers the existing explicit-candidate API for parsed candidates on the current CV page, deduplicates IDs, excludes pending CVs and labels ranking as per-run. Its work guard also refuses concurrent same-component submissions.

## Account-session contract

JWT generation adds signed `cvflow_session_version` from existing `users.updated_at`, normalized to PostgreSQL microsecond precision. Production validation requires exactly one raw subject, role and version, then checks current active status, current role and matching version. Missing accounts, changed metadata, malformed/legacy stamps and unavailable assessment fail closed. Metadata queries select only active/role/updated_at from **public.users**, with bound user ID; they do not materialize password/email columns. A no-connection Npgsql translation test verifies that query shape and binding.

New `POST /api/auth/logout-all` permits Recruiter/Admin/Candidate, accepts no caller-selected target account, and has a separate three/minute actor policy. The proposed runtime operation locks the active user row, advances updated_at monotonically, rereads the stamp/active role, verifies advancement and commits before returning 204. Row-count success alone is not accepted if a physical trigger replaces the stamp. Validation and revocation have five-/ten-second cooperative cancellation budgets; neither is hard process containment.

The frontend clears local private UI only after acknowledged logout-all. A reproduced race showed that a delayed acknowledgement from an expired session could clear a newer login. The session reset callback is now generation-bound. The focused regression failed with `0 !== 1` before the fix, then passed on the final build. Local-only logout still exists; individual-device revocation/refresh-token management is not implemented.

Rollout requires login again: old access tokens lack the required stamp. The metadata check adds database work per authenticated request. An already-authorized request can remain in flight; a concurrent login that read an old stamp can receive a token subsequently rejected. Future password reset must change password and stamp atomically. Physical relation identity, SELECT/column UPDATE privileges, triggers, timestamp behavior, cancellation and concurrent revocation remain PostgreSQL acceptance gates. No such SQL was executed here.

Email ownership verification and password recovery are **not implemented**. Current Candidate registration still creates an active account, so public onboarding remains blocked. `account_data_lifecycle_design_2026-10-29.md` specifies purpose-bound, expiring, single-use durable tokens, uniform public responses, transactional consumption/session invalidation, safe link construction and synthetic mail acceptance before live delivery. It also documents why shared private/applied StorageKeys and RESTRICT foreign keys prevent naive CV deletion. No retention duration, deletion endpoint, tombstone or cleanup worker was introduced.

## Fresh executed verification

| Final check | PASS / FAIL / SKIP | Evidence scope |
|---|---|---|
| Selected API/controller/worker regression | 222 / 0 / 0 | Real JWT middleware, real account validator with fake metadata; separate controller fakes/InMemory; loopback Kestrel size tests; no PostgreSQL |
| Full Application project | 224 / 0 / 0 | Service/engine mocks and pure validators; no Infrastructure/DB fixture |
| Selected Infrastructure AI/auth/storage | 87 / 0 / 0 | Fake HTTP, synthetic password/JWT tests, disposable files, Npgsql query translation only |
| Frontend contract/budget tests | 19 / 0 / 0 | Node synthetic adapters and input boundaries |
| Extended browser race/security suite | 8 / 0 / 0 | Real Edge/React, current isolated build, intercepted synthetic APIs; includes recruiter capacity repair, page selection, late logout, mobile width and prior Candidate/XSS regressions |
| Existing browser suite, final run | 4 / 0 / 0 | Current isolated build; Demo recruiter/private check, isolation, mobile, expiry and late 401 |
| Production API build | SUCCESS; 0 warnings/errors | Separate API-only output, no test assemblies in reference directory |
| Persisted acceptance harness build | SUCCESS; 0 warnings/errors | Current API-only assemblies, **not executed** |
| Vite build | SUCCESS; 19 modules | Isolated output; normal frontend/dist not replaced |

TRX counters were independently parsed after execution: `scratch/input-account-hardening-evidence/{api-final,application-final,infrastructure-final}.trx`. These are scoped results; overlapping reruns are not added to a project-wide test total. No historical PostgreSQL or Live-provider result is called fresh.

Important failed attempts/limitations:

- Initial backend compilation referenced unmapped AIProcessingJob.CreatedAt; corrected to deterministic ID ordering without changing worker FIFO SQL. Nullable tuple warnings were corrected.
- One Vite compilation found an extra parenthesis in the add-criterion handler; corrected before the final build/browser checks.
- The first new browser run ended 3 PASS/3 FAIL from bootstrap/click-stability timeouts. A focused late-logout attempt also timed out before the assertion. The deterministic clock was then aligned with the existing idle-expiry fixture; a subsequent focused run reached and failed the actual stale-session assertion before its product fix.
- On the final UI build, the first existing-suite attempt had 3 PASS/1 FAIL at initial heading render, before product actions. Its bounded rerun passed 4/4. The extended suite passed 8/8. **Intermittent Edge bootstrap latency remains unresolved; a passing rerun does not establish its cause fixed.** No assertion was removed, forced click added, or timeout increased in this pass to obtain these results.
- First harness compilation used stale normal API binaries and failed to find AccountBearerValidation. A minimal build-input property permits an explicit isolated current API directory; normal binary directories were not overwritten. Both isolated builds then succeeded. Compilation is not execution acceptance.

Browser page requests were restricted/intercepted by fixtures; machine-wide background network traffic was not measured or claimed isolated. Kestrel listeners and browser servers were ephemeral loopback fixtures and stopped after tests. No real provider send was made.

## File inventory

Application:

- `src/CVFlow.Application/Jobs/RecruitmentInputLimits.cs` (new)
- `src/CVFlow.Application/Exceptions/RecruitmentInputException.cs` (new)
- `src/CVFlow.Application/Jobs/JobService.cs`
- `src/CVFlow.Application/Jobs/Analysis/AnalyzeJobDescriptionService.cs`
- `src/CVFlow.Application/Jobs/Requirements/JobRequirementService.cs`
- `src/CVFlow.Application/Interfaces/IAIProcessingJobRepository.cs`
- `src/CVFlow.Application/Marketplace/PrivateCvEvaluator.cs`
- `src/CVFlow.Application/Screening/StartScreeningService.cs`
- `src/CVFlow.Application/Screening/ScreeningPayloadValidator.cs`
- `src/CVFlow.Application/Auth/AccountSessions.cs` (new)

API:

- `src/CVFlow.Api/Program.cs`
- `src/CVFlow.Api/Auth/AccountBearerValidation.cs` (new)
- `src/CVFlow.Api/Auth/RecruitmentAccessExceptionFilter.cs`
- `src/CVFlow.Api/Controllers/{AuthController,JobsController,ScreeningRunsController}.cs`
- `src/CVFlow.Api/Models/{CreateJobRequest,UpdateJobRequest}.cs`
- `src/CVFlow.Api/Models/Requirements/EditJobRequirementsRequest.cs`
- `src/CVFlow.Api/Models/Screening/StartScreeningRequest.cs`
- `src/CVFlow.Api/Marketplace/MarketplaceRateLimiting.cs`
- `src/CVFlow.Api/Workers/{AIProcessingWorker,ScreeningProcessingWorker}.cs`

Infrastructure:

- `src/CVFlow.Infrastructure/Auth/AccountSessionStore.cs` (new)
- `src/CVFlow.Infrastructure/Auth/JwtTokenGenerator.cs`
- `src/CVFlow.Infrastructure/DependencyInjection.cs`
- `src/CVFlow.Infrastructure/AI/GeminiAIService.cs`
- `src/CVFlow.Infrastructure/Marketplace/MarketplaceStore.cs`
- `src/CVFlow.Infrastructure/Persistence/Repositories/{AIProcessingJobRepository,JobRequirementPersistence}.cs`

Frontend:

- `frontend/src/{main.jsx,RecruiterWorkspace.jsx,api.js}`
- `frontend/src/recruitmentLimits.js` (new)
- `frontend/tests/{contracts.test.mjs,candidate-races.mjs}`
- `frontend/tests/recruitment-limits.test.mjs` (new)

Backend tests and harness:

- New `tests/CVFlow.Application.Tests/Marketplace/{RecruitmentInputBudgetTests,ScreeningBudgetTests}.cs`
- `tests/CVFlow.Application.Tests/Marketplace/PrivateCheckCapacityTests.cs`
- `tests/CVFlow.Application.Tests/Auth/ServiceAuthorizationTests.cs`
- New `tests/CVFlow.Api.Tests/Auth/AccountSessionPipelineTests.cs`
- New `tests/CVFlow.Api.Tests/Marketplace/{RecruitmentBudgetHttpTests,RecruitmentBodyLimitTests}.cs`
- `tests/CVFlow.Api.Tests/Marketplace/{MarketplaceRateLimitingTests,MarketplacePostgresGoldenPathTests}.cs`
- `tests/CVFlow.Api.Tests/Controllers/AuthorizationCoverageTests.cs`
- `tests/CVFlow.Api.Tests/Helpers/{SafeWebApplicationFactory,JwtTestHelper,FakeAIProcessingJobRepository}.cs`
- `tests/CVFlow.Api.Tests/Workers/ScreeningProcessingWorkerTests.cs`
- New `tests/CVFlow.Infrastructure.Tests/AI/JobAnalysisBudgetTests.cs`
- New `tests/CVFlow.Infrastructure.Tests/Auth/AccountSessionQueryTests.cs`
- `tests/CVFlow.Infrastructure.Tests/Auth/JwtTokenGeneratorTests.cs`
- `tools/CVFlow.PersistedAiAcceptance/{Program.cs,CVFlow.PersistedAiAcceptance.csproj}`; preserve the owned-session/fixed-input/limited-send gates. This fixture still permits only its fixed analysis; it does not prove production coalescing.

Documentation: this report, the new account/data-lifecycle design, current-contract addendum in api_contract.md and status addendum in completion_backlog_2026-10-28.md. No Git baseline is available at this workspace root; this inventory records performed edits rather than a Git diff.

Generated outputs are workspace-local under `scratch/input-account-hardening-*`, plus ordinary .NET intermediates. Browser screenshots are under `scratch/input-account-hardening-browser-final/artifacts`; recruiter mobile was visually inspected. Existing historical artifacts were preserved. Standard build runtime/config assets may be copied by SDK targets; their values were not inspected. No credential value was displayed, changed or intentionally extracted. No dependencies were installed/upgraded.

## Reproduction and next boundary

Offline reproduction uses existing restored assets, `dotnet test <project> --no-restore -m:1 /nodeReuse:false -p:UseSharedCompilation=false -p:NuGetAudit=false -p:BuildInParallel=false -p:BaseOutputPath=<workspace scratch directory>`. Application ran unfiltered. Infrastructure filter was `FullyQualifiedName~CVFlow.Infrastructure.Tests.AI|FullyQualifiedName~CVFlow.Infrastructure.Tests.Auth|FullyQualifiedName~LocalFileStorageTests`. API selected the named new tests plus Auth/JWT/authorization, Jobs, screening/controllers/workers, Copilot, recruiter workspace, marketplace data/body limits, interview and resume regressions; **PostgresAcceptance was not selected**. Do not run the whole API/Infrastructure assemblies as if they were database-free.

Frontend commands from `D:\CVFlow\frontend`:

```powershell
node --test tests/contracts.test.mjs tests/recruitment-limits.test.mjs
node node_modules/vite/bin/vite.js build --outDir D:/CVFlow/scratch/input-account-hardening-frontend
node tests/candidate-races.mjs D:/CVFlow/scratch/input-account-hardening-frontend
```

The existing browser suite ran from `scratch/input-account-hardening-browser-final` with a copy of that current build in its dist directory. API-only build output was `scratch/input-account-hardening-api-host`; harness compilation explicitly set `-p:CVFlowApiReferenceDirectory=D:/CVFlow/scratch/input-account-hardening-api-host/Debug/net8.0` and its own BaseOutputPath. Neither output was launched. A normal host restart using old binaries is not deployment of these fixes.

Smallest next runtime milestone: confirm an owned synthetic PostgreSQL target/role, deny external providers/workers, then test concurrent JD enqueue, completed-versus-active receipt handling, changed-description races, publication rejection/rollback and persisted session invalidation across independent contexts. For revocation, confirm SELECT metadata and UPDATE(updated_at) rights and inspect relevant trigger metadata first; propose a narrow grant only if missing, never change grants implicitly. Test old/new tokens, another user's unaffected sessions, concurrent logout/login, rollback/postcondition failure and cancellation. No reset of Development or historical test databases is needed or authorized by this report.

After that: implement the reviewed account verification/recovery contract with synthetic mail before live delivery; leave CV deletion untouched until the user selects policy. Parser containment, PostgreSQL authentication exposure, durable provider budgets, backup/deployment controls and AI calibration remain separate release gates. No n8n/OAuth/Gmail/Calendar action is needed for this milestone.

AGENT LEARNINGS APPLIED

- LEARN-001 — compilation, SQL translation, synthetic HTTP/browser and actual PostgreSQL/provider evidence separated; failed attempts retained.
- LEARN-002 / LEARN-006 — asserted denied writes/provider sends, exact statuses, correct actor isolation and the real stale-session failure.
- LEARN-003 — isolated build outputs and explicit current API references; no application-host shutdown or normal binary overwrite.
- LEARN-004 — existing .NET/EF/React/Node/Edge tooling only.
- LEARN-005 — existing worker routing/claim fences retained; no broad worker/queue execution.
- LEARN-008 / LEARN-009 — metadata/no-tracking queries and separate future database contexts; mocks not substituted for PostgreSQL evidence.
- LEARN-010 — transaction disposal owns rollback on early returns/errors; no duplicate explicit rollback was added.
- LEARN-013 — project test/build invocations used project-appropriate MSBuild flags.

NEW LEARNING CANDIDATE (registry unchanged): every delayed action that resets the root session needs the same generation binding as delayed authentication failures; logout acknowledgements can otherwise invalidate a newer login.

**Verdict: SOURCE HARDENING VERIFIED WITH SCOPED SYNTHETIC TESTS; POSTGRESQL RUNTIME ACCEPTANCE OPEN; ACCOUNT/DATA LIFECYCLE PARTIAL; NOT PUBLIC-READY.**

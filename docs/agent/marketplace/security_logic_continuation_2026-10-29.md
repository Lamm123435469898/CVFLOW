# CVFlow security and core-flow continuation

Date: 2026-10-29 (Asia/Bangkok). Authority: user requested another sustained development pass after Phase 1–2. Scope: source hardening, synthetic adversarial tests, isolated builds and local test fixtures. This report supersedes the affected source-status statements in `phase01_phase02_progress_2026-10-29.md`; historical evidence remains historical.

## Outcome

Fixed an authenticated-subject bypass of the new login throttle, CV filename truncation that broke downstream processing, four Candidate UI races/stale-result paths, ignored pre-cancellation in storage, missing interview response cache controls, and ineffective enforcement of the existing Copilot prompt budget. Strengthened JWT and endpoint-security tests that previously allowed misleading passing results.

No database, schema, credential, HBA, worker activation, n8n, OAuth, provider spending or deployment change was made. No PostgreSQL-backed golden path was rerun. The existing application host was not restarted; .NET builds and frontend builds were isolated from its normal output directories.

## Findings and implemented behavior

### Login quota bypass

`MarketplaceRateLimiting` previously used the actor-or-IP partition for `auth-login`. The Login action allows anonymous requests but still receives a validated bearer identity when supplied. Six requests bearing six different valid synthetic JWT subjects therefore reached authentication despite the stated five-per-IP limit. A real JWT/HTTP regression reproduced this: request six returned 401 instead of 429.

Login now always partitions by the observed remote IP, including when a bearer token is supplied. Existing marketplace/CV-check actor partitioning and all existing thresholds remain unchanged. The negative regression checks that authentication is called exactly five times. Forwarded headers cannot select the key. The policy is still process-local and requires reviewed proxy/shared-quota behavior before public deployment.

### Authorization verification gaps

The previous coverage test accepted any new `[AllowAnonymous]` action and did not account for a controller-level anonymous override. It now checks an explicit inventory of the seven existing anonymous-capable actions, includes the HMAC webhook route instead of skipping its controller, checks inherited anonymous behavior, and checks expected Recruiter/Admin versus Candidate roles on protected actions. This is a metadata regression guard; it does not replace resource-level tests or prove webhook HMAC behavior.

Several JWT tests previously asserted only that a response existed, or merely that it was not 401. A server error could pass those assertions. They now require the actual expected 401/403/404 responses. Valid-token resource probes use a strict fake metadata reader so they cannot reach the dummy PostgreSQL target. Added real signed-JWT HTTP cases verify unsupported roles are denied before metadata access and forged `CreatedBy`/`Role` body fields cannot change a Job's persisted actor or grant Candidate access. Missing/malformed subject tests now exercise the middleware rather than only decoding JWT strings.

The expired-token helper now uses five minutes in the past, beyond the existing 30-second clock skew. Production JWT parameters were not changed.

The registration size-limit fixture now has real strict store/hasher mocks and a positive 202 control. Oversized input must receive 413 with zero store/hash calls; a valid synthetic request must call those dependencies exactly once. Null dependency placeholders were removed.

### CV filenames

Both recruiter upload and Candidate self-check shortened names by taking the first 200 UTF-16 code units. A long valid name lost its suffix, so a later Resume worker could not select a parser and the download service could reject the file. Two service regressions reproduced the missing `.pdf` suffix before the fix.

The new shared `ResumeFileName.Sanitize` removes directory components using both separator styles, strips control characters, preserves `.pdf`/`.docx`, and shortens the stem within the existing 200-unit limit without splitting Unicode surrogate pairs. It is used for recruiter upload receipts/records, rejected upload names, private-check records and authenticated downloads. Vietnamese names remain intact. This is display-name handling; opaque storage keys, original file bytes, hashes and sharing policy are unchanged.

Already persisted names that lost their suffix were not inspected or rewritten. Their recovery requires a separately scoped data review; this pass does not claim to repair historical records.

### Candidate UI races and stale submission actions

Browser regressions against the built React app reproduced:

1. A delayed initial public list replaced a newer completed search.
2. Two rapid Job clicks sent two detail requests.
3. Navigation/file controls stayed usable during a pending CV check, allowing conflicting UI actions.
4. Selecting another, oversized CV left the previous result and sharing consent actionable.

The UI now tracks list-request generations, ignores obsolete initial-list responses/errors, uses a synchronous in-flight operation ref to prevent duplicate work before a render, and disables relevant navigation/input controls while processing. Changing the selected CV immediately removes its previous result and application consent. Check submission clears those states before local validation. A stable input ref clears the chosen file after success without remounting the input when a result disappears.

These are UX/state safeguards. Server-side ownership, current-publication checks, explicit sharing consent and database uniqueness remain the authorization/idempotency boundary.

An additional synthetic markup-injection test verifies JD text and AI evidence render literally, produce no injected image node/request, and do not execute an `onerror` payload. This is a targeted XSS regression, not a comprehensive penetration test.

### Storage cancellation

`OpenReadAsync` and `DeleteFileAsync` accepted but ignored a pre-canceled token. Both regressions failed before the fix. Save/read/delete now check cancellation before their method's filesystem operation. Synthetic tests verify a canceled read returns no open stream and a canceled delete preserves its owned sentinel bytes.

Cancellation remains cooperative. This does not interrupt an OS operation already in progress, establish hard process/resource containment, or change uncertain-commit compensation behavior.

### Interview cache controls

Five HTTP assertions found no `no-store` header on successful recruiter creation/approval, public slot lookup/booking, and missing-token responses. Both interview controllers now use the established `ResponseCache(NoStore = true, Location = None)` policy. Final HTTP tests pass. No invitation was sent, no slot in PostgreSQL was booked, and no automation worker was enabled. Query-token exposure in server/proxy logs and the eventual booking-page referrer policy remain separate deployment concerns.

### Copilot budget

The existing 25,000-character budget reserved an approximate 500 characters for the question but did not bound required context. Four oversized metadata/question cases still sent a fake provider request; a long CV plus a valid 1,000-character question produced a 25,619-character prompt. All five regressions failed before the fix.

The adapter now reserves the exact question/heading/truncation-marker space, keeps the complete question, shortens only the CV under the existing explicit partial-coverage behavior, and refuses oversized required metadata before HTTP. The final assembled prompt is checked against the unchanged 25,000-character ceiling. A static, sanitized `CopilotContextValidationException` uses the existing HTTP 409 handling. Required evidence/criteria are not silently dropped to fit. Unicode truncation avoids splitting a surrogate pair.

This is a character/request construction bound, not a Gemini token count, monetary quota, or hard memory limit for already-loaded context.

## Fresh verification

| Final check | PASS / FAIL / SKIP | Evidence boundary |
|---|---|---|
| Selected API regression | 161 / 0 / 0 | JWT/MVC/controllers, InMemory/mocks, local Kestrel request-size controls; no PostgreSQL |
| Full Application project | 206 / 0 / 0 | Unit/engine/service mocks; no Infrastructure reference or DB fixture |
| Infrastructure AI + local storage | 73 / 0 / 0 | 65 fake HTTP/stream/DI AI cases and 8 disposable-file cases; includes the existing real 30-second body deadline observation |
| Frontend contracts | 14 / 0 / 0 | Node synthetic adapter/contracts |
| New Candidate security/race browser suite | 5 / 0 / 0 | Current isolated production build, real Edge/React, intercepted synthetic API |
| Existing frontend browser suite | 4 / 0 / 0 | Current isolated build, synthetic UI/session/mobile/expiry checks |
| Frontend production compilation | SUCCESS | 18 modules, existing dependencies, output under scratch |

These are per-suite results. Reruns and subsets are not added as extra tests; this is not a full-solution or real-provider acceptance claim.

Final API evidence: `scratch/security-continuation-evidence/api-final.trx`. The final API run used a clean output tree and did not report the duplicate xUnit adapter warning seen in earlier mixed-output runs. Existing Application/Infrastructure outputs were not used to fabricate this result.

### Failed attempts and fixture limits

- Login quota: one failing real-JWT regression before the IP-only correction.
- Long filenames: two failing service cases before suffix-preserving sanitization.
- Candidate browser: three demonstrated state/race failures before the first UI fix; a fourth stale-result failure was then reproduced and corrected.
- Storage: two failing pre-cancellation cases before I/O checks.
- Interview cache controls: five failing assertions before the controller attributes.
- Copilot: five failing budget assertions before exact allocation and pre-HTTP rejection.
- Browser startup: initial fixture attempts timed out before product actions. Waiting for the initial demo cards and using the established desktop viewport allowed the three intended failures to be reproduced. A later XSS-suite run had one more timeout while waiting for the first mode-switch click to become stable; the other four cases passed. The fixture operation budget was raised from 10 to 20 seconds and case budgets from 25 to 45 seconds, without forcing clicks, removing assertions or changing product code. The final five cases passed. The cause of intermittent Edge bootstrap delays remains unresolved; a passing rerun does not prove that cause fixed.

Browser page traffic was restricted to the fixture's loopback origin; API responses were synthetic. This is not a claim that all background Windows/Edge networking was isolated or measured.

## Files changed in this pass

Application/source:

- `src/CVFlow.Api/Marketplace/MarketplaceRateLimiting.cs`
- `src/CVFlow.Api/Controllers/InterviewsController.cs`
- `src/CVFlow.Api/Controllers/PublicInterviewsController.cs`
- `src/CVFlow.Application/Resumes/ResumeFileName.cs` (new)
- `src/CVFlow.Application/Resumes/UploadResumeService.cs`
- `src/CVFlow.Application/Marketplace/MarketplaceService.cs`
- `src/CVFlow.Application/Jobs/RecruiterWorkspaceService.cs`
- `src/CVFlow.Infrastructure/Storage/LocalFileStorage.cs`
- `src/CVFlow.Infrastructure/AI/GeminiAIService.cs`
- `frontend/src/main.jsx`

Tests:

- `tests/CVFlow.Api.Tests/Controllers/AuthControllerTests.cs`
- `tests/CVFlow.Api.Tests/Controllers/AuthorizationCoverageTests.cs`
- `tests/CVFlow.Api.Tests/Controllers/JwtPipelineTests.cs`
- `tests/CVFlow.Api.Tests/Controllers/InterviewsControllerTests.cs`
- `tests/CVFlow.Api.Tests/Controllers/PublicInterviewsControllerTests.cs`
- `tests/CVFlow.Api.Tests/Helpers/JwtTestHelper.cs`
- `tests/CVFlow.Api.Tests/Marketplace/MarketplaceRateLimitingTests.cs`
- `tests/CVFlow.Api.Tests/Marketplace/MarketplaceRegistrationRequestLimitTests.cs`
- `tests/CVFlow.Application.Tests/Marketplace/MarketplaceTests.cs`
- `tests/CVFlow.Application.Tests/Marketplace/RecruiterUploadSafetyTests.cs`
- `tests/CVFlow.Application.Tests/Marketplace/ResumeFileNameTests.cs` (new)
- `tests/CVFlow.Infrastructure.Tests/Storage/LocalFileStorageTests.cs`
- `tests/CVFlow.Infrastructure.Tests/AI/CopilotPromptBudgetTests.cs` (new)
- `frontend/tests/candidate-races.mjs` (new)

Documentation: this report and a current-status addendum in `completion_backlog_2026-10-28.md`. No Git metadata exists at this workspace root, so the inventory is based on the edits performed, not a Git comparison.

Generated artifacts are under the `scratch/security-continuation-*` trees, plus ordinary .NET intermediate files. Existing browser screenshots were preserved: the old browser suite was run with an isolated working directory and a copy of the current generated build. Normal `frontend/dist` was not rebuilt in this pass. No dependencies were installed or upgraded.

## Reproduction commands

From `D:\CVFlow`, using installed tooling and existing restored assets:

```powershell
dotnet test tests\CVFlow.Application.Tests\CVFlow.Application.Tests.csproj --no-restore -m:1 /nodeReuse:false -p:UseSharedCompilation=false -p:NuGetAudit=false -p:BuildInParallel=false -p:BaseOutputPath=D:\CVFlow\scratch\security-continuation-application-output\ --logger "console;verbosity=minimal"
dotnet test tests\CVFlow.Infrastructure.Tests\CVFlow.Infrastructure.Tests.csproj --no-restore --filter "FullyQualifiedName~CVFlow.Infrastructure.Tests.AI|FullyQualifiedName~LocalFileStorageTests" -m:1 /nodeReuse:false -p:UseSharedCompilation=false -p:NuGetAudit=false -p:BuildInParallel=false -p:BaseOutputPath=D:\CVFlow\scratch\security-continuation-storage-output\ --logger "console;verbosity=minimal"
dotnet test tests\CVFlow.Api.Tests\CVFlow.Api.Tests.csproj --no-restore --filter "FullyQualifiedName~AuthControllerTests|FullyQualifiedName~JwtPipelineTests|FullyQualifiedName~AuthorizationCoverageTests|FullyQualifiedName~MarketplaceRateLimitingTests|FullyQualifiedName~MarketplaceRegistrationRequestLimitTests|FullyQualifiedName~MarketplaceDataTests|FullyQualifiedName~RecruiterWorkspaceHttpTests|FullyQualifiedName~ResumesControllerTests|FullyQualifiedName~CandidateDecisionApiTests|FullyQualifiedName~InterviewsControllerTests|FullyQualifiedName~PublicInterviewsControllerTests|FullyQualifiedName~CopilotApiTests|FullyQualifiedName~RecruiterReviewQueryServiceGuardTests|FullyQualifiedName~ResumeProcessingWorkerTests" -m:1 /nodeReuse:false -p:UseSharedCompilation=false -p:NuGetAudit=false -p:BuildInParallel=false -p:BaseOutputPath=D:\CVFlow\scratch\security-continuation-api-final-output\ --results-directory D:\CVFlow\scratch\security-continuation-evidence --logger "trx;LogFileName=api-final.trx" --logger "console;verbosity=minimal"
```

From `D:\CVFlow\frontend`:

```powershell
node --test tests/contracts.test.mjs
node node_modules/vite/bin/vite.js build --outDir D:/CVFlow/scratch/security-continuation-frontend
node tests/candidate-races.mjs D:/CVFlow/scratch/security-continuation-frontend
```

The existing `frontend/tests/browser.mjs` was executed from `scratch/security-continuation-browser` with the current generated files copied to its `dist` subdirectory. It writes synthetic screenshots into that working directory's `artifacts`; it does not invoke the persisted/real-provider acceptance scripts.

## Newly confirmed remaining work

Source review found additional input/cost exposure that was not implemented as a new product limit in this pass:

- `CreateJobRequest.Description` and `UpdateJobRequest.Description` have no explicit application length bound; `JobService` does not add one. `AnalyzeJobDescriptionService` checks nonempty text and enqueues work; `GeminiAIService` sends the full JD. Effective runtime server body limits were not inspected.
- Recruiter JD analysis, screening trigger and Copilot routes lack endpoint-specific request throttling. Repeated authorized analysis requests create distinct queue entries through `AIProcessingJobRepository.EnqueueAsync`. This is an authenticated resource/cost-abuse concern when workers/providers are enabled; this pass did not execute that abuse against a running backend.
- Manual requirement edits have no count/text budget at the request/service boundary. Publication can expose a confirmed snapshot with more than 20 requirements, while the current Candidate evaluator refuses more than 20. Decide whether public publication must honor that current evaluator capacity or the evaluator should support a larger bounded shape; do not silently redefine publishing eligibility.

Recommended next source task: define and enforce JD/requirement payload budgets and actor-specific AI-trigger throttling before queue/provider work, add no-side-effect negative cases and clear UI errors, and retain existing historical requirement versions. Durable cross-instance/provider-spend enforcement and queue coalescing require an explicit design; in-process rate limits alone are not that guarantee.

Public release still requires PostgreSQL authentication containment, account verification/recovery/revocation, approved CV retention/withdrawal/deletion and orphan reconciliation, parser hard containment, deployment/proxy/TLS/CSP/secret custody, backup/restore, and calibrated AI quality evidence. Interview durable-dedupe/runtime/OAuth acceptance remains separate. No release gate is closed merely by the passing test counts here.

## Learnings

AGENT LEARNINGS APPLIED

- LEARN-001 — separated build, mocks, local HTTP/browser and PostgreSQL/provider evidence; historical acceptance was not called fresh.
- LEARN-002 / LEARN-006 — reproduced security/logic failures before correction and asserted denied side effects, exact HTTP statuses and provider call counts.
- LEARN-003 — used workspace-local isolated build outputs and a clean final API output tree, without changing protected caches or stopping the running host.
- LEARN-004 — used existing .NET/React/Node/xUnit/Moq/Edge tooling; no dependency additions.
- LEARN-012 — fixed the expired-JWT helper to exceed the configured clock skew.
- LEARN-013 — used MSBuild flags only with project-based test invocations.

NEW LEARNING CANDIDATES (registry not modified)

- An anonymous-capable login route must use its intended network quota key even when an unrelated valid bearer identity is present.
- Truncating display filenames must preserve the suffix when downstream parsing/download behavior depends on it.
- A response-exists assertion can hide an HTTP 500 and cannot establish token rejection.
- Changing a CV must invalidate prior result/sharing actions before local validation can fail.
- A context budget must account for every section and marker, not just the text selected for truncation.

**Final status: PASS WITH LIMITATIONS — the listed source changes and synthetic/offline checks passed; public, PostgreSQL-backed and live-provider acceptance remain open.**

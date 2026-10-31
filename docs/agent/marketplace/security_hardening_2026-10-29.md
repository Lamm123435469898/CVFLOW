# CVFlow — Security and Logic Hardening Pass

Date: 2026-10-29 (Asia/Bangkok). Scope: source review, one bounded worker-cost guard, and offline/synthetic regression tests. No database, WSL, external provider, n8n, OAuth, credential, configuration, or service operation was performed.

## Result

Recruiter resume processing now rejects a document that expands to more than 16 chunks before sending its parsed text to profile extraction or embedding providers. The existing private CV evaluator already enforces a 16-chunk ceiling; the recruiter worker previously sent the profile request first and then embedded every chunk without a cap. The new guard is fail-closed and never truncates evidence. Oversized inputs are recorded through the existing finite `INVALID_PROCESSING_DATA` worker failure category and existing retry/DLQ policy. A new synthetic ZIP-expansion attack test also confirms the current upload guard rejects a highly compressed DOCX whose uncompressed entry exceeds its 20 MiB limit while the archive itself remains below the 5 MiB upload limit.

This reduces provider fan-out and cost from a large or adversarially verbose CV. It does **not** establish parser CPU/memory containment: PDF/DOCX extraction still runs in-process, and a parser can consume resources before the worker receives its output. Process isolation and hard resource budgets remain a separate public-release blocker.

## Changes

- `src/CVFlow.Application/AI/ResumeTextChunker.cs`: provides the shared `MaxChunks = 16` capacity constant.
- `src/CVFlow.Application/Marketplace/PrivateCvEvaluator.cs`: uses the shared chunk ceiling rather than a duplicated literal.
- `src/CVFlow.Api/Workers/ResumeProcessingWorker.cs`: chunk before profile extraction; refuse empty or over-capacity work before any provider call; cap at the same 16 chunks accepted by the private CV evaluation flow.
- `tests/CVFlow.Api.Tests/Workers/ResumeProcessingWorkerTests.cs`: synthetic oversized-text attack case verifies no AI profile, embedding, or persistence call occurs and failure is routed through the existing finite invalid-processing category; the positive worker case now verifies exactly 16 chunks still complete.
- `tests/CVFlow.Application.Tests/Marketplace/CvContainerSafetyTests.cs`: generates a memory-only, highly compressed synthetic DOCX payload over the decompressed-size threshold and verifies rejection.

No schema, queue state model, retry policy, endpoint, scoring rule, upload limit, or provider adapter changed.

Files changed:

- `src/CVFlow.Application/AI/ResumeTextChunker.cs`
- `src/CVFlow.Application/Marketplace/PrivateCvEvaluator.cs`
- `src/CVFlow.Api/Workers/ResumeProcessingWorker.cs`
- `tests/CVFlow.Api.Tests/Workers/ResumeProcessingWorkerTests.cs`
- `tests/CVFlow.Application.Tests/Marketplace/CvContainerSafetyTests.cs`
- `docs/agent/marketplace/security_hardening_2026-10-29.md`

Build output was isolated under `scratch/security-test-output/`; it did not overwrite the binaries held by the already-running local host.

## Fresh verification

- `dotnet test tests/CVFlow.Api.Tests/CVFlow.Api.Tests.csproj --no-restore --filter FullyQualifiedName~ResumeProcessingWorkerTests ...` first encountered a file-lock conflict because the existing `.NET Host` PID 26484 held API dependency DLLs open. Only the test/build command was interrupted; the host was not stopped.
- Reran the focused build/test with isolated `BaseOutputPath=D:\CVFlow\scratch\security-test-output\` after the final source/test edits: **6 passed, 0 failed, 0 skipped**. Domain/Application/Infrastructure/API/API.Tests compiled into the isolated output tree. The worker class includes the exact-16 positive boundary and over-capacity negative case.
- Focused API suites (`CandidateDecisionApiTests`, `InterviewsControllerTests`, `RecruiterReviewQueryServiceGuardTests`, `CopilotApiTests`, `ResumesControllerTests`, `RecruiterWorkspaceHttpTests`, `MarketplaceRateLimitingTests`): **104 passed, 0 failed, 0 skipped** using the final compiled test assembly. These are JWT/MVC/InMemory/mock assertions, not PostgreSQL tests.
- Application `CvContainerSafetyTests` + `PrivateCheckCapacityTests`: **9 passed, 0 failed, 0 skipped**. The exact synthetic ZIP-expansion test was also run by name and passed.
- Frontend `node --test tests/contracts.test.mjs`: **14 passed, 0 failed**.
- `CvContainerSafetyTests`: **5 passed, 0 failed**; the new ZIP-expansion test was then rerun by exact name and passed. The installed test environment reports duplicate xUnit adapter registrations; discovery and execution succeeded, so this is a non-blocking tooling warning.

Counts are per executed command; they are not represented as a full-suite total. No PostgreSQL/WSL/runtime/provider or real-file test was run.

## Current source review and risk ranking

| Priority | Finding | Current evidence / disposition |
|---|---|---|
| P0 before Internet exposure | PostgreSQL authentication containment | Historical test-path evidence says an incorrect password authenticated on a disposable verification target; the effective HBA cause was not established. This is historical evidence, not a claim about current Development HBA. No HBA or credential action was taken. Requires a separately scoped operator-approved remediation and negative/positive auth verification. |
| P0 before Internet exposure | Parser hard resource containment | PDF/DOCX extractors execute in-process and cooperative cancellation does not prove a hard CPU/RAM ceiling. The new worker guard only prevents downstream provider fan-out after extraction. A bounded process/container isolation design and adversarial fixtures remain required. |
| P0 before Internet exposure | Candidate data lifecycle | Retention, withdrawal/deletion behavior and orphan-file reconciliation remain undefined or incomplete in the current reports. Do not delete or rewrite existing records/files until policy and exact owned-target boundaries are approved. |
| P0 before Internet exposure | Account lifecycle and login abuse | Login returns a generic failure and avoids logging identity/password, but `AuthController.Login` has no rate-limit attribute/policy. Existing `marketplace` (30/min) and `cv-check` (3/min) policies do not protect login. Email verification, recovery and session revocation are also listed as incomplete. A login threshold and recovery/verification product policy need owner approval before implementation. |
| P1 quality gate | AI score interpretation and reliability | UI correctly labels the score as semantic similarity `/100`, not percentage of requirements or hiring probability. Live provider success is not a labeled quality/calibration evaluation. Do not revise the score formula without a product contract and reviewed synthetic/consented evaluation set. |
| P1 integration gate | PostgreSQL/deployment acceptance | Recent reports contain bounded local Development and disposable-DB evidence, but this pass did not rerun it. No public deployment, TLS/CSP, backup/restore, multi-instance rate-limit, or production secret-custody acceptance is claimed. |
| P2 scope | Interview automation | n8n/Gmail/Calendar remains separate and is not needed for the core public-job/private-self-check flow. Keep the dispatcher and live integrations disabled until their separate durable-dedupe and provider approvals are met. |

The latest authorization hardening report remains the source for recruiter resource-access changes. Focused source and API tests were freshly rerun here; broader PostgreSQL or production authorization behavior is not inferred from them.

### Concrete operator decisions still needed

- Login abuse control needs an accepted limit/window and partition policy (IP, account, or both), trusted-proxy assumptions, and whether the production deployment is single- or multi-instance. The current limiter is in-process; it does not itself establish a shared cluster-wide quota.
- Retention policy must distinguish a private `PrivateCvCheck` from an applied CV. `MarketplaceService.CheckAsync` stores the candidate's original file and private check; `MarketplaceStore.ApplyAsync` creates a `Resume` and `JobApplication` using that same storage key after separate consent. A deletion or withdrawal implementation must not remove a file still referenced by an application, and must define treatment of parsed text, embeddings, screening results/evidence, recruiter decisions, logs/backups, and orphaned files. No deletion is safe to infer from current code or FK behavior alone.
- Parser hard isolation requires choosing a supported local/deployment boundary (for example a separately supervised process or container) and explicit CPU, memory, wall-clock, input/output, and concurrency budgets. The present worker guard is not that isolation boundary.

## Safest next sequence

1. Decide login abuse-control policy: per-IP/per-account behavior, threshold/window, reverse-proxy trust, response/Retry-After behavior, and whether deployment will be single- or multi-instance. Then implement and adversarially test it without account lockout enumeration.
2. Approve a retention/withdrawal/deletion contract, including what happens to an applied CV, its private self-check results, embeddings, audit history, and orphaned physical files. Only then implement deletion/reconciliation.
3. Design parser isolation with hard CPU, memory, output and deadline limits; keep uploaded bytes immutable and return a finite failure category. Runtime security acceptance must use synthetic documents and a disposable isolated runner.
4. Separately resolve PostgreSQL authentication containment with an explicit target, recovery path and independent wrong-secret tests. Do not infer current HBA state from historic reports.
5. Add a labeled AI quality review before making any claim about percentage-of-criteria or hiring suitability.
6. Run remaining release checks on explicitly identified, isolated targets; no Development reset helper is authorized by this report.

## Authorization boundary and evidence limits

No source-of-truth conflict was found for the 16-chunk ceiling: the existing private CV evaluator already rejects inputs over 16 chunks and states it does not silently truncate. The recruiter worker now applies the same bound before profile extraction. The product owner should still decide whether that shared capacity remains acceptable for recruiter CVs if real usage exposes legitimate longer documents.

The local UI/host was left untouched. The initial build was stopped after detecting the live host's file lock; a second isolated-output verification avoided overwriting locked binaries. No database, application data, CV file, credential, password verifier, network endpoint, service, or provider was accessed.

## Agent learnings applied

- LEARN-001 — compilation, unit tests, PostgreSQL, runtime and provider evidence are separated; no full-suite or external acceptance claim is made.
- LEARN-002 and LEARN-006 — the synthetic oversized-input test asserts provider/persistence side effects are absent, not only that a failure is returned.
- LEARN-005 — worker routing and queue ownership semantics remain unchanged.
- LEARN-008/009/010 — no shared-context concurrency or transaction/rollback behavior was changed.

**Status: PASS WITH LIMITATIONS — bounded worker provider fan-out hardened and focused offline tests passed; parser isolation and other public-release gates remain open.**

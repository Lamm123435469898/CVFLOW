# Recruiter authorization hardening — 2026-10-29

## Scope and result

This was a focused source hardening pass over recruiter-side attribution and indirect resource reads. Current source already had the creator-only Job authorizer wired into most Job operations; this pass did not attempt a project-wide rewrite or claim that every release weakness is closed.

The pass removed caller-selected audit identities from decision/interview application contracts, enforced Job access inside the independently callable Copilot context query, checked candidate-to-run membership before loading candidate PII/CV text, and verified that the Job used after loading a Run or Interview still matches the Job returned by authorization.

## Changes

- `ICandidateDecisionService.RecordDecisionAsync` no longer accepts `actorUserId`. `CandidateDecisionService` derives the persisted actor from `IJobAccessAuthorizer.RequireRecruitmentActor()` before checking Job access or reading eligibility.
- `IInterviewApplicationService.CreateInterviewAsync` no longer accepts `createdBy`. `InterviewApplicationService` derives creator attribution from the authenticated principal. Interview approval now compares the loaded interview's `JobId` against the authorized parent `JobId` before returning idempotent success or writing an outbox event.
- `CopilotContextQueryService` now requires and invokes the authorizer itself, so direct service resolution cannot bypass Job access. It verifies the loaded run still belongs to the authorized Job, checks the run/candidate result relation before loading candidate PII or parsed resume text, and maps absent/mismatched resources to the existing generic resource-not-found contract.
- `RecruiterReviewQueryService` now verifies that the loaded run still belongs to the authorized Job and returns the generic access failure if the resource disappeared or its parent changed after the metadata authorization read.
- Controllers, interfaces and test call sites were updated. Regression tests cover service-derived actor attribution, denied Copilot access, mismatched authorized parents, candidate/run mismatch, and unchanged controller behavior.

No schema, migration, endpoint, role policy, queue routing, provider, or public candidate workflow was changed.

## Verification

- Application authorization and interview unit tests: **23 passed, 0 failed**.
- Selected API/controller and in-memory authorization tests (`CandidateDecisionApiTests`, `InterviewsControllerTests`, `RecruiterReviewQueryServiceGuardTests`, `CopilotApiTests`): **73 passed, 0 failed** on the final run.
- Infrastructure test project: **build passed, 0 warnings, 0 errors**. Tests were not executed because that project contains PostgreSQL reset/connection fixtures.
- API and its dependencies compiled as part of the selected API test run. Builds used existing assets (`--no-restore`) and an isolated output directory because an existing local .NET host held the normal API output DLLs open. That host was not stopped.
- An initial API test run exposed a fixture issue: the candidate-membership test seeded a Pending run, so the expected membership denial was never reached. The fixture was changed to a Completed synthetic run, and the full selected API set then passed 73/73. No production assertion was weakened.
- One initial `dotnet build` invocation used the unsupported `--logger` option and failed before building; the corrected build command succeeded.

No PostgreSQL connection/query, WSL, Gemini request, n8n, external network operation, credential inspection, migration, service restart, or deployment was performed in this pass.

## Limits and remaining work

- These tests establish application call-order and response behavior with mocks/in-memory EF; they do not prove PostgreSQL query translation, deployed schema compatibility, database-level atomicity, or HTTP behavior against the actual Development database.
- Authorization and subsequent data reads are not wrapped in one database snapshot/lock. Parent-ID rechecks close the observed stale-parent substitution path, but do not establish atomic isolation against every concurrent database writer.
- The project still needs separate work on database authentication containment, account verification/recovery and abuse controls, CV retention/withdrawal/deletion, parser hard resource isolation, AI score calibration/quality review, and release/deployment security. This report does not mark those items resolved.
- Historical Phase 01B and marketplace reports were not rewritten. This report records current source/test evidence only.

## Agent learnings applied

- LEARN-001 — build, unit, API and database evidence are reported separately; no database/runtime claim is inferred from mocks.
- LEARN-002 — authorization changes were exercised with negative synthetic cases, and API tests were rerun after a fixture failure.
- LEARN-005 — queue routing and worker behavior were left unchanged.
- LEARN-006 — test assertions check identity, call ordering and denied side effects, not only a pass count.
- LEARN-008/009/010 — no stale tracked-state, shared-DbContext concurrency, or duplicate-rollback behavior was introduced or modified.

**Verdict: PASS WITH LIMITATIONS — focused recruiter authorization hardening implemented and selected offline verification passed; database and release gates remain unverified.**

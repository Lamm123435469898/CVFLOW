# Persisted acceptance follow-up — 2026-10-29

## Result

The prior user-run Live acceptance returned the generic refusal message before creating a Job (`jobId` was empty and provider sends were zero in the earlier reported session). That process is no longer running, so its request logs and exception diagnostic are unavailable. The cause is **unresolved**; the evidence does not support attributing it to Gemini, PostgreSQL, or a specific API validation rule.

A fresh **Fake-only** run used a new isolated session and completed the existing main React workflow against the actual API and the dedicated verification PostgreSQL target. It passed **12/12** browser/API assertions. The provider adapter was the fixed fake handler; no Gemini request was sent. This shows the Job creation path and the tested end-to-end flow worked in this fresh synthetic session. It does not explain or erase the earlier Live refusal.

Fresh Fake sessions: `6a2fb0344b084827b569f3bd70dfa325` (initial follow-up), `148fcc5141f64e36bd67a29bad292abe` (queue-state diagnostic), and `6fe0e345983b4278bf39a60c7113753d` (revised soft-criterion wording and rejection classification).

## Fresh verification

- Persisted acceptance tool: `dotnet build tools/CVFlow.PersistedAiAcceptance/CVFlow.PersistedAiAcceptance.csproj --no-restore -m:1 /nodeReuse:false -p:UseSharedCompilation=false -p:NuGetAudit=false` — succeeded, zero warnings and errors.
- Persisted main React/API/PostgreSQL browser flow — **12 passed, 0 failed**. Covered real JWT role checks, Job creation and creator access, targeted fake JD analysis, unrelated queue isolation, explicit criteria confirmation and publication, synthetic DOCX parsing/evaluation, private candidate result, separate apply consent, recruiter-only byte-identical original CV download, duplicate-check refusal, and history after reload.
- The verified Fake flow also asserts that the owned analysis queue reaches `Completed` and the exposed failure category is null on success.
- After aligning the fixed JD with the fixture's single-soft-criterion contract and adding safe rejection categories, the main persisted Fake browser flow was run again: **12 passed, 0 failed**. Its analysis queue reached `Completed`, and both failure fields were null.
- Domain tests — **75 passed, 0 failed**.
- Application tests — **192 passed, 0 failed**.
- Frontend contracts — **14 passed, 0 failed**.
- Vite production build — succeeded; 18 modules transformed.

The persisted flow was run with provider `FAKE` against the designated disposable verification database configured by the existing launcher. New synthetic test rows and files are retained by design. No reset or cleanup was attempted. The dedicated acceptance host was stopped after the run.

## Product boundary confirmed

The user-facing score remains **Điểm phù hợp /100** for semantic similarity. It is not a literal percentage of criteria met or a hiring probability. The Candidate must give provider consent to run a private CV check; applying is a separate action that shares the original CV with the Job's recruiter. The tested flow does not claim calibrated AI quality, full recruiter screening, or public-release readiness.

## Files and generated artifacts

The follow-up changed only the isolated acceptance harness and its browser test: `tools/CVFlow.PersistedAiAcceptance/Program.cs` and `frontend/tests/persisted-ai-acceptance.mjs`. It did not change application/API business logic, schema, credentials, HBA, or configuration. The prior Vite build refreshed `frontend/dist`, and browser runs refreshed `frontend/artifacts/persisted-ai-recruiter-fake.png`; .NET build outputs and synthetic database/file rows were also produced. No reset or cleanup was attempted.

The harness `/acceptance/state` response reports the owned analysis queue status and a failure category restricted to the existing finite worker-code allowlist. It also reports a fixture rejection code limited to `AI_RESPONSE_FORMAT`, `REQUIREMENT_COUNT_MISMATCH`, `REQUIREMENT_CLASSIFIED_HARD`, or `UNEXPECTED_JD`. It never returns stored error text, provider response, SQL details, or exception messages. These fields cannot recover a stopped Live session's past queue state.

## Remaining work

1. Live session `ba91b6b56f104c688d9ae30f73535a1d` used one request with HTTP 200; the queue remained `Pending` with `INVALID_PROCESSING_DATA`, and `/api/jobs/{id}/requirements` returned `version: 0` and an empty list. This proves no requirement version was persisted. The exact output defect was not available because that Live host had launched before fixture rejection subcategories were added. The synthetic JD did not specify that its sole criterion was soft even though the harness required that; the next fixture now states this explicitly. Do not retry Live automatically or repeat provider sends without fresh operator intent. Never share API keys or real credentials.
2. The next safe product task is a read-only review of candidate account onboarding, account abuse controls, privacy retention/withdrawal, and whether ordinary users can discover public Jobs without signing in. These are separate from the now-verified synthetic Job-to-check flow.
3. Live provider quality, parser isolation/resource containment, recruiter screening after application, PostgreSQL authentication containment, and internet deployment remain unverified or blocked as described in the marketplace backlog.

AGENT LEARNINGS APPLIED

- LEARN-001 — build, unit, browser/API/PostgreSQL, and provider evidence are reported separately; Fake verification is not called Live acceptance.
- LEARN-002 and LEARN-006 — assertions exercised denied identities, privacy boundaries, duplicate side effects, persisted results, and exact file bytes rather than counting only successful UI actions.
- LEARN-005 — the targeted fake worker left the unrelated pending queue sentinel untouched.
- LEARN-008 — existing atomic queue claim results retain the required no-tracking behavior.

NEW LEARNING CANDIDATES

- The Live provider returned HTTP 200 but no requirement version was persisted. The worker outcome was not observable in the old harness, so the root cause remains unproven. The Fake-only diagnostic enhancement and full rerun address observability without making another Live request.

Verdict: **FRESH FAKE PERSISTED FLOW VERIFIED (12/12); PRIOR LIVE REFUSAL UNRESOLVED; LIVE ACCEPTANCE NOT VERIFIED.**

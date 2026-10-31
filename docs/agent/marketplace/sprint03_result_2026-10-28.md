# Marketplace sprint 3 — isolated PostgreSQL and provider transport hardening

Date: 2026-10-28. This report supersedes pending acceptance statements in sprint 2 only where fresh evidence is listed below. It does not establish public-release readiness.

## Delivered

- Real PostgreSQL claim/recovery/batch race fixtures use independent contexts, durable assertions and bounded synchronization. Recovery cannot reset a newer claim generation; concurrent recoverers increment retry once; batch finalization holds the claim lock through dependent writes. A later SQL failure rolls back earlier batch writes.
- ResumeProcessingWorker no longer performs an unfenced pre-provider Processing write. Terminal failure locks and rechecks the exact claim generation, then commits job/resume failure together. Stale claims cannot overwrite a newer result; dependent-write failure rolls back. The resume stream is disposed and host cancellation is propagated.
- RecruiterApplications query now materializes an ordered, bounded server projection before enum/DTO formatting. A real PostgreSQL golden-path test exposed the previous LINQ translation failure.
- GeminiAIService uses x-goog-api-key headers instead of query-string keys for JD, profile and Copilot requests. HTTP status failures exclude provider bodies; transport failures exclude the original exception chain. Requests/responses are disposed. Embedding request/response disposal is also explicit.
- Both typed provider clients disable automatic redirects and redact API-key/Authorization headers in standard HttpClient logging. This does not establish zero secret exposure: keys still exist in managed memory and request headers, and custom diagnostic instrumentation needs a separate review.

## Actual evidence

| Group | Result | Boundary |
|---|---|---|
| Isolated Infrastructure All | 43 PASS, 0 FAIL | 7 target-guard synthetic cases and 36 real PostgreSQL cases; executed earlier in this sprint, not rerun after unrelated Gemini changes |
| API GoldenPath | 4 PASS, 0 FAIL | Fresh rerun after transport changes: one complete fictional recruiter/candidate flow and three resume terminal-state cases |
| Infrastructure AI/storage/target guards | 40 PASS, 0 FAIL | Fresh offline mocked-provider run; includes six new transport-security cases across three operations |
| Actual local API/browser smoke | 9 PASS, 0 FAIL | Fresh real Candidate registration/login/history/logout through Vite proxy; exactly one owned fictional account removed |

GoldenPath uses actual MVC/JWT, application services, PostgreSQL, DOCX parsing, private filesystem delivery, consent/idempotent apply, worker iterations, scoring/ranking and human decision persistence. Provider and embedding outputs are synthetic; the known 100-point vector result is a test oracle, not AI-quality evidence. No external provider HTTP is permitted by the test fixture. Cross-recruiter/candidate access is denied. No hosted worker loop was enabled.

First transport test run: 38 PASS, 2 FAIL. Existing tests attempted to read request content after its newly correct disposal. They now asynchronously snapshot content inside the mocked SendAsync handler; production resource cleanup was retained. Final run: 40 PASS, 0 FAIL. These counts are reruns, not additive distinct-test totals.

First final browser-smoke attempt: 8 HTTP checks passed, browser scenario failed. A separate bounded HTTP observation established that Vite was unavailable. Started the existing installed Vite on loopback 5173 with strict port selection, then reran: 9 PASS, 0 FAIL. Both attempts removed exactly their own fictional Candidate. No dependency installation or API assertion relaxation was used.

Earlier selected sprint-2 results (not rerun here): Application Auth/Marketplace 163 PASS; API selected tests 80 PASS; frontend contracts 8 PASS and offline browser 2 PASS. Do not present these as a fresh complete solution test run.

## Database and authentication boundaries

New disposable database: `cvflow_verify_mp_cae2e0a47aa84e918782a13037d73883`, owner postgres, exact session marker checked before destructive fixture reset. It was initialized from canonical DDL plus marketplace extension; no Development records were copied. Runtime tests use existing cvflow_dev_app, not a new privileged role. Evidence/scripts reside under scratch/marketplace-verification-evidence and scratch/marketplace-*.ps1. Only this exact session-owned database was reset; cvflow_dev and historical cvflow_test were not reset.

**Important unresolved exposure:** an intentionally incorrect password authenticated on this disposable database path. This proves password correctness is not enforced on that observed path; it does not alone identify the effective HBA rule. The separately observed cvflow_dev path rejects incorrect passwords. Narrow Development SCRAM success does not resolve cluster-wide historical TCP/socket impersonation concerns. No HBA, password or role change was performed. Public release remains blocked pending separately scoped authentication containment/remediation.

The disposable database is retained for further bounded acceptance; it is not a secure production target or evidence of authentication isolation. Session markers guard accidental target selection, not a hostile database owner/superuser.

## Files and operational state

Principal source changes: ResumeProcessingWorker.cs, MarketplaceStore.cs, GeminiAIService.cs, GeminiEmbeddingService.cs and Infrastructure DependencyInjection.cs. Tests include MarketplaceQueueRaceTests.cs, MarketplacePostgresGoldenPathTests.cs, ResumeTerminalPostgresTests.cs, VerificationTargetGuardTests.cs, guarded PostgreSqlTestDatabase/TestConnectionHelper changes and GeminiTransportSecurityTests.cs; two existing Gemini tests snapshot request content during dispatch. All paths are in their existing Infrastructure/API test folders.

Local API was rebuilt and restarted on 127.0.0.1:5067 with workers, self-check provider execution and n8n disabled; Vite uses 127.0.0.1:5173. Restart intentionally invalidates previous local JWT sessions. The recruiter bootstrap helper has not been executed; a real operator password must be entered privately in a trusted local console. No email/calendar/OAuth/n8n operation, real CV read or public deployment occurred.

## Remaining work / next sequence

1. Establish the first local Recruiter account through the existing private console helper, then exercise the human-facing recruiter flow. Do not send passwords through chat.
2. Complete uncertain-commit/process-crash cases, parser resource isolation and larger-list pagination; existing concurrency tests are bounded examples, not exhaustive crash proof.
3. Review real-provider consent, keys/logging, model compatibility, quality/calibration, cost and failure handling before enabling AI workers/self-checks. Current provider tests are synthetic only.
4. Resolve cluster authentication exposure, account verification/recovery, retention/withdrawal, deployment HTTPS/security headers and production secret handling before public exposure.

A02/A03/B5 runtime remains blocked; no historical C/D/E mapping or transport PASS is inferred. Verdict: **SYNTHETIC FULL FLOW AND ISOLATED POSTGRESQL ACCEPTED FOR TESTED CASES; LIVE AI AND PUBLIC RELEASE NOT READY**.

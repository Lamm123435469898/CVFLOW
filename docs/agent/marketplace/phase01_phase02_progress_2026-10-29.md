# CVFlow Phase 1–2 progress

Date: 2026-10-29. This report records a bounded implementation/verification pass after the user authorized continuing from the core MVP into security hardening.

## Phase status

**Phase 1 — core recruiter/candidate workflow: DELIVERED IN SOURCE; prior integrated acceptance is historical evidence.** The latest persisted-AI acceptance report records a synthetic-provider browser/API/PostgreSQL flow at 12/12, including recruiter Job creation, reviewed/confirmed criteria, publication, private Candidate check, separate application consent, recruiter CV access, isolation, and reload/history. This turn did not rerun that database-writing golden path. Fresh checks in this turn cover API auth/marketplace contracts and frontend contracts only.

**Phase 2 — security hardening: PARTIAL.** This pass bounds unauthenticated login and Candidate-registration request bodies, introduces login throttling, and repairs an authorization-coverage test that rejected the intended action-level policy design. It does not make CVFlow public-ready.

## Changes

- `src/CVFlow.Api/Controllers/AuthController.cs`: caps the login controller request body at 16 KiB and applies the `auth-login` rate-limit policy.
- `src/CVFlow.Api/Controllers/MarketplaceController.cs`: caps Candidate registration request bodies at 16 KiB. The value comfortably exceeds the current 255-character email and 128-character password contract.
- `src/CVFlow.Api/Marketplace/MarketplaceRateLimiting.cs`: adds a fixed-window limit of five login requests per minute, with no queue. Anonymous traffic is partitioned by the observed remote IP using the existing partition helper. Forwarded headers remain untrusted.
- `tests/CVFlow.Api.Tests/Controllers/AuthControllerTests.cs`: exercises the real login route through the production policy, verifies the sixth request receives 429 before calling authentication again, and verifies oversized known-length and chunked request bodies receive 413 before the auth service is called.
- `tests/CVFlow.Api.Tests/Marketplace/MarketplaceRegistrationRequestLimitTests.cs`: new Kestrel loopback test verifies oversized registration input receives 413.
- `tests/CVFlow.Api.Tests/Marketplace/MarketplaceRateLimitingTests.cs`: includes the production login policy in the IP-partition and sanitized 429 assertions.
- `tests/CVFlow.Api.Tests/Controllers/AuthorizationCoverageTests.cs`: checks each routed controller action for explicit `[Authorize]`, inherited controller authorization, or `[AllowAnonymous]`. Public marketplace routes are intentional; recruiter/candidate routes retain their explicit role policies. The webhook controller continues to use its separate signature-security contract.

The repository root has no Git metadata, so a Git diff/status could not be used. The list above is the exact file scope edited in this pass; existing user changes could not be compared against a version-control baseline.

## Verification

- API selected tests: **47 passed, 0 failed, 0 skipped**. This final command included AuthController, JWT pipeline, authorization coverage, marketplace data, registration request-limit, and rate-limit tests. API and referenced projects compiled as part of the test command. Build output was isolated to `scratch/phase1-stage2-output/`.
- Frontend contracts: **14 passed, 0 failed**, run before backend-only changes in this pass. No frontend source changed.
- A first request-size test through ASP.NET `TestServer` returned 500 because that host does not model Kestrel’s request-size feature. The test was moved to an ephemeral loopback Kestrel host and then verified actual 413 behavior for fixed-length and chunked login bodies. The final selected suite passed.
- No PostgreSQL connection/query, WSL, provider request, n8n, OAuth, service restart, migration, deployment, or real CV access occurred. The Kestrel listeners existed only during isolated tests and were stopped by the fixture.

## Security and operational limits

The login cap is process-local. A multi-instance deployment needs a shared limiter or trusted gateway policy. The current project does not establish a trusted reverse-proxy chain; therefore the limiter uses only `RemoteIpAddress`. Behind a reverse proxy, this can aggregate users at the proxy address and reduce availability. Before such deployment, configure and verify trusted proxy handling and distributed throttling. Fixed-window limits also permit a short burst at a window boundary. This is a useful local safeguard, not a complete credential-stuffing defense.

The 16 KiB body caps bound request payload size; they do not replace DTO validation, authentication abuse controls, account verification or recovery. Candidate registration remains behind the existing Marketplace feature gate; login remains a core authentication endpoint.

Remaining Phase 2 blockers that need product/operations decisions or separate target approval:

1. Account verification, recovery, session revocation, and the deployment-specific trusted-proxy/shared-limit policy.
2. CV retention, withdrawal, deletion, and orphan-file reconciliation, including applied CVs, private checks, derived text/evidence, backups, and audit history. No deletion behavior was invented.
3. Hard parser CPU/memory/deadline isolation. Existing parser cancellation is cooperative; this needs an approved execution boundary and budgets.
4. PostgreSQL authentication containment. Historic trust-auth evidence remains historical; this pass did not inspect current HBA or connect to PostgreSQL.
5. Deployment TLS/CSP/security headers, secret custody, backup/restore, and multi-instance acceptance.
6. Full database-backed golden-path and provider-quality acceptance. Existing fake/provider and PostgreSQL reports were not promoted to fresh evidence by this pass.
7. Interview n8n/Gmail/Calendar remains separate and disabled until durable deduplication, crash recovery, and dedicated approvals are complete.

## Agent learnings applied

- LEARN-001 — separated compilation/unit evidence from database, provider and deployment evidence; no old golden-path result is claimed as rerun.
- LEARN-002 and LEARN-006 — tested denied/oversized behavior and downstream call counts, not only attribute presence or pass totals.
- LEARN-003 — isolated .NET output inside the workspace after prior reports documented locked application outputs.
- LEARN-004 — used existing framework/xUnit capabilities without new dependencies.
- LEARN-012 — left JWT expiration semantics unchanged and retained the existing skew contract.
- LEARN-013 — invoked `dotnet test` against the project with MSBuild flags, not against a test DLL.

New learning candidate: ASP.NET TestServer does not provide a valid runtime proof for Kestrel request-body-size enforcement; use a bounded ephemeral Kestrel integration fixture for that claim. `AGENT_LEARNINGS.md` was not modified.

**Verdict: Phase 1 source flow remains delivered with historical integrated evidence; Phase 2 partial hardening verified offline; public release remains blocked by the listed gates.**

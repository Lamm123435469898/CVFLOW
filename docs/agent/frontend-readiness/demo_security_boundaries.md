# Synthetic demo and public portfolio boundaries

2026-10-03. **Safe next frontend target: browser-only synthetic showcase. Existing backend is not certified safe for public exposure.** No deployment/security/config changes are authorized or performed by this audit. See [feature readiness](D:/CVFlow/docs/agent/frontend-readiness/feature_readiness_matrix.md).

## Three distinct operating modes

| Mode | Permitted design | Gates / prohibited assumptions |
|---|---|---|
| Browser-only synthetic portfolio | Bundled invented jobs/requirements/candidates/evidence; local in-memory edits/decisions; packaged fake CV selection; obvious Demo/Simulated/FAKE labels | No fetch to existing API/WSL/n8n/providers; no credentials/signing keys; no real CV input. Public hosting remains a separately authorized task |
| Local isolated backend demonstration | Future explicitly approved host with only synthetic DB/files, deterministic AI/provider substitutes, independently tested JWT/resource controls and disabled unrelated workers | Current production DI/Program.cs does not provide this as an established demo mode. Need approved host/test/config work; do not reuse normal CVFlow/test data or enable workers implicitly |
| Internet-facing real backend | NOT READY | Resource authorization discrepancy, workload/upload/login abuse controls, secret custody, authenticated DB topology and fresh security/runtime evidence unresolved; no deploy |

Browser-only React work can proceed independently of B5/B6/credential/HBA/ledger remediation. Those are backend/integration gates, not reasons to postpone static synthetic screen construction. A front-end 'demo' switch cannot secure or neutralize a live backend.

## Critical/high boundaries

1. **Job/resource authorization HIGH:** architecture section33 says recruiters access only authorized jobs/related resources. Inspected JobService/JobRepository and RecruiterReviewQueryService use IDs without current actor/resource authorization. R/A roles permit broad data access and mutations; review DTO includes fullName/email/evidence text. This is a source discrepancy, not a freshly exercised cross-user exploit. Clarify approved job access policy before modifying schema or introducing multi-tenancy. Client hiding routes/buttons does not fix server access.
2. **Historical database trust CRITICAL:** overnight audit reports socket/TCP trust and unresolved cvflow_test_user SCRAM correspondence. Current active state was not queried. Do not expose/relay a PostgreSQL endpoint or use trust-authenticated success as security proof. Static browser demo needs no DB and should not receive its connection configuration.
3. **Automatic live AI work HIGH:** Program.cs starts AIProcessingWorker,ResumeProcessingWorker,ScreeningProcessingWorker; Infrastructure binds GeminiAIService/GeminiEmbeddingService. Analyze/upload/screening enqueue work, so normal backend startup may contact providers. N8n:IsEnabled=false only gates n8n dispatcher/callback behavior, not AI workers. Do not start normal app to test a mock interface in this scope.
4. **Interview automation HIGH:** exported n8n guard503/manual FAKE flows and durable ledger design are not implemented reliable live dispatch. No live integrations,OAuth,email/calendar requests or callbacks. UI approval can enqueue real outbox rows even while dispatcher disabled; 'queued' isn't 'sent'. Future provider success/receipt ambiguity and cancellation race remain unresolved.
5. **Public uploads/workload HIGH:** extension/nonempty checks exist; explicit tuned file-size,count/content-signature limits,processing quotas and rate limiting are not established in inspected code. Framework defaults limit some requests but are not documented demo abuse policy. No global arbitrary document upload, JD enqueue or screening trigger exposed publicly. Do not add scanners/infrastructure unasked; approve a small bounded policy first.

## Secrets, identity, files and rendering

- No JWT signing key, Gemini key, n8n HMAC, invitation signing key, PostgreSQL credential or DPAPI material in React source/build/VITE variables/browser storage/logs. No real shared recruiter token embedded as a portfolio fixture. Login screen simulation must say Demo Recruiter, not claim server authentication.
- Future live JWT handled through approved bearer flow, kept out of URLs/logs; token expiry/local logout and401 handling mandatory. No server-side revoke/refresh endpoint exists. Demo role switches are local fictional personas, never proof of authorization or admin identity.
- Invitation token is a bearer URL binding interview/candidate/expiry. Never put real token in screenshots,analytics,referrer links,console,exports or public fixtures. Future candidate page needs reviewed HTTPS/referrer/caching/logging controls. React cannot generate a real signed token. Use visibly synthetic nonworking links until approved isolated issuance exists.
- Use invented names and example.invalid emails, synthetic JD/CV text, invented interview times and FAKE meeting URLs. Do not export current DB rows, candidate evidence or private files to populate demo. No sample file path points to real upload storage.
- Render all JD/CV/evidence/AI text as plain escaped content. No dangerouslySetInnerHTML/raw HTML/automatic remote fetch based on evidence. Source references such as resume:<id>:chunk:<index> are text metadata, not download URLs. Do not reconstruct unavailable document paths.
- Public demo accepts only packaged synthetic fixture selection; disable arbitrary File input or clearly separate it until approved isolated validation/storage is implemented. Local UI limits alone don't secure a server. No actual CV is read during this audit.
- No auto Shortlist/OnHold/Reject. Explicit recruiter button/confirmation; AI score/rank never calls decision endpoint. Preserve hard-filter failure/Unknown and requirement versions; do not make simulated decisions look committed to a server.

## Operational release gates (future approval required)

Before a backend-connected demo: approve resource access policy,isolated synthetic host/data/storage/credentials,worker/provider substitution,bounded request/rate controls and browser origin arrangement. Program lacks CORS policy; same-origin/dev proxy or narrowly allowed origins must be separately reviewed. Adding allow-all CORS is not authentication. Test independent users and object IDs,public invitation/token tamper/expiry/candidate mismatch,401/403/errors,uploads/queues and synthetic no-provider call counts on the actual isolated host.

Before portfolio deployment: review bundle/artifacts for secrets/PII,confirm no runtime backend/provider URLs or live tokens,verify simulated claims/no network behavior,review host security settings and gain explicit deployment approval. Not performed here.

Existing overnight summary is absent; existing cross-document audit is read and retained. No overnight blockers were repaired/retested. No package installation,WSL,PostgreSQL,n8n,credentials/HBA,migration,provider traffic or deployment occurred. Application test suites executed:0.

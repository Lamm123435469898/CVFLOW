# CVFlow Web — local Development MVP preparation

## Current verified state — 2026-10-28

Development schema extension is installed on cvflow_dev/public. Existing cvflow_dev_app credential authenticated through explicit 127.0.0.1:55432; private configuration still says localhost and was not rewritten. Local launcher overrides only its process connection to IPv4.

Actual local API: http://127.0.0.1:5067. Vite proxy defaults to that known endpoint; optional CVFLOW_API_ORIGIN must remain loopback. Frontend: http://127.0.0.1:5173. Browser starts in DEMO; switch to Live explicitly. Live errors never fall back to fake results.

The latest controlled acceptance covers both full recruiter/candidate browser flows through actual loopback Kestrel/JWT/PostgreSQL, private DOCX parsing/download, consent, ranking and human decisions, plus pagination and private JD edits. AI/embedding are synthetic. See `../docs/agent/marketplace/milestone05_hour_2026-10-28.md`; this is not live-provider or public-release acceptance.

## Run

Use existing installed tools; no dependency installation required for this checkout.

```powershell
Set-Location D:\CVFlow
.\scratch\start-marketplace-local.ps1
```

In another terminal:

```powershell
Set-Location D:\CVFlow\frontend
node node_modules/vite/bin/vite.js --host 127.0.0.1 --port 5173 --strictPort
```

Do not start duplicate processes if these listeners are already active. Ctrl+C stops the process in its own terminal. No services or startup tasks are installed.

Launcher requires the existing API User Secrets connection key or explicit process override matching cvflow_dev/cvflow_dev_app/55432. It never rotates that database credential. Worker processing, AI self-check and n8n are explicitly OFF. CV storage for this local launch is D:\CVFlow\.local\marketplace-cvs; historical files are not read, moved or copied. A fresh process-only JWT key means restarting the API invalidates local sessions. Secrets are not passed as arguments or saved by the launcher; its child environment can still be inspected by sufficiently privileged local processes. This is not zero exposure.

Local HTTP is a Development-only boundary. Do not expose this listener or reuse these settings as a public deployment configuration.

## Accounts and flows

DEMO accepts fictional input. Candidate: discover JD → private illustrated check → separate apply consent. Recruiter: private Job list/create → criteria edit/save/confirm → Published → explicit public snapshot → synthetic upload → run selector/review. Demo never reads or uploads file bytes and cannot download a real original CV. Demo state resets across sessions.

Live Candidate registration is enabled and returns a uniform response. Login normalizes email; case-colliding legacy identities fail closed, without rewriting old records. Private history and applications remain user-scoped. Self-check returns 503 while AI checks are off.

Recruiter public self-registration does not exist. Trusted local operator may create a new application Recruiter account interactively:

```powershell
Set-Location D:\CVFlow
.\scratch\create-local-recruiter.ps1 -Email '<your-recruiter-email>'
```

This helper is source-prepared/syntax-checked, NOT runtime-accepted yet. It asks for the password twice through Read-Host -AsSecureString, never takes a password argument, does not alter an existing account or any PostgreSQL role, and targets only the verified Development tuple. It still handles plaintext in managed memory while hashing; transcription/debugging policy is not independently accepted. Run only in a trusted interactive operator console; do not paste passwords into chat.

Recruiter UI uses server-scoped Job list, private JD editor, authenticated CV download, upload (1–10 files, 5 MB each), and bounded processing/run queries. CV/runs and Candidate check/application history have 20-item pages; old array endpoints remain compatible. Original CV downloads are attachment-only with bearer headers, no storage URL/token in URL, no-store/nosniff. Private JD edits do not update the public snapshot until explicit republish. Self-checks without application consent do not create a recruiter Resume.

Live HTTP401 or a valid server-reported expiresAt closes the in-memory session/private UI. A delayed401 from an old session cannot log out a newer one. Browser refresh still logs out intentionally; tokens are not persisted. Rate-limit errors explain Retry-After where supplied; mutating requests are never automatically retried.

With workers OFF, Development upload/analyze/screening jobs remain Pending. Polling is bounded and stops with a manual refresh option. Isolated concurrency acceptance has passed for the documented cases; this does not authorize blindly processing Development's existing queue or establish provider readiness. No Gmail, Calendar or OAuth setup is needed for the core flows. The criteria editor supports the existing required-skill rule only; absent rules remain Unknown. Private saved results remain readable after a JD closes.

## Verification

```powershell
npm test
npm run build
node tests/browser.mjs
```

These are offline frontend checks using the installed Edge. For separately controlled real local API/Development smoke:

```powershell
Set-Location D:\CVFlow
.\scratch\marketplace-live-smoke.ps1 -Browser
```

The smoke creates one fictional Candidate, keeps its temporary password/token in process memory, runs real API/browser checks, and deletes only that generated identity. Its evidence receipts contain fictional email/ID and cleanup status, never passwords or tokens. If cleanup or commit outcome is uncertain, inspect that receipt and stop; never reset Development.

Full synthetic-provider browser acceptance uses the existing guarded disposable PostgreSQL database, not Development. Build the frontend first; then run from D:\CVFlow:

```powershell
.\scratch\marketplace-run-postgres-tests.ps1 -Group All
.\scratch\marketplace-run-postgres-tests.ps1 -Group GoldenPath
```

GoldenPath starts an ephemeral Kestrel fixture on another loopback port, supplies synthetic accounts/providers, runs bounded worker iterations and closes it afterward. Node/Edge receive no inherited database/provider environment variables. It does not enable Development workers or self-checks. Inspect `artifacts/marketplace-golden-receipt.json` and the `live-synthetic-*.png` screenshots for the latest run. These fixtures require their existing owned-database receipt and installed pinned tooling; do not substitute another database if prerequisites fail.

## Remaining work

See milestone05 for exact evidence and `../docs/agent/marketplace/live_ai_readiness_2026-10-28.md` before any real-provider run. Live provider quality/calibration/cost, uncertain-commit/crash cases, retention/withdrawal, parser process isolation, account recovery/verification and public release gates remain. The disposable test database previously accepted an incorrect password: cluster authentication containment remains unresolved; do not expose publicly. Offset pagination is not a consistent snapshot across concurrent inserts; refresh page1 for new items. Production same-origin proxy, HTTPS/CSP, login-abuse protection and secret boundaries require review. No public deployment has occurred. n8n/Gmail/Calendar/OAuth are not required for these core local flows.

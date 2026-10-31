# Recommended next React task

Date2026-10-03. **Build a browser-only synthetic Create Job → Job Detail slice using actual backend DTO shapes.** This recommendation authorizes nothing automatically; this audit stops after reporting. No React implementation/install/deploy occurred.

## Outcome and scope

Two screens: a recruiter-facing create-job form and the created job's detail/editor, within an explicitly labeled Demo Recruiter shell. Fields title,department,description,status; form follows title Required/max255 and department max100. A small typed local adapter models existing POST /api/jobs (201,JobResponse,Draft,new synthetic GUID) and GET /api/jobs/{id} (200/404); optional editing should be a later small extension unless needed for the first acceptance criteria. These are contract models, not new backend endpoints.

Proposed frontend location: D:/CVFlow/frontend (not established as existing; confirm scaffold/toolchain first). Use React/TypeScript with the smallest already available setup; no new state/router/UI framework required just for this slice. There is no frontend package.json in the audited non-scratch/non-node_modules sources. Package installation or new tooling requires a separately scoped implementation instruction; do not assume existing runtime/dependencies. No changes to backend,credentials,HBA,workers,n8n or overnight artifacts.

## Acceptance criteria for the future task

1. Clear persistent 'Synthetic demo — no backend or AI/provider calls' label. Demo identity is not a real authenticated recruiter. No embedded token/key/password or simulated trusted JWT.
2. Create form validates required/length bounds,shows field errors,disables duplicate submission while busy; renders successful returned id and Draft detail using a synthetic DTO. Treat description as text.
3. Known-ID detail supports normal404/error/loading states through the mock adapter. No invented GET job collection,job owner,processing status or candidate API. No fake job list claimed as server data.
4. State resets intentionally; no promise of durable database persistence. Use only invented content and example.invalid identities. Backend mode disabled by default and fails closed if requested; no implicit URL/fetch fallback.
5. Verify UI keyboard/form behavior and request/response mapping with offline synthetic component/adapter tests; test no network/provider request occurs and no secret enters output. Report actual executed counts. No database/WSL integration suites.
6. Show 'Analyze JD requires later simulated/integrated step' rather than claim analysis completed. The full slice is designed in [frontend vertical slice](D:/CVFlow/docs/agent/frontend-readiness/frontend_vertical_slice.md); don't expand this first task into all workflows.
7. No deployment or dependency installation hidden in the task. Obtain separately scoped instruction if a missing scaffold prevents compilation.

## What can be implemented immediately

Login/demo persona shell,job create/detail/edit form,requirement table/editor/confirmation UX,per-file upload receipts,ranked results/evidence panels,explicit decision buttons and FAKE interview slot/approval UI **as source components with synthetic adapters**. Their existing contracts are detailed in [API inventory](D:/CVFlow/docs/agent/frontend-readiness/api_inventory.md). They are not all reliable backend-driven transitions today.

## What needs backend work before connected MVP closure

- Approved authorized-job access policy enforced throughout jobs/resumes/screening/review/decisions/interviews; no silent ownership/schema/multi-tenant invention.
- Bounded processing-job/readiness result contracts and correlation for JD and resumes; upload-to-candidate discovery. Exact new route names are future design, not existing APIs.
- Screening run completion/status and rediscovery/history reads; results cannot be treated as completed just because a list exists. Keep independent historical requirement IDs and candidate/resume association.
- Job collection for a real dashboard,decision read/history and interview read/token handoff where actually required by approved UI. They are missing, not permission to add them all immediately.
- Narrow validation/error mapping fixes: optional requirement+rule error,decision numeric parsing,no-op persisted actor/notes response; meaningful confirmation happy-path test and resource-access negative tests.
- Approved same-origin/proxy or CORS arrangement,isolated provider-fake host and tuned upload/queue/login bounds; fresh target authentication/secret/DB checks before any real data-connected use.

## Mock-only and security-blocked categories

Mock now: JD analysis/progress,parsed candidate profiles,screening completion,history/rediscovery absent from APIs,Copilot output,email/calendar and invitation token experience. Label each simulation; never send fake callbacks to normal API.

Blocked publicly: current backend role-only resource access,real CV uploads/candidate PII,shared recruiter credentials/tokens,normal worker-enabled process,live providers/automation and invitation bearer URLs. Historical PostgreSQL trust and overnight B5/ledger/auth gaps remain unresolved; no live connection was tested here. Browser-only mock implementation has **no dependency** on finishing B5/B6/HBA/rotation/ledger first.

## Audit closure and evidence

Five audit files only under D:/CVFlow/docs/agent/frontend-readiness. Mandatory project sources and actual controller/DTO/service/repository/worker/test source were inspected; overnight cross-document audit read. Required overnight_summary.md absent and not recreated. No application tests/build run; historical461/461 not fresh. No application or overnight changes,WSL,DB,n8n,providers,real CVs,migrations,credentials/HBA,installation or deployment.

Fresh document-only verification: exactly five required audit files present; 29 local Markdown targets checked with zero missing links. All eight existing overnight files matched before/after SHA-256 content hashes. Overnight summary still absent. These are filesystem/document checks, not application tests or live readiness verification.

Learning constraints applied: LEARN-001/002/006 distinguish source coverage and misleading test names from runtime proof;004 no dependency installation;008/009 database evidence requires fresh independent contexts. No learning/rule file edited. STOP after audit.

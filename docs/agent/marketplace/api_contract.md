# Marketplace API contract
This is an explicitly approved extension to the original recruiter-only MVP. Runtime is OFF by default (Marketplace:Enabled=false). Schema script is source-only.

## Current source addendum — 2026-10-29

### Parser/input hardening — 2026-10-30

See [Vietnamese execution evidence](cv_parser_hardening_2026-10-30.md). PDF/DOCX extractors now independently enforce the shared5MiB input/container guard, including direct worker reads of older files. They use a bounded private seekable copy and leave caller streams open. DOCX checks decoded entry lengths/aggregate20MiB and ZIP CRC; XML/.rels are preflighted with DTD prohibited, resolver null, character/node/depth budgets before OpenXML DOM creation. CRC is corruption detection, not authenticity or a guarantee against every compressed-payload attack.

Candidate check rejects container/CRC failures with400 and the tested parser/XML format failures with422, generic body and no-store; no evaluator/storage call or fallback score occurs for these rejections. Recruiter upload remains signature/container validation followed by asynchronous parsing; a PDF header alone is not proof of successful parsing. Storage keys are flat adapter-generated names, not paths/alternate data streams/device names; unsafe extension syntax is rejected before normalization. In-process parser fault/CPU/memory/egress isolation, reparse races and public concurrency admission remain open. No new routes or production feature enablement.

Local file save rechecks cancellation after copy and after owned stream disposal before returning its generated key. Cancellation at that pre-persistence boundary does not return success and uses only own-file cleanup. Database commit uncertainty still retains the potentially referenced file for reconciliation; no cross-resource deletion is added.

### Email ownership and recovery — OFF by default, owned synthetic acceptance

See [current Vietnamese execution report](reliability_execution_2026-10-29.md). Account schema/grants are now installed and tested on the explicitly approved owned verification DB only, including real HTTP/JWT/React with fake mail. This is not Development rollout. AccountActions remains OFF by default and requires a fixed trusted HTTPS PublicOrigin and available mail adapter. The default production adapter is unavailable; no real email is sent.

| Method | Exact route | Anonymous request | Successful response |
|---|---|---|---|
| POST | /api/auth/email-verification/request | `{email}` | 202 generic acceptance |
| POST | /api/auth/password-reset/request | `{email}` | 202 generic acceptance |
| POST | /api/auth/email-verification/confirm | `{token}` | 204, no JWT |
| POST | /api/auth/password-reset/confirm | `{token,password}` | 204, no JWT |

Unavailable/disabled returns 503; invalid or consumed confirmation returns generic 400. Shared auth-login IP throttle is 5/minute, body cap 16 KiB, cooperative deadline 10 seconds; no-store/no-referrer. When enabled, persistent combined request limit is 3/hour/account, verification expiry 24h and reset expiry 30min. Password is 12–128 characters and nonblank. Account nonexistence/ineligibility/quota has the same request acceptance body, which does not promise email delivery or constant-time behavior.

Tokens are carried in the fixed-origin `/account` URL fragment, removed from the URL by React and submitted only via explicit POST body confirmation. Query tokens are refused. No GET consumption, automatic retry or login. A timeout does not prove no mutation occurred. New registrations are pending when enabled; separate verification state preserves administrative IsActive and leaves legacy accounts unchanged without calling them verified. Reset consumes the token and changes password/session version in one PostgreSQL transaction; owned synthetic persistence, rollback and commit-acknowledgement fault injection have executed. Test-owned client disconnect after write/before commit was also verified; server/process crash, lost COMMIT packets and Development rollout remain open. Case-colliding legacy identities now fail closed on action issuance, matching login.

Cancellation is checked before account work, after issuance and before mail dispatch, and after synchronous password hashing before store mutation. A digest already committed when cancellation arrives is retained and still counts toward request quota; cancellation is not a delivery acknowledgement or proof of no commit. The check-to-send race remains cooperative: an adapter must honor cancellation itself, and a send already begun may have an unknown outcome. No automatic resend/refund occurs.

ProviderBudget remains OFF by default. When enabled it requires a positive daily request cap and Workers:Enabled=false at Program startup until budget-aware worker backpressure/recovery is accepted. A denied/unconfirmed reservation maps to sanitized503 for self-check/Copilot; it does not produce a fallback score or automatic retry. Earlier sends in a multi-call operation may already have occurred. The DB cap counts reservations by UTC date, not money/tokens; per-actor/IP distributed admission remains separate. Copilot exception responses use fixed generic messages with existing statuses and omit arbitrary exception/source-reference content from application logs.

Provider acquisition cancellation is rechecked after reservation and after scope disposal. A success acknowledged after that deadline does not authorize a provider send; a possibly committed charge remains retained. This is cooperative cancellation, not forced interruption of an unresponsive dependency.

The opening schema-only statement describes the original delivery. See sprint02 and subsequent acceptance reports for historical installations; current running configuration is not inferred here.

- Job creation/update/analysis: JD at most 20,000 UTF-16 units; Job JSON requests at most 256 KiB. Requirement versions support 1–20 criteria, category 1–100 units, criterion 1–2,000, rule value at most 1,000; aggregate category/criterion/rule-value content at most 20,000. Nothing is silently dropped to fit.
- Publication validates that same budget inside the Job-locked transaction before updating visibility/revision. Incompatible legacy versions are retained; publication returns a clear 409 rather than creating an unusable new snapshot. Already-published historical rows are not rewritten. Candidate evaluation checks supported criterion shape before provider work.
- `POST /api/jobs/{id}/analyze` now returns `202 { processingJobId, status: "Accepted" }`. This is acknowledgement, not a claim that the worker is Pending: the supported enqueue path can reuse existing Pending/Processing analysis for that Job. Poll processing metadata for actual state. Parent-row locking is implemented; cross-connection PostgreSQL acceptance remains pending.
- Analyze, screening and Copilot share `recruiter-ai`: five requests/minute per actor, no queue. These policies are process-local, not a durable daily provider-spend limit. Existing login/marketplace/self-check policies remain.
- Each screening run supports at most 100 candidates. The existing explicit candidateIds request is preserved; React additionally offers parsed candidates from the current CV page. No implicit truncation of a whole-Job run; ranks are local to each run. Older oversized queued payloads/criteria are rejected before candidate semantic work.
- Every production bearer token now requires current account metadata and a signed `cvflow_session_version`. Inactive/missing accounts, changed role/version, missing legacy stamps or unverifiable state are denied. Log in again after rollout. The informational score and resource ownership/consent policies are unchanged.
- New `POST /api/auth/logout-all`: Recruiter/Admin/Candidate; no request DTO or caller-selected account; 204 after own-account revocation commit acknowledgement, 401 for unauthenticated/unverifiable identity, 429 for quota. Separate `auth-session` policy is three requests/minute/actor. Failure/timeout is not successful revocation. No-store applies. Runtime account-column privileges and physical stamp behavior still require separately scoped verification.
- Logout-all does not itself provide email verification/recovery. The separate account-action endpoints above have owned synthetic acceptance with fake mail, remain default OFF and are not a production mail rollout. CV retention/deletion policy remains undecided; no destructive implementation is active. See `account_data_lifecycle_design_2026-10-29.md`.

## Original endpoint inventory

| Method | Route | Authorization | Request / response |
|---|---|---|---|
| GET | /api/public/jobs?q=&page=1 | Anonymous | PublicJobPage;20 items/page; max query120 |
| GET | /api/public/jobs/{jobId} | Anonymous | PublicJob snapshot or404 |
| POST | /api/auth/register-candidate | Anonymous | Email,Password12–128 → uniform202; role ALWAYS Candidate; no token issued |
| POST | /api/marketplace/jobs/{jobId}/publish | Recruiter/Admin + creator access | Published Job and latest confirmed requirements → PublicJob; revision increments |
| DELETE | /api/marketplace/jobs/{jobId}/publish | Recruiter/Admin + creator access |204; snapshots retained privately |
| POST | /api/public/jobs/{jobId}/clone | Recruiter/Admin | New owned private Draft ID; unconfirmed copied requirements |
| GET | /api/marketplace/jobs/{jobId}/applications | Recruiter/Admin + creator access | Up to100 submitted Resume IDs/status/time; no self-check results |
| POST | /api/candidate/checks | Candidate | multipart jobId,file,providerConsent → CvCheckView; max file5MiB, request6MiB |
| GET | /api/candidate/checks | Candidate | Up to100 newest own checks; never storage key/hash/other-owner results |
| POST | /api/candidate/checks/{checkId}/apply | Candidate + check ownership | consentToShare:true → ApplicationView |
| GET | /api/candidate/applications | Candidate | Up to100 newest own submissions |

Public DTO contains public Job title/department/JD, publication revision/date, requirement snapshot/version. No recruiter IDs, candidate PII, CV paths, internal reviews or decisions. Existing private Job endpoints retain role and ownership checks.

Recovery contract update (2026-10-30): recruiter Resume upload receipts add `outcomeUnconfirmed` (default false). If no file is accepted and any receipt is uncertain, the controller returns 503 with receipts; partial acceptance remains 202, known rejection remains 400. An uncertain result is not proof that persistence failed: reload the CV list before a manual retry. The client never automatically resends mutations after a lost response, malformed success body or 5xx. Logout-all server-deadline expiry returns 503 and may already have revoked the session; it must not be represented as a definite rollback. See `recovery_rollout_execution_2026-10-30.md` for evidence and limitations.

Check and application are distinct:
- Check: parse privately in memory, bounded validation, existing hard-filter/embedding/scoring engines; persist only in private_cv_checks. No Resume, CandidateScreeningResult or recruiter outbox is created.
- Apply: exact owned check + explicit consent; lock Job, check current visibility/status and revision; create Resume, ProcessResume job and JobApplication in one transaction. Original CV storage key is intentionally shared only at this point. Private result_json is not copied into recruiter tables.
- Unique(user_id,job_id) plus Job-row locking serializes duplicate applications. Repeated submit returns the original application, including after unpublish; it does not replace the CV.
- Publish/unpublish/apply/clone use Job-row locks; ordinary Job status updates also take row locks through PostgreSQL UPDATE. Historical publication snapshots stay stable until republish; closed/archived Job is immediately excluded from public lookup.
- Foreign check ID gives404. Foreign recruiter Job follows existing generic404. Missing provider/application consent gives400. Stale revision or closed posting gives409.

Rate policy:30 requests/minute per actor/IP on extension; self-check3/minute. No proxy header is trusted as client identity by this change. Provider unavailable returns sanitized502/503; self-check deadline60s (cooperative cancellation; existing synchronous parsers cannot be forcibly interrupted). Scanned-image-only PDFs yield no text and are rejected; no OCR installation.

Tables: job_publications, private_cv_checks, job_applications; Candidate added to users role check. Existing canonical DDL and all original rows left untouched during implementation. No running DB, HBA, role, credential or provider call. Feature requires migration/grants review and real PostgreSQL concurrency tests before enablement.

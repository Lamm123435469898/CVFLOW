# CVFlow — re-audit against the two-role product goal
Date: 2026-10-28 (Asia/Bangkok). Mode: source/document audit + one controlled synthetic browser reproduction. No feature implementation.

## 1. Product target and verdict
User goal: recruiter creates JD, receives/views CV and gets automated AI suitability analysis; ordinary user browses published JD and privately checks CV suitability. Existing principle remains AI assists, Recruiter decides. Automatic extraction, scoring and progress may run automatically; Shortlist/Reject/hiring remains a human action. Viewing public JD does not grant access to CVs or private results.

**Current stage: functional local prototype + backend source/offline acceptance, NOT an integrated live MVP.**
- Prior implementation:196 selected .NET tests,5 frontend contract tests,1 synthetic browser scenario and builds passed. These are evidence from the preceding implementation, NOT rerun by this audit.
- Actual PostgreSQL/real-provider frontend-to-backend round trips have no acceptance evidence in the repository.
- schema_001.sql was supplied but recorded NOT APPLIED; current physical schema/configuration is UNKNOWN because this audit did not inspect a running DB or private configuration.
- Default frontend mode is Demo; the fixture contains fixed illustrative scores. The browser tab is not proof of AI inference or database persistence.
- Missing critical recruiter capabilities: protected original-CV viewing, own Job listing, discoverable run/progress UI; recruiter upload exists in API but is absent from the new frontend adapter/UI.
- No defensible overall project-complete percentage. Existing score0–100 is not a project completion metric.

## 2. Role and data boundaries
| Actor | Intended MVP | Current source |
|---|---|---|
| Guest | Browse published JD | Public projection API and Demo UI; DB-backed execution unaccepted |
| Candidate | Register/login, privately check CV, inspect evidence/history | Source + offline tests; no real registration/check round trip |
| Candidate | Optionally apply with separate sharing consent | Source transaction/uniqueness policy; PostgreSQL race and actual submission unaccepted |
| Recruiter | Create/edit JD, review/confirm AI requirements, explicitly publish | Existing APIs/new UI; pending live acceptance |
| Recruiter | Upload/read CV for owned Job | Upload API exists; frontend upload and protected original-file read missing |
| Recruiter | AI results/ranking/evidence and human decisions | Existing pipeline/review APIs; UI incomplete and known queue fencing gaps |
| Admin | Trusted account provisioning/oversight | Role exists; no complete recruiter-provisioning UI/workflow inspected |

No public CV directory or recruiter access to another recruiter's protected data is proposed. Private self-check does not share the result with recruiters. The new Candidate role does not confer Recruiter access.

## 3. Feature readiness
SOURCE = implementation present; DEMO = synthetic UI path; OFFLINE = recorded mocks/InMemory/local tests; LIVE = real integration accepted.

| Feature | State | Exact remaining gap |
|---|---|---|
| Login/JWT/recruiter ownership | SOURCE + OFFLINE | Real Candidate authentication/negative role HTTP tests; provisioning path; case normalization |
| Recruiter dashboard | PARTIAL | No GET private-job collection; manual Job ID/Run ID input |
| JD editing/analysis/confirmation/publication | SOURCE + DEMO + OFFLINE | Progress/status API/UI and actual persisted snapshot/version races |
| Public JD search/detail | SOURCE + DEMO + OFFLINE | Migration/private connection + live public DTO check |
| Recruiter CV upload | Backend SOURCE; UI missing | Shared validation, Closed guard, upload UI, processing status |
| Recruiter original CV view | NOT IMPLEMENTED at HTTP/UI boundary | Protected metadata/content endpoints, access checks and preview/download UI |
| Candidate private CV checking | SOURCE + DEMO + OFFLINE | Provider latency/quality/cost acceptance, original file persistence/retention |
| Candidate suitability score | Formula SOURCE | Semantic interpretation/calibration; demo fixed76 is not real analysis |
| Application consent/submission | SOURCE + OFFLINE | PostgreSQL uniqueness/locks/atomicity tests; first-CV-only UX explicit |
| Recruiter screening/review | SOURCE + PARTIAL UI | Recovery/write fencing; job/run discovery, readable DTOs/evidence |
| Private CV data lifecycle | PARTIAL | Retention, deletion, withdrawal policy and orphan reconciliation |
| n8n/Gmail/Calendar | Separate BLOCKED/FAKE path | Durable dedupe/live-provider acceptance; outside this core milestone |

## 4. Evidence-backed findings
Priority P1 = blocks credible/safe integrated MVP; P2 = functional/quality hardening. Runtime exploitation is not asserted where only source is reviewed.

### F01 — P1: Demo data remains under Live label after API error (fresh reproduction)
frontend/src/main.jsx:10 defaults mode=demo; lines23–25 show list state and switchMode resets but not jobs/list pagination. When api.list fails, previous dataset is retained.
Controlled browser reproduction: initial3 demo cards → click Chuyển Live → intercept all /api requests with synthetic503 → liveLabel1 and cardsRemainingInLive3. Real backend API requests0; isolated browser closed normally.
This contradicts trustworthy Demo/Live separation. No claim of real candidate data leakage; this is synthetic-data contamination/misrepresentation.
Need clear dataset/request generation and scope state on transition/failure; regression must prove Live cannot render Demo rows.

### F02 — P1: Recruiter cannot view original CV through supported HTTP/UI flow
src/CVFlow.Api/Controllers/ResumesController.cs:24 has POST upload only. Controller route inventory contains no protected CV content/download action. IFileStorage.OpenReadAsync is not an HTTP endpoint.
MarketplaceStore.cs:114–118 returns only application ID, ResumeId, parsing status and consent timestamp. frontend/src/main.jsx:87 shows IDs/status, not file/profile preview.
User's core requirement 'xem CV' is incomplete even if listing applications works. Existing screening evidence is not a substitute for opening original CV.
Proposed routes belong to future task contracts, not existing APIs.

### F03 — P1: Live acceptance/migration missing
docs/agent/marketplace/schema_001.sql:1–3 source-only; implementation_result.md records no schema execution. MarketplaceOptions defaults false; Program.cs:23–24/148 denies disabled extension.
Existing M19 section in cumulative report ends STATUS B. This audit did not verify current runtime; do not assume old state still active or fix by rerunning provisioning.

### F04 — P1: Stale recovery can reset a fresh claim
AIProcessingJobRepository.cs:101 onward snapshots stale IDs using ClaimedAt, then promoted/dead updates check ID/status/retry without rechecking observed claim token/age. Another actor may recover/reclaim between these operations.
Confirmed missing generation/age predicate; hazardous interleaving requires independent PostgreSQL actors to reproduce. Dependent entity reset has a similar inter-statement window; must be audited as part of the fix.

### F05 — P1: Screening commits business writes before final ownership check
ScreeningProcessingWorker.cs:175–187 saves each result, updates ranks and then calls ownership-verified finalize. CandidateScreeningResultPersistence.cs:23 onward commits per-result writes without claim context. Finalization fence does not protect preceding commits.
Violates intended INV-05/INV-10 stale-worker/transaction consistency. Existing finalization tests alone do not prove prior business writes are fenced.

### F06 — P1: Recruiter upload bypasses new Marketplace guards
UploadResumeService.cs:46–54 authorizes Job and checks existence but not Closed status. New CvUploadGuard applies only to MarketplaceService.CheckAsync, not existing recruiter upload. Old path still accepts by extension and may leave a completed file when cancellation bypasses compensation.
LocalFileStorage partial-copy cleanup was improved; this does NOT resolve service-layer post-save cancellation/uncertain DB commit handling.
PRD BR-18 and file-validation NFR still apply to both paths.

### F07 — P1 product-quality: 'CV đáp ứng bao nhiêu %' is not established by current score
CandidateScoringEngine.cs:18–22 clamps cosine similarity into0–1 and multiplies100. Lines30–32 return null on hard-filter Fail; line67 averages evidence scores equally.
PrivateCvEvaluator.cs:35–53 uses best similarity per requirement; HardFilterEngine supports required_skill/equals_normalized; missing rule =>Unknown. Frontend requirements editor has no structured rule-entry control, only a hard flag.
Therefore current0–100 is a semantic fit score, not verified fraction of requirements satisfied or hiring probability. Do not invent thresholds/weights to make UI claims pass. Recommend keep 'Điểm phù hợp /100', separate must-have Pass/Fail/Unknown and validated coverage counts. Any new percentage/weight model requires product contract + labelled validation set.
Max self-check can invoke1 profile request +16 chunk embeddings +20 requirement embeddings, sequentially, inside60s cooperative budget; viable latency is unverified.

### F08 — P2: Registration/login email handling disagrees
MarketplaceService.cs:51–58 trims/lowercases registration. AuthService.cs:32 forwards email unchanged; UserPersistence.cs:20–22 compares exact equality. Uppercase/spaced login input can fail for the normalized new account despite matching email intent.
Need defined normalization and duplicate/collision policy preserving existing identities, not blind bulk updates.

### F09 — P2: Frontend/live contract and workflow gaps
- frontend/src/main.jsx:83/87 explicitly requires manual Job/Run IDs.
- frontend/src/api.js has no recruiter multipart upload method and no CV content method.
- ScreeningResultListItemDto.HardRequirementResult is an enum; Program has no general string-enum converter; UI renders the value directly. Demo uses strings, masking a likely numeric-display mismatch. Confirm via HTTP contract test before changing a global serializer.
- Result detail renders raw JSON rather than a usable evidence/profile screen.
- No global fake fallback is implemented, but F01 still leaks stale synthetic rows into Live state.
- Applicant action always says submitted; repeated application keeps the original CV per store policy. UI must explain first-submission-only behavior.

### F10 — P1 before public: Private file lifecycle and abuse controls incomplete
MarketplaceService.cs:78–89 persists file then check; source correctly avoids blind delete on uncertain DB outcome, but orphan reconciliation is not implemented.
History has100-item cap; no retention/delete/withdrawal endpoints. Parser cancellation does not forcibly interrupt synchronous parsing. Rate limits are per-process, not proof of multi-instance quotas/provider budget.
Existing provider exception body can reach logs/job.ErrorMessage (GeminiAIService/AIProcessingWorker/ResumeProcessingWorker). New API error sanitization does not sanitize old worker storage/logging.

### F11 — P2: Existing tests stop short of real integration
Browser fixture aborts all /api requests and asserts apiCalls0; it tests a synthetic UI flow, not live E2E. MarketplaceDataTests use InMemory for visibility/paging and role metadata. Transaction locks, constraint name/privileges, actual PostgreSQL failure behaviour and provider quality remain unverified.
Existing196 tests remain useful, but cannot substantiate a live product completion claim.

### F12 — Historical security blocker: broader PostgreSQL trust was not remediated globally
M18 preserved broad local/TCP trust rules for other role/database pairs while hardening only cvflow_dev/cvflow_dev_app. That does not establish protection against local impersonation of a more privileged role. Current HBA was NOT inspected in this audit, so classify this as historical unresolved exposure, not a fresh runtime vulnerability claim. Before public/pilot, separately review administrator authentication/transport exposure with exact authorization; do not remove unrelated rules or rotate credentials as part of UI work.

## 5. What 'AI automation' means for this MVP
- Automatic: parse CV, extract JD requirements for recruiter review, compute comparable scores/evidence, update processing status after a trigger.
- Human-controlled: confirmed recruitment criteria, publish decision, sharing consent, Shortlist/OnHold/Reject, interview approval.
- Not required for first integrated MVP: automatic Gmail/Calendar, autonomous rejection, AI interview bot, arbitrary public access to private CVs.

## 6. Acceptance stages
A. Current: UI demo + offline-tested source.
B. Integrated local MVP: two recruiter identities/two Candidate identities, actual HTTP/JWT/DB, controlled fake provider; no manual ID dependence, original CV view works, deterministic scored evidence, cross-user negative tests and restart/durability acceptance.
C. Provider-accepted MVP: separately approved synthetic-only live AI samples, quality/latency/cost checks, same privacy/score contracts.
D. Public-ready: retention/storage/parser/logging/account security and deployment checks accepted.
StageB/C/D are not achieved solely by enabling a flag or applying SQL.

## 7. Scope of this audit
Read source/docs/rules, map actual controller/service/store/UI paths, inspect prior evidence, execute one fresh browser reproduction with synthetic503 at the already running local frontend. No build/full suite rerun, source edits, package install, configuration/credential changes, DB/SQL/WSL/provider operation, service restart or deployment. New reports only.
LEARN-001/002/006: no stale PASS promotion; source vs runtime separated. Learning registry untouched.


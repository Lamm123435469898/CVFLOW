# Minimal recruiter vertical slice

Target: Create Job → Analyze JD → Review/Confirm Requirements → Upload CV → Screening → Recruiter Review. This is a design, not an executed end-to-end flow. Date2026-10-03. Contracts from [API inventory](D:/CVFlow/docs/agent/frontend-readiness/api_inventory.md); no new backend API assumed.

| Step / proposed React screen | Actual API interaction | State/evidence the UI retains | Explicit gap / safe demo substitute |
|---|---|---|---|
| 0 Recruiter shell | POST /api/auth/login when later approved; bearer JWT for protected APIs | userId,role,expiry; local logout clears token | Browser demo uses labeled Demo Recruiter persona, no real login or fabricated trusted JWT |
| 1 Create job/detail | POST /api/jobs then GET /api/jobs/{id}; optional PUT update | Returned id,title,department,description,status Draft | No GET collection. Navigate using create response/current-session ID; don't pretend job history/list is loaded |
| 2 Analyze JD | POST /api/jobs/{id}/analyze, no body | processingJobId and Pending202 | UNAVAILABLE: processing status/error/completion correlation. Demo fixture advances explicitly labeled simulated state; live requirements polling cannot prove this analysis completed |
| 3 Review requirements | GET /api/jobs/{id}/requirements; PUT same route with baseVersion/full array; POST /requirements/confirm | version,isConfirmed,requirement IDs; returned new version; human confirmation | Version0/empty not failure status; handle409 by reload, don't silently overwrite. No historical requirement route. Fixture provides analyzed requirements; render all AI text as escaped text |
| 4 CV upload receipt | POST /api/jobs/{id}/resumes with FormData repeated files | Per-file accepted,resumeId,processingJobId,parsingStatus,error | UNAVAILABLE: parse progress/result,candidateId/profile read. Accepted isn't Parsed. Public demo selects packaged synthetic fixture; no arbitrary real CV upload/storage |
| 5 Screening request | POST /api/jobs/{id}/screening-runs with candidateIds:null | runId,status from202; confirmed requirements version already known | Server selects Parsed resumes automatically; no candidate-list endpoint needed for all-eligible flow. UNAVAILABLE: known parse readiness/run completion.400 no eligible is not a progress API |
| 6 Ranked results/detail | GET /api/screening-runs/{runId}/results then /results/{candidateId} | runId,jobId,version,candidateId,nullable rank/score,hard result,evidence | UNAVAILABLE: definitive Completed flag. Empty/partial results not completion. Fixtures explicitly model completed run; never present partial live rows as complete |
| 7 Recruiter decision | POST /api/jobs/{jobId}/candidates/{candidateId}/decision with exact string and optional notes | Decision response/current UI action | Explicit click+confirmation only; server409 until completed screening. No decision read/history on reload; response actor/notes not reliable persisted no-op history |

## Transition boundaries

```mermaid
flowchart LR
  J[Create Job:201] --> A[Analyze:202 queued]
  A -. Missing status/correlation .-> Q[Requirements read/review]
  Q --> C[Human confirms version]
  C --> U[Upload:202 accepted]
  U -. Missing parse readiness/profile .-> S[Start screening:202]
  S -. Missing run completion .-> R[Results and evidence]
  R --> D[Human decision; server requires completed screening]
```

Dotted transitions cannot currently be implemented as reliable backend-driven progress gates. Do not invent GET /processing-jobs, GET /resumes/status or GET /screening-runs/{id}. Real IDs obtained earlier may be retained for current navigation; absence of rediscovery APIs is an explicit limitation.

## UI behavior and data integrity

- Distinguish idle/submitting/queued/simulated-complete/failure/unavailable; always label simulation. Never infer success from202,nonempty results or elapsed timeout.
- Show Pass/Fail/Unknown distinctly: wire hard-filter enum0/1/2. Failed hard requirement cannot be compensated by similarity; no score/rank =>unscored, not zero. Null evidence means absent, not fabricated support.
- Requirement editor uses supported required_skill/equals_normalized rule only, optional rule disallowed. Save is a full set/new version; confirmation separate. Current-version IDs need not match earlier screening details, which reference historical version.
- On409 preserve user edits,reload server state and ask for a fresh explicit action. Do not automatically rerun analyze/screening/decisions; requests are not all protected by general idempotency keys.
- Display names/email only synthetic example.invalid fixtures. Evidence/sourceReference treated as text, no arbitrary HTML or automatic network link fetch. No CV download feature from resumeId because none exists.
- Results/decisions are job-specific. Persist no recruiter decisions via automatic AI callbacks. Copilot is optional, read-only assistance and excluded from this smallest slice.

## Minimal integration scope

Begin with **browser-only mock mode using actual DTO shapes**, not a normal API process: Program.cs starts JD/resume/screening workers and Infrastructure binds Gemini implementations. Disabling n8n alone doesn't disable AI workers. Future isolated backend mode needs explicit host/provider substitution and approved synthetic DB setup/testing. No such host is verified here.

Keep interview automation outside this vertical slice. A later mock-only interview UI can reuse synthetic Shortlist outcome but must show no email/calendar action. It must not enable dispatcher to obtain a public token.

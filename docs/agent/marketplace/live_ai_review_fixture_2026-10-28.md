# Synthetic browser review fixture — local AI acceptance preparation

## Evidence and scope

Operator receipt 2026-10-28T16:52:20.7012158+00:00 reported ADAPTER_SMOKE_PASS, four attempts, final HTTP200, gemini-3.5-flash-lite + gemini-embedding-2. This is supplied operator evidence, not a fresh agent call or browser/application persistence acceptance. qualityReviewed=false, databaseUsed=false, persisted=false.

User authorized continuation into a separate synthetic review flow. Implemented a loopback-only browser fixture at http://127.0.0.1:5088, not a change to the main frontend5173/API5067. Existing production queues, Development workers, self-check enablement and data are untouched. Main application integration with persisted JD/publication/upload/auth remains pending; this fixture deliberately cannot establish those transitions or recruiter/candidate identity. It is not a replacement application or release architecture.

## Implemented behavior

Ready -> Create fixed fictional JD in RAM -> Draft -> one actual adapter JD generation -> Review -> explicit operator soft-criterion confirmation -> Confirmed -> fixed synthetic CV -> existing PrivateCvEvaluator/ResumeTextChunker/HardFilterEngine/CandidateScoringEngine -> Complete. One requirement/one chunk preconditions; single in-memory session; no file upload/parser, publication, application, JWT accounts or database. Extracted criterion is reviewed before use; operator explicitly selects soft treatment, no automatic hiring decision. Display score and actual selected CV chunk evidence using textContent, not HTML. Score is cosine-fit /100, not percent requirements met or hiring probability. Provider shape or any processing error becomes terminal Failed, no retry.

Generation model fixed3.5-flash-lite; embedding remains2/768. Same BudgetHandler enforces exact host/path/HTTPS/sequence and maxfour sends including failures; output2048 and thinkingLevel low. No arbitrary model/input/URL. Reload cannot reset the server session budget. Repeated actions are serialized and rejected by stage. Restart is a new separately opted-in budget; no durable/global cost limit. Two-phase provider latency uses cooperative120s per action and45s HttpClient timeout, existing response byte/deadline caps. No hard process containment or guaranteed cancellation/disposal deadline.

## Local security boundary

Bind IPv4 loopback5088 only; exact Host127.0.0.1:5088; reject query/cross-site fetch metadata. POST requires same Origin and per-process random capability from same-origin GET/session, no request bodies/transfer encoding. No CORS, no-store, CSP self-only script/style/connect, frame-ancestors none, nosniff/no-referrer. These are browser-origin defenses, not account authentication or protection from malicious local same-user processes. Session capability is not printed/logged. Framework log providers disabled; no raw exception/provider body/key/vector logs. Browser intentionally receives synthetic criterion/score/evidence; never key. App builder configuration sources cleared; Infrastructure DB registration is never invoked.

PowerShell7 launcher adds Web/WebOffline modes. Live/Web pass only key/model and minimum runtime environment into dotnet child, disable diagnostics, no key arguments or disk storage. Key remains plaintext memory/environment and may be observable to privileged local tooling. Existing smoke Live/Offline modes retained. WebOffline never receives the user's real key. Server has no remote shutdown or recovery action. Operator Ctrl+C ends owned process and its volatile state.

## Files

- Modified tools/CVFlow.GeminiSmoke/Program.cs: web entry modes, four added state-machine tests.
- New tools/CVFlow.GeminiSmoke/SmokeWeb.cs: isolated loopback UI, shared serialized session and actual evaluator.
- Modified scratch/run-gemini-smoke.ps1: Web/WebOffline modes only; original secret handoff preserved.
- New frontend/tests/gemini-acceptance.mjs: refuses live fixture before POST; HTTP/browser negatives and complete fake flow.
- Generated frontend/artifacts/gemini-offline-acceptance.png: synthetic browser/mobile evidence only.
- This report. Build outputs remain under the standalone tools project's bin/obj.

No main frontend/application source, credentials/configuration, database, HBA, role, relay, canonical docs, historical B2–B5 artifacts or package dependencies modified.

## Executed verification

- No-restore build: success, zero warnings/errors, final build after visual wrapping fix.
- Offline adapter/state suite: **11 PASS / 0 FAIL**, including prior seven transport tests and real evaluator scoring/evidence (fake vectors yield100), explicit-review requirement, no repeat-spend, terminal503 behavior.
- HTTP/Edge browser suite against WebOffline only: **10 PASS / 0 FAIL**: fresh fake session; missing capability; foreign origin; query; Host; cache/CSP; staged browser review; actual evaluator score/evidence withfour fake calls; reload no reset/no JS errors; mobile no document horizontal overflow.
- PowerShell script syntax: zero parse errors.
- Mobile screenshot visually reviewed. Long categorical status initially extended within card; added overflow-wrap:anywhere and rebuilt/re-ran11 offline checks. HTTP/browser10 were executed before this CSS-only fix; not claimed rerun afterward.
- Fake server stopped through owned execution session Ctrl+C; bounded OS listener query showed no remaining Listen record5088.
- First HTTP test attempt had four checks pass then a Host assertion fail: Node fetch did not send the overridden Host as intended. Corrected test to node:http.request with explicit Host; actual403 then verified. No security check removed or weakened. Counts above refer to final completed run, not summed attempts.

No live calls by agent, API restart, database/SQL/WSL operation, test database reset, workers, n8n/OAuth/Gmail/Calendar or deployment. Actual new browser workflow with Gemini remains UNVERIFIED until operator execution.

## Exact operator steps

Use the parent PowerShell session already holding key; do not paste key into commands/chat. Set model first:

```powershell
$env:Gemini__Model = 'gemini-3.5-flash-lite'
& 'C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe' -NoProfile -File 'D:\CVFlow\scratch\run-gemini-smoke.ps1' -Mode Web -ApproveFourRequests
```

Leave terminal open. Browse http://127.0.0.1:5088 (exact address). Click Create draft -> Analyze -> read criterion -> Confirm -> Check. Up tofour additional provider sends, possible billing. Starting server/GET/create/confirm do not themselves call Gemini. Do not rerun/restart automatically on failure. Send only categorical receipt from terminal/result panel, not key. Once finished, Ctrl+C in terminal stops isolated fixture. Main5173 workflow unchanged. No real CV upload supported by this fixture.

## Remaining work

Inspect real criterion, actual CV evidence and score for plausibility; output quality is not calibrated by fake100. Then separately implement bounded main-application persisted synthetic workflow on a verified isolated target, preserving recruiter ownership/JWT and Candidate privacy. Do not enable general workers to process Development backlog. Public auth containment, account/data lifecycle, parser isolation and deployment gates remain unresolved. No n8n or Google OAuth needed for this slice.

AGENT LEARNINGS APPLIED: LEARN-001 separates build/offline/operator receipts/live quality; LEARN-002 exercises stage/budget/origin negatives; LEARN-006 actual scoring/evidence assertions rather than synthetic pass counts alone. New learning candidate: Node fetch Host overriding did not substantiate the intended negative request; use a client whose transmitted header is controllable. No change to AGENT_LEARNINGS.md.

Verdict: **ISOLATED REVIEW FIXTURE BUILT / OFFLINE VERIFIED; LIVE BROWSER REVIEW AND MAIN-APPLICATION INTEGRATION UNVERIFIED**.

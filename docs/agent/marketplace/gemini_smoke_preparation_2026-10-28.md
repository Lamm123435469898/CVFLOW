# Controlled Gemini adapter smoke — prepared, live NOT EXECUTED

## Current contract: explicit Flash-Lite selection after repeated503

User supplied 3.8 receipt at 2026-10-28T16:48:44.2638521+00:00: one attempted request, HTTP503, no database/persistence; then reported repeated503 without another receipt. Exact second attempt metadata/count not independently verified. HTTP503 alone does not establish invalid key, global provider outage, or that switching models will succeed.

User approved switching this bounded runner to `gemini-3.5-flash-lite`. Current Program.cs constant and PowerShell guard now require that exact ID. No automatic fallback, retry or production API change. Keep thinkingLevel=low, output2048, embedding2/768, four attempts maximum. Authoritative model and thinking references inspected: https://ai.google.dev/gemini-api/docs/models/gemini-3.5-flash-lite and https://ai.google.dev/gemini-api/docs/thinking . Low is supported; live access/quality remain unverified.

Fresh build --no-restore: success, 0 warnings/errors. Fresh offline test: **7 PASS / 0 FAIL**. No agent live request, credential access or database operation. LEARN-001/002 applied as below. This section supersedes all earlier model selections, retained as history. No additional learning candidate from this revision.

Operator: set `$env:Gemini__Model = 'gemini-3.5-flash-lite'` first in the key-holding session. Then run the existing launcher through the already established PowerShell7 executable with `-Mode Live -ApproveFourRequests`. This explicitly opts into up to four additional requests; previous failed attempts are separate and not erased. Stop on another failure rather than retrying or rotating through models. Agent has not executed Live.

## Follow-up: operator attempt and model correction

Operator supplied a live receipt at 2026-10-28T16:44:32.6172799+00:00: PROVIDER_OR_VALIDATION_FAILURE, requestsAttempted=1, lastHttpStatus=404, generation gemini-2.5-flash. No embedding request reached; no database/persistence. This is operator-reported evidence, not an agent-executed request. It does not prove credential correctness or exact error cause.

Current Google documentation explicitly limits 2.5 access to prior active users and recommends 3.5 Flash-Lite or 3.8 Flash for new projects: https://ai.google.dev/gemini-api/docs/deprecations . The initial selection missed this restriction. A historical quota-table entry does not establish model availability. Current model contract: https://ai.google.dev/gemini-api/docs/models/gemini-3.8-flash .

Corrected ONLY smoke Program.cs and its launcher to require gemini-3.8-flash; thinkingLevel=low replaces the incompatible 2.5 thinkingBudget=0. No silent fallback. Embedding remains unchanged. This section supersedes the 2.5 contract below, preserved as historical preparation. Offline fake transport now asserts both token cap and low-thinking payload and absence of thinkingBudget. Fresh no-restore build: 0 warnings/errors. Fresh offline run: 7 PASS, 0 FAIL. No agent live calls or secret inspection. Corrected runner live compatibility remains unverified.

Operator must set `$env:Gemini__Model = 'gemini-3.8-flash'` in the key-holding parent session and explicitly invoke the launcher with PowerShell 7, not Windows PowerShell 5.1. A new opt-in permits up to four additional attempted requests; the earlier failed attempt remains counted separately. Do not assume failed requests are free. No production configuration/workers changed.

New learning candidate: model selection must check current new-project access restrictions as well as model-ID/structured-output documentation; an actual first attempt failed404 after that check was omitted. AGENT_LEARNINGS.md not modified.

## Scope and files

- `tools/CVFlow.GeminiSmoke/CVFlow.GeminiSmoke.csproj`
- `tools/CVFlow.GeminiSmoke/Program.cs`
- `scratch/run-gemini-smoke.ps1`
- This report.

No production source, configuration, database, queue or workers changed. Standalone net8 console links the three current Gemini adapter/response-reader source files and references existing local Application/Domain build outputs. No new NuGet package or installation. Those two referenced binaries must remain compatible; rebuilding the application later requires rebuilding this smoke tool. This is a local operator tool, not an untrusted-user security boundary.

## Contract

Live requires explicit `--live --budget-approved`, nonempty process Gemini__ApiKey and exact Gemini__Model=gemini-2.5-flash. No config files/User Secrets or database configuration loaded. PowerShell 7 launcher clears inherited child environment, passes only minimal runtime settings and those two Gemini settings in Live. Offline never passes the real key. Key remains plaintext in parent/child memory/environment; this is not encrypted storage or zero exposure. Do not use with transcript/debugger/profiler instrumentation that captures secrets. No raw provider response, vectors, extracted text, exception messages or headers printed or persisted by this tool.

Fixed sequence: one synthetic JD generation, one synthetic profile generation, one synthetic CV embedding, one fixed fictional criterion embedding. JD must yield exactly one requirement, profile must retain example.invalid address and nonempty skills; otherwise stop early. No arbitrary CV/JD input. Operator preselects the fixed criterion; generated text cannot authorize actions. This does not establish human-reviewed extraction quality or private-check business/evidence/persistence acceptance.

Handler permits only POST HTTPS port443 to exact Google host and exact sequenced model paths; no query/userinfo/fragment. Redirect/cookies/proxy disabled. Four maximum attempted sends, including uncertain/failed sends; no retries or model fallback. Generation maxOutputTokens=2048, thinkingBudget=0; these smoke-specific overrides do not modify production adapters. Embeddings remain gemini-embedding-2/768. Request cap and output-token cap are not a guaranteed currency budget. Operator must check project quota/billing before opting in. Google may bill accepted requests even when the client times out or schema validation fails.

120-second cooperative overall cancellation, 45-second per-client timeout, existing bounded response reader. This is not OS process containment or proof of absolute return deadline under all disposal/platform failures. Do not automatically restart a timed-out run. Live output is a categorical JSON receipt with attempt count, last HTTP status (possibly a previous completed request if latest outcome is uncertain), model IDs and UTC time. ADAPTER_SMOKE_PASS means only four calls and adapter/shape validations succeeded; qualityReviewed=false and persisted=false remain explicit.

## Actual verification

Executed local-only restore using an existing SDK and newly created empty local feed directory `.tmp/gemini-empty-feed`; no package dependencies in project. Build `--no-restore`: **success, 0 warnings, 0 errors**.

Executed `./scratch/run-gemini-smoke.ps1 -Mode Offline`: **7 PASS / 0 FAIL**. Actual linked adapters ran against an in-process synthetic HTTP handler, no sockets:

1. Four-call success, 768 vectors, generation output cap; fifth send refused before fake transport.
2. Foreign host refused before fake transport.
3. Plain HTTP refused before fake transport.
4. Query-bearing URL refused before fake transport.
5. Wrong model refused before fake transport.
6. Embedding out of order refused before fake transport.
7. HTTP429 produces exactly one transport attempt, no retry.

No live Gemini call, key inspection, database connection, API restart, worker activation, n8n/OAuth/Gmail/Calendar or deployment. No historical test count claimed as fresh. No quality/calibration/cost benchmark. No monetary budget inferred from quota table. Auth containment and public-release gates remain as described in live_ai_readiness_2026-10-28.md.

## Operator invocation (same PowerShell 7 session holding key/model)

```powershell
cd D:\CVFlow
.\scratch\run-gemini-smoke.ps1 -Mode Live -ApproveFourRequests
```

Only execute if the project billing/quota permits this bounded experiment. This starts one local dotnet console, not the API or a hosted worker. Do not rerun automatically after failure. Share only the final categorical JSON/error, never key/config dumps. If finished with the key, remove the session variable:

```powershell
Remove-Item Env:Gemini__ApiKey -ErrorAction SilentlyContinue
```

Removing it does not prove copies in memory/history/clipboard elsewhere were erased. No receipt written automatically; this report is preparation evidence, not live acceptance.

## Agent learnings applied

- LEARN-001: build/offline results separated from unexecuted provider and application acceptance.
- LEARN-002: endpoint/budget negatives exercised against actual linked adapters and counting fake transport.

New learning candidates: none. Verdict: **READY FOR OPERATOR-INITIATED BOUNDED ADAPTER SMOKE; REAL AI UNVERIFIED**.

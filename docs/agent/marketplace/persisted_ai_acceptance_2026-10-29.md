# Main React + persisted synthetic AI acceptance

Date: 2026-10-29 Asia/Bangkok. This is a separate local acceptance host, not public release or general Development activation.

## Evidence recovered

Operator supplied the earlier RAM-only browser result at 2026-10-28T17:01:11.9325069+00:00 (2026-10-29 00:01 local): Complete, four requests, lastHTTP200, gemini-3.5-flash-lite/embedding2, score76.43, synthetic CV evidence, qualityReviewed=false/databaseUsed=false/persisted=false. This remains supplied operator evidence; it does not establish persisted application acceptance.

## What changed

New `tools/CVFlow.PersistedAiAcceptance/CVFlow.PersistedAiAcceptance.csproj` and `Program.cs` host actual API controllers and the existing built main React frontend together on **127.0.0.1:5090**. They use actual infrastructure, JWT/auth, creator authorization, Job/requirements/publication APIs, DOCX parser, PrivateCvEvaluator, PostgreSQL persistence, storage and apply-consent APIs. This is the existing React product UI, not the small custom5088 page. Existing5173/5067 configuration is unchanged. No main frontend source changes, API business-rule changes or schema changes.

New `scratch/start-persisted-ai-acceptance.ps1` launches Fake or explicit Live mode through PowerShell7. Internally uses the established private Development credential source (explicit process ConnectionStrings__DefaultConnection first, otherwise existing User Secrets); validates its source tuple and changes only child-process database to the exact disposable target. No credentials printed, embedded, persisted or passed in arguments. Child environment cleared, only required runtime/temp settings and target connection passed; Live additionally gets the session Gemini key/model. No new real password/role/HBA/config changes. This is plaintext environment/memory handoff, not zero exposure.

`tools/CVFlow.GeminiSmoke/Program.cs` makes BudgetHandler/FakeHandler public for tool reuse; no budget/transport semantics changed. New `frontend/tests/persisted-ai-acceptance.mjs` refuses any non-FAKE host before automatic mutations. Existing binaries/API package dependencies referenced locally, no new PackageReference or installation. Build outputs are standard bin/obj, existing empty local feed used for restore. Tool references existing built application assemblies: after later production rebuilds, rebuild/reverify this tool; no claim source-linked end-to-end after arbitrary future edits.

## Target gate and persisted scope

Only **127.0.0.1:55432 / cvflow_verify_mp_cae2e0a47aa84e918782a13037d73883 / cvflow_dev_app**, PG16, ownerpostgres, comment `cvflow-verify-session:cae2e0a47aa84e918782a13037d73883`. Launcher verifies the existing schema-ready receipt; host verifies server/database/role/comment before inserting anything. No fallback5432, database creation, migrations or resets. Development and historicalcvflow_test not selected. No service/WSL/relay startup/repair.

Each process inserts four new fixture actors under a random session suffix (owner/other Recruiter, Candidate/CandidateB). Shared publicly documented password is **synthetic-only-fixture-password-2026**, only for these disposable example.invalid fixture accounts. Real account credentials are not reused. Existing auth service issues short-lived real JWTs and checks actual DB user status. JWT signing key fresh process-only. Local static fixture credentials are not secure production account provisioning.

Owner creates at most one Job through real main UI/API, with exact fixed synthetic JD. Creates an additional owned synthetic unrelated Job/earlier Pending queue sentinel to test routing. Public discovery/detail limited to the session publication; other fixture sessions' listings are not surfaced. No row reset/deletion. Test-created actors, Jobs, queues, checks, applications and per-session files are retained for review. Do not run broad historical test resets concurrently; target guard is not protection against another independently authorized reset tool or administrator.

## Provider / queue boundary

No hosted services. Only one explicit nonpublic JD-worker iteration is invoked after successful Analyze POST, behind serialized fixture mutations. Fixture queue repository implements atomic UPDATE with SKIP LOCKED and exact entity_id=the session Job, job_type/entity_type/status conditions. Completion/failure use existing claim-fenced persistence. No broad claim, stale recovery, retry or resume/screening worker. Worker may record Pending on provider failure under existing policy; fixture still refuses a second analysis. This is a test-host adapter, not a change to production queue behavior.

Shared BudgetHandler permits at mostfour attempted Google sends: JD generation, CV profile, two768 embeddings. Generation fixed3.5-flash-lite, output2048/thinkingLevel low; embedding2 retained. Existing byte/time bounds apply. No auto retry/fallback. Only fixed sample JD and generated sample DOCX accepted, exactlyone soft generated criterion and one chunk; published criterion must still match extraction. A generated hard criterion or unexpected shape stops rather than silently changes it. Candidate check attempt becomes spent before evaluator, including uncertain failure. Duplicate check cannot generate calls. No absolute monetary limit, durable cross-restart quota, hard process deadline or quality calibration.

Candidate check uses real provider-consent API, real upload/guard/parser, real evaluator and SaveCheck/FileStorage. Separate apply consent uses real existing APIs: original CV becomes recruiter-accessible; private score/check history not included in recruiter application view. Resume parsing/screening remain **Pending/unexecuted** after apply because their workers are deliberately absent. Screening/upload-to-recruiter/automation routes blocked in this host. Original owner download is supported; no claim recruiter screening was exercised by this4-call acceptance.

Bind loopback5090 only, exact Host, cross-site fetch/foreign Origin rejected, API routes narrowed, external typed factory HTTP denied except direct budgeted Gemini clients. Same-user local processes knowing public fixture credentials remain able to call the host; these are not production/network isolation controls. Unresolved historical trust exposure on the disposable database remains a public/security blocker; successful connection here does not prove password enforcement or solve socket/TCP impersonation.

## Fresh verification

- Final persisted host build --no-restore: **success, 0 warnings/errors**.
- Existing adapter/RAM review offline suite after shared-handler visibility change: **11 PASS / 0 FAIL**.
- New main React + actual PostgreSQL/JWT/MVC/parser/storage/browser suite: **12 PASS / 0 FAIL**, providerFAKE, no live calls. Cases: unauth401/Candidate403; arbitrary registration blocked; malformed upload before provider; real React Job creation/other Recruiter404; targeted worker criterion persistence; unrelated Pending sentinel untouched; explicit confirmation/publication; actual DOCX/evaluator/check persistence withfour sends; CandidateB privacy + separate consent; application persistence/owner-only byte-identical download/no shared private score; duplicate check no extra sends; history survives browser reload.
- Final test session592df87a122c4458aa53ce07c9b56b03, Job947346a0-f193-4116-92e3-73f0033e48cf. Final host state four attempted fake sends, HTTP200, analyzed/checked=true, unrelatedQueueStatus=Pending. Score100 is a deterministic fake-vector assertion, not expected live score.
- Launcher PowerShell parse errors0.
- `frontend/artifacts/persisted-ai-recruiter-fake.png` visually reviewed: existing main recruiter UI, saved confirmed criterion/publication. Screenshot captured before refresh of recruiter CV list; it is not evidence that the currently displayed list reflects the later application. Byte-identical owner download/private-view assertions are separate actual HTTP evidence.
- Owned Fake host stopped through its execution session Ctrl+C. No live key read by agent, provider requests, API5067 restart, WSL/HBA/service/network configuration operation, installation, OAuth/n8n/Gmail/Calendar/deployment.

### Failures encountered (not concealed or summed into PASS)

Initial compile lacked Infrastructure.Jobs using; corrected. Next build had eight Program-name conflict warnings; namespace added, final buildzero warnings. Initial malformed-upload status expectation was adjusted during diagnosis; final test checks400 after MVC validation.

Three browser attempts reached Candidate check but timed out without result (onlyone fake provider send). Added type/method-only diagnostics, observed UnauthorizedAccessException/CreateFile. Cleared child environment omitted TEMP/TMP; multipart/parser file creation lacked a permitted temp location. Launcher now explicitly uses existing workspace.tmp for TEMP/TMP/ASPNETCORE_TEMP. Exact exception message/inner/provider bodies never logged. Synthetic file comparison moved to an action filter after request-size authorization/model binding, avoiding early body reads; prior timeout evidence alone did not prove an ordering defect.

Next run completed check/application but failed a too-strict cache string assertion: actual `no-store, private` is valid. Corrected assertion checks no-store directive semantically and still compares complete downloaded bytes. Final full12-check run passed; no security gate disabled. Earlier failed sessions' synthetic rows/files remain retained in disposable target; no blanket cleanup executed. No historical suite total is claimed as rerun.

## Operator steps for real persisted acceptance (not executed by agent)

In the PowerShell window holding Gemini key:

```powershell
$env:Gemini__Model = 'gemini-3.5-flash-lite'
& 'C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe' -NoProfile -File 'D:\CVFlow\scratch\start-persisted-ai-acceptance.ps1' -Mode Live -ApproveFourRequests
```

This inserts new synthetic actors/sentinel in the verified disposable DB and permits up tofour additional provider sends. No provider call merely from startup. Leave terminal open; it prints synthetic account emails/password and exactJD. If target/connection/start fails, stop; do not start/repair services or select another database automatically.

1. Open http://127.0.0.1:5090/acceptance for exact session account/JD instructions and http://127.0.0.1:5090 for the main React UI.
2. Choose Chuyển Live, log in with printed owner email and synthetic password. Open Không gian tuyển dụng. Create one Job: any fictional title, exactJD copied from instructions. Do not edit JD or add criteria.
3. Click Phân tích JD once, then Tải lại tiêu chí until the one criterion appears. Review its text; stop if unsuitable. Do not make it hard. Click Xác nhận bản đã lưu, Đặt trạng thái Published, Công khai JD.
4. Download this process's sample from http://127.0.0.1:5090/acceptance/cv.docx. Log out, log in with printed Candidate email. Open the published Job, select exact sample file, check provider consent, click Kiểm tra CV once. Do not upload a real file or retry failure.
5. Review score/evidence/history. Optional explicit share consent + Chủ động nộp hồ sơ, then switch back to owner to refresh and download original. Do not start screening; it is blocked and outsidefour-call budget.
6. Share result and http://127.0.0.1:5090/acceptance/state JSON, no keys or real credentials. State is process metadata; API success/history constitutes persistence evidence. Ctrl+C stops host; rows/files retained, JWT invalid after restart. Starting again is a new opted-in budget, not recovery of prior session. Do not run automated browser suite against Live (it refuses).

No API5173 proxy switch is required: the existing built main React UI and API are same-origin5090 to avoid disrupting current Development processes. Public access, account lifecycle, parser containment and existing database-auth exposure remain unresolved. No n8n/OAuth/Gmail/Calendar required for this slice.

AGENT LEARNINGS APPLIED: LEARN-001 evidence separated by layer/provider; LEARN-002 adversarial real HTTP authorization; LEARN-005 exact queue type/entity and fixture Job routing; LEARN-006 positive persisted/evidence assertions; LEARN-008 AsNoTracking after raw atomic claim. New learning candidate: environment allowlisting for upload/parser hosts must explicitly provision permitted temp paths, verified by actual CreateFile failure and subsequent complete rerun. AGENT_LEARNINGS.md not modified.

Verdict: **MAIN REACT PERSISTED SYNTHETIC FLOW VERIFIED WITH FAKE PROVIDER; LIVE PERSISTED ACCEPTANCE READY FOR OPERATOR, UNEXECUTED**.

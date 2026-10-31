# Public Job / private CV self-check MVP — implementation result

Date: 2026-10-28 (Asia/Bangkok).

## Verdict
**LOCAL DEMO ACCEPTED; BACKEND SOURCE BUILT AND OFFLINE-TESTED; LIVE DATABASE/PROVIDER ACCEPTANCE PENDING.**

User approved the proposed extension and requested plan + execution. This report does not mark M19 transport resolved, old queue defects repaired or deployment ready. Original canonical documents/historical cumulative reports remain unchanged. The extension contract is documented in implementation_plan.md and api_contract.md.

## Implemented
- React frontend with explicit Demo/Live modes, public Job search/detail, Candidate register/login, private check/history/apply, recruiter private Job creation, requirements review/edit/confirm, explicit publish/unpublish, public JD clone, submitted applications, screening results/detail and human decisions.
- Default Demo mode uses fictional data and fixed illustrative scores. Does not read/upload selected files or persist passwords. Logout resets the demo adapter; Live tokens remain only in tab memory. No automatic demo fallback on Live failure.
- Real API route contracts, Candidate role assigned server-side, registration DTO cannot request Recruiter/Admin. Extension30/minute actor/IP rate limit; self-check3/minute.
- New tables mapped in EF: JobPublication (safe public snapshot), PrivateCvCheck (owned private history/storage), JobApplication (explicit sharing).
- Existing Jobs remain private without explicit publication; public projection requires Published status and latest confirmed requirements. Closed/Archived or unpublished entries absent.
- Creator/Admin checks before publication and recruiter application access. Candidate cannot access recruiter services through the real authorizer. Public JD cloning creates an owned private Draft with new unconfirmed requirements.
- Private self-check reuses text extractors, existing AI/profile/embedding services, HardFilterEngine, CandidateScoringEngine and chunker. No fabricated backend scores; no recruiter Resume/queue/result created by self-check.
- PDF/DOCX extension/header/container checks,5MiB file/6MiB request limits, DOCX entry/decompressed-size caps; extracted text60k and20-requirement/16-chunk limits reject rather than silently truncate. AI cooperative deadline60s.
- Explicit AI provider consent before processing; separate application consent. Submission verifies exact owner, current public Job/revision under Job-row lock, then transactionally creates Resume, ProcessResume job and application; does not copy private self-check scores/evidence.
- Unique(user_id,job_id) and Job-row serialization implement one submitted application per Job/user. Repeated submission returns first record, not replacement.
- Feature disabled by default until extension schema/grants installed. AI self-check separately disabled by default. Early middleware rejects disabled extension before controller/storage/provider activation.
- Workers:Enabled=false permits a future separately authorized API-only acceptance session. Defaulttrue preserves existing runtime behavior. No backend host was started here.
- LocalFileStorage now uses CreateNew and removes only its own partial file after copy/cancellation failure. Regression tests preserve an unrelated sentinel file.
- Corrected existing AIProcessingWorker compile error by adding Microsoft.EntityFrameworkCore import for ExecuteUpdateAsync.

## Fresh verification
| Check | Final result | Scope |
|---|---|---|
| API build --no-restore | PASS,0 warnings/0 errors | Final source, after ApplicationPolicy/worker-start flag changes |
| Application/Auth/Marketplace tests |143 PASS,0 FAIL,0 skipped | xUnit mocks and pure engines; includes actual ownership role boundary, consent/revision policy and upload validation |
| API/Auth/Marketplace tests |47 PASS,0 FAIL,0 skipped | InMemory filters/paging/ownership + metadata and existing auth components; no Program/host/DB |
| Infrastructure LocalFileStorage tests |6 PASS,0 FAIL | Disposable synthetic files; includes interrupted/canceled saves |
| Frontend contract tests |5 PASS,0 FAIL | Demo privacy/consent/private Draft and Live request/failure contracts |
| Frontend production build |PASS | React19.3.1, ReactDOM19.3.1, Vite8.3.5; local installed dependencies/lockfile |
| Headless browser scenario |1 PASS,0 FAIL | Existing Microsoft Edge, isolated context, localhost-only page requests; desktop1440px and mobile390px, no horizontal overflow |
| Running frontend preview |HTTP200 + DEV_PREVIEW_RENDER=PASS | http://127.0.0.1:5173, actual React heading rendered; no API |

Final selected .NET count196; frontend5 contract +1 browser scenario. Do not count repeated runs or screenshots as extra passing tests. No full461/120 historical suite rerun claimed. No PostgreSQL concurrency/constraint/translation acceptance or real provider tests claimed.

Browser scenario: discover → Candidate login → file selection → cannot check without provider consent → private synthetic feedback → cannot apply without separate consent → application/history → logout → another Candidate sees no prior demo history → Recruiter create Job → desktop/mobile screenshots. Browser page intercepted/aborted API and external page requests;0 API requests observed in the scenario. This is a frontend synthetic flow, not a real API end-to-end proof.

An initial API build failed on a pre-existing missing EF namespace import; corrected one import and final build passed. Initial browser test timed out at navigation before interactions; fixture switched to bounded DOMContentLoaded observation and a direct file-input selector, then passed twice. No failed test was marked PASS or removed. A final small publication-policy extension added five cases; Application total increased138→143 and final API compiled afterward.

One preview launch via npm.ps1 dropped extra CLI flags and served the wrong root (HTTP404). That exact retained process was stopped with Ctrl+C; launched installed Vite directly with node and exact root/host/port; HTTP200 and headless React-render verification passed. README uses the verified direct-node command. No unrelated process terminated.

## Commands
Workspace-local DOTNET_CLI_HOME D:\CVFlow\.dotnet, TEMP/TMP D:\CVFlow\.tmp; telemetry/first-time opt-outs; node reuse disabled.
~~~text
dotnet build src/CVFlow.Api/CVFlow.Api.csproj --no-restore -v:minimal
dotnet test tests/CVFlow.Application.Tests/CVFlow.Application.Tests.csproj --no-restore --filter "FullyQualifiedName~CVFlow.Application.Tests.Marketplace|FullyQualifiedName~CVFlow.Application.Tests.Auth"
dotnet test tests/CVFlow.Api.Tests/CVFlow.Api.Tests.csproj --no-restore --filter "FullyQualifiedName~CVFlow.Api.Tests.Marketplace|FullyQualifiedName~CVFlow.Api.Tests.Auth"
dotnet test tests/CVFlow.Infrastructure.Tests/CVFlow.Infrastructure.Tests.csproj --no-restore --filter "FullyQualifiedName~CVFlow.Infrastructure.Tests.Storage.LocalFileStorageTests"
~~~
All used -m:1 /nodeReuse:false -p:UseSharedCompilation=false -p:NuGetAudit=false -p:BuildInParallel=false and console minimal test logging. No .NET restore/package update.

Frontend npm package metadata was queried and dependencies installed in frontend/node_modules with --ignore-scripts --no-audit --no-fund. No global tools/browser/system package installed. playwright-core uses existing installed Edge; no browser download. npm test; npm run build; node tests/browser.mjs. CVE/dependency audit not performed.

Preview retained in execution session14712, node node_modules/vite/bin/vite.js --host127.0.0.1 --port5173 --strictPort. Bound to IPv4 loopback only; no LAN hosting/deployment.

## File inventory
New:
- docs/agent/marketplace/implementation_plan.md, api_contract.md, schema_001.sql, runtime_acceptance.md, this report.
- frontend/package.json/package-lock.json/index.html/vite.config.js/.gitignore/README.md.
- frontend/src/main.jsx, style.css, api.js, demo.js.
- frontend/tests/contracts.test.mjs and browser.mjs.
- frontend/artifacts/discover-desktop.png, discover-mobile.png, private-check-desktop.png, recruiter-desktop.png (synthetic only).
- src/CVFlow.Domain/Entities/Marketplace.cs.
- src/CVFlow.Application/Marketplace/Contracts.cs, CvUploadGuard.cs, MarketplaceService.cs, PrivateCvEvaluator.cs.
- src/CVFlow.Infrastructure/Marketplace/MarketplaceStore.cs.
- src/CVFlow.Infrastructure/Persistence/Configurations/MarketplaceConfiguration.cs.
- src/CVFlow.Api/Controllers/MarketplaceController.cs.
- tests/CVFlow.Application.Tests/Marketplace/MarketplaceTests.cs.
- tests/CVFlow.Api.Tests/Marketplace/MarketplaceDataTests.cs.

Modified:
- src/CVFlow.Domain/Enums/UserRole.cs: Candidate.
- src/CVFlow.Infrastructure/Persistence/CVFlowDbContext.cs: three DbSets.
- src/CVFlow.Infrastructure/DependencyInjection.cs: extension services.
- src/CVFlow.Api/Program.cs: feature/rate guards and worker opt-out.
- src/CVFlow.Api/Workers/AIProcessingWorker.cs: missing EF import only.
- src/CVFlow.Infrastructure/Storage/LocalFileStorage.cs: partial-file cleanup/CreateNew.
- tests/CVFlow.Infrastructure.Tests/Storage/LocalFileStorageTests.cs: interrupted/canceled-copy regression.

Generated: local node_modules, dist, Vite cache, normal .NET bin/obj/test artifacts. No Git commit/reset or source history rewrite.

## Schema and live activation gate
schema_001.sql is SOURCE ONLY: not executed. It targets cvflow_dev, expects the canonical users_role_check, adds Candidate to that constraint and three extension tables with PK/FK/unique/index constraints, grants only CRUD on those three to existing cvflow_dev_app. No startup migration, recreation, role/password/HBA changes. If target/constraint/table drift exists, stop; review exact metadata first. Reverse deletion is not automated because it can destroy private/applicant data.

Private configuration was not read or modified. Existing UserSecretsId retained. Vite proxy has no guessed API port: CVFLOW_API_ORIGIN must be an explicitly configured loopback origin, TLS verification enabled. Frontend production deployment would need a reviewed same-origin API proxy/security headers.

## Remaining work / limits before real public use
1. Separately approve exact target/schema migration, backup/grants review and real PostgreSQL transaction/concurrency tests described in runtime_acceptance.md. M19 Windows runtime acceptance remains unresolved; no new database connection was made.
2. Fix audited existing AI queue recovery/write-fencing defects before enabling processing workers. Applicant submission queues existing processing; it does not fix that pipeline's known stale-worker risks.
3. Retention/deletion/withdrawal, storage permissions/isolation and orphan reconciliation are not implemented. On uncertain private-check persistence, do not blindly delete a possibly committed file. Partial-copy cleanup is tested, but filesystem cleanup failure cannot guarantee removal. No claim of production data lifecycle completeness.
4. Existing synchronous PDF/DOCX parsers cannot be forcibly stopped by a CancellationToken; limits bound input/output but do not prove CPU-time isolation. Dedicated parser containment/scanned-image support remains outside this MVP.
5. Email verification/recovery, session revocation, sensitive provider logging in existing workers, deployment abuse/cost controls and security headers require public-launch review. Registration is Candidate-only with basic validation/rate limiting, not a complete identity platform.
6. Private recruiter list API/profile editing/password recovery not added. UI opens existing Job/run by ID instead of inventing APIs. Candidate history/applications currently100 newest; one application/Job, no CV replacement.
7. Real AI calls and database-backed frontend flow not executed. Demo scores/quotes are explicit fixtures. Actual provider cost/latency/quality and persistence are unverified. Gmail/Calendar/n8n unchanged and not enabled.

## Security counts
Database connections/SQL/migrations executed0; WSL/PostgreSQL/service launches0; real provider/business API calls0; credentials read/changed/printed0; HBA/role/grant mutations0; real CV accesses0; backend/hosted-worker starts0; deployments0. Local frontend/test HTTP and package-registry downloads occurred as reported, so no blanket no-network claim.

AGENT LEARNINGS APPLIED:001/002 separate source/build/real execution;003 workspace-local build state;004 existing .NET dependencies/xUnit;005 exact ProcessResume routing reused without new generic claims;006 real assertions rather than historical pass counts. Learning registry unchanged.


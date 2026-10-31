# CVFlow — Sprint 2: recruiter workspace and Development activation

Date: 2026-10-28. Authority: user requested autonomous implementation (“toàn quyền thực hiện”, “cứ chạy… cái gì quan trọng nói tôi”). This supersedes the prior sprint's source-only execution boundary for these local tasks. No permission inferred for public deployment, live email/calendar or deleting existing data.

## Delivered

| Backlog | Current evidence / limit |
|---|---|
| MP-03 | Two wrong-password attempts rejected with 28P01 and two fresh correct-secret metadata connections, repeated after schema installation. Explicit IPv4 Development target verified; private file still uses localhost. Launcher uses IPv4 only in its own process. No idle-lifecycle stability claim. |
| MP-04 | Additive schema_001 transaction acknowledged; independently verified three relations, 7 FKs, runtime CRUD and Candidate role constraint. Schema-only backup retained. No recreation or existing-row rewrite. Business rollback/race tests still pending. |
| MP-05 | Normalized login, legacy case collisions fail closed; fixed MVC record-validation 500. Actual Candidate registration/login/private empty lists pass. Trusted Recruiter interactive helper prepared, not executed; operator email/password input still needed. |
| MP-08 | Shared PDF/DOCX guard, 5 MiB/file, 10/request, nonseekable support, stream disposal; Closed check before storage and under Job lock at insert. Unknown commit/cancellation retains file; only known pre-write rejection deletes owned file. PostgreSQL close/upload race still pending. |
| MP-09 | Protected attachment download and Job-scoped Resume list; actual JWT/MVC/authorizer/query tests with synthetic InMemory rows, fake file bytes. No real CV accessed; original-file PostgreSQL/browser acceptance pending. |
| MP-10 | Paged private Job list, server filters creator, Admin keeps existing cross-Job access; React Job selector replaces manual IDs. Offline browser switches Job without carrying old results. Real Recruiter identity acceptance pending. |
| MP-11/12/15 | Criteria save/confirm/publish UI retained in per-Job component; bounded polling, run selector, readable criterion/evidence and numeric enum labels. Partial: real AI/worker pipeline not enabled, large-list pagination and further review UX remain. |

MP-06/07 remain source/offline-verified with PostgreSQL concurrency acceptance pending. Existing integration tests calling ResetAsync were NOT executed on Development or historical cvflow_test.

## New API contract

All routes below require valid JWT Recruiter/Admin. Application service uses JobAccessAuthorizer before protected reads or file access. Foreign and missing Job both return 404; Candidate gets 403 from authorization middleware.

| Method / route | Result | Boundaries |
|---|---|---|
| GET /api/jobs?page=1 | ManagedJobPage {items:[id,title,department,status],page,hasMore} | 20/page, recruiter creator-filtered; no caller actor ID accepted |
| GET /api/jobs/{jobId}/resumes | ManagedResume[] {id,fileName,candidateId,parsingStatus} | At most 200; no parsed text, hash, storage key or private self-check record |
| GET /api/jobs/{jobId}/processing | {runs:[id,requirementVersion,status],analysis:[jobType,status]} | At most 50 runs/5 recent analysis jobs; no token/payload/error text; requires Job access |
| GET /api/jobs/{jobId}/resumes/{resumeId}/file | PDF/DOCX attachment stream | Resume must belong to authorized Job; missing physical file 404; no-store/private + nosniff; bearer header only |
| POST /api/jobs/{jobId}/resumes (existing) | UploadResumeResult[] | 1–10 PDF/DOCX, at most 5 MiB each, request cap 55 MiB; parser/AI processing stays queued with workers off |

No public ownership rule, global enum serialization or score formula was changed.

## Changed source/test inventory

New: Application/Jobs/RecruiterWorkspaceService.cs; Infrastructure/Persistence/Queries/RecruiterWorkspaceStore.cs; Api/Controllers/RecruiterWorkspaceController.cs; frontend/src/RecruiterWorkspace.jsx.

Modified: Infrastructure/DependencyInjection.cs; Application/Resumes/UploadResumeService.cs; Infrastructure/Persistence/Repositories/ResumePersistence.cs; Api/Controllers/ResumesController.cs; Application/Marketplace/CvUploadGuard.cs; Application/Auth/AuthService.cs; Infrastructure/Persistence/Repositories/UserPersistence.cs; Infrastructure/Marketplace/MarketplaceStore.cs (comment); Api/Controllers/MarketplaceController.cs (validation attribute target).

Frontend: src/main.jsx, src/api.js, src/demo.js, src/style.css, vite.config.js, README.md; tests/browser.mjs, contracts.test.mjs; new tests/live-candidate.mjs.

Tests: new Application.Tests/Marketplace/RecruiterUploadSafetyTests.cs, CvContainerSafetyTests.cs; new Api.Tests/Marketplace/RecruiterWorkspaceHttpTests.cs, UserEmailLookupOfflineTests.cs; modified Api.Tests/Controllers/ResumesControllerTests.cs.

Local tooling under scratch: marketplace-dev-readiness.ps1; marketplace-schema-preflight.ps1; marketplace-install-extension.ps1; start-marketplace-local.ps1; marketplace-live-smoke.ps1; create-local-recruiter.ps1 (interactive, unexecuted).

Docs: this report; completion_backlog status pointer; schema_001 historical-header clarification; frontend README. No canonical DDL rewrite or project/package dependency changes. Build/bin/obj/dist and synthetic screenshots regenerated normally.

## Actual execution evidence

### Selected executable tests

| Final selected group | PASS | FAIL |
|---|---:|---:|
| Application.Tests Auth/Marketplace | 163 | 0 |
| Api.Tests Auth/Marketplace/ScreeningProcessingWorkerTests/ResumesControllerTests | 80 | 0 |
| Infrastructure.Tests Storage.LocalFileStorageTests | 6 | 0 |
| Node adapter contracts | 8 | 0 |
| Offline Edge browser scenarios | 2 | 0 |

249 .NET selected tests and 10 offline frontend tests. Not a full-project-suite claim; repeat runs are not added together. API/test builds used --no-restore and installed dependencies; Vite production build succeeded.

HTTP test coverage includes actual JWT middleware, role rejection, creator access, Admin access, cross-Job Resume substitution, response headers, missing file path privacy, list filtering, and real MVC record binding. Persistence rows are scoped InMemory with relevant production mappings; these tests do not prove PostgreSQL locking or JSON/vector behavior.

### Actual Development/OS/database operations

- Bounded Windows wsl.exe --list --verbose: Ubuntu-24.04 Running, WSL2, exit0. No WSL shutdown/start command or service restart.
- Runtime target: 127.0.0.1:55432 / cvflow_dev / public / cvflow_dev_app. PostgreSQL major16. Four deliberately wrong-password attempts across before/after probes all rejected 28P01; four fresh correct-secret connections passed identity/read-only checks. Secrets loaded privately from the established API User Secrets key, never printed or placed in command arguments.
- Peer-admin metadata path: absolute Windows wsl.exe, explicit Ubuntu-24.04 / Linux postgres / /usr/bin/psql -X -w / Unix socket / port55432 / cvflow_dev. No sudo, role password change or HBA edit.
- Preflight confirmed canonical users/jobs/resumes, exact users_role_check, three extension relations absent and nonprivileged runtime role.
- Backup: `D:\CVFlow\scratch\marketplace-schema-evidence\cvflow_dev_schema_before_20261028_083942_196.sql`, pg_dump schema-only/no-owner/no-privileges; no CV/application-row data backup or export.
- Executed approved extension script once after successful backup. It widens users role CHECK, creates three tables/indexes/FKs, grants CRUD on those new tables to existing runtime role. No existing DB/role recreation, no password rotation, no existing table/data deletion.
- Fresh runtime metadata after commit: publications/privateChecks/applications=true, extensionForeignKeys=7, extensionPrivileges=true, candidateRoleAllowed=true, runtimeSuperuser=false, runtimeSchemaCreate=false.
- API started via local launcher on 127.0.0.1:5067 with Workers=false, EnableSelfChecks=false, N8n.IsEnabled=false; new storage directory .local/marketplace-cvs. Private connection file and old files unchanged. Ephemeral process-only JWT key deliberately invalidates sessions on API restart.
- Real direct/proxied GET public/jobs returned200 and zero public records. Anonymous private Job list returned401. Vite 5173 proxy reached actual API.

### Actual local auth/browser smoke

Final `marketplace-live-smoke.ps1 -Browser`: **8 HTTP/identity assertions + 1 real Live browser scenario PASS, 0 FAIL**. Candidate created via actual registration, normalized login succeeded with real PostgreSQL user persistence, valid JWT role observed, recruiter Job list403, own checks/applications empty200, self-check503 because disabled. Edge signed in through Vite, accessed its private history and logged out; at least four actual API200 responses observed, no token in localStorage. This browser did not fake API responses.

Every successful registration in smoke runs was removed by a bounded DELETE restricted to its generated fictional email/ID/role/time window. Final cleanup acknowledged exactly one row per successful run; no broad reset. Non-secret receipts under scratch/marketplace-smoke-evidence contain synthetic identity/time/cleanup status, no password/token. The first failed registration hit MVC validation before service/persistence and created no identity.

## Failures found and corrected

1. Initial compilation failed because the new query assumed AIProcessingJob.CreatedAt existed. Canonical DDL has created_at but EF intentionally omits that property. Replaced only this ordering query with parameterized SQL against the existing column; no schema change for this issue.
2. New HTTP fixture initially failed11 assertions before execution because full EF InMemory cannot map unrelated PostgreSQL JSON/vector entities. Scoped test context to queried tables and retained their mappings. Subsequent HTTP tests pass; not misreported as PostgreSQL evidence.
3. Browser locator for a select failed because label included option text. Added explicit aria-label and reran successfully.
4. Readiness PowerShell initially failed loading Logging.Abstractions before connections. Used existing installed AspNetCore.App/8.0.29 dependency; no installation. Dependency is pinned and is a known local-tooling maintenance constraint.
5. First schema orchestration stopped before backup or mutation due to unset LASTEXITCODE after a PowerShell-script preflight. Made success exit explicit; repeated preflight still showed absent tables before one acknowledged installation.
6. Actual registration returned500: `[property: ...]` on positional record validation is invalid for ASP.NET constructor-bound records. Moved attributes to constructor parameters, added three real MVC HTTP regression cases, rebuilt and reran actual smoke successfully.
7. Initial browser-smoke process launch failed because Get-Command node returned two executable candidates. Pinned the first resolved absolute executable. Synthetic Candidate cleanup succeeded even on this failure. Final combined browser/HTTP smoke passes.

## Current boundaries and remaining work

- API and frontend are local Development processes, not deployed or Internet-exposed. Local HTTP and process-only JWT key are not production configuration. Child environments/managed memory are not zero-exposure secret storage.
- No real CV or provider request, worker processing, n8n workflow, email, calendar or OAuth operation was executed. Correct DB credential was used privately; no PostgreSQL verifier was read.
- Full recruiter live golden path, protected physical-file delivery with PostgreSQL, fake-provider full flow, recovery/claim/batch races and restart/uncertain-commit cases still need isolated runtime fixtures. Do not run existing ResetAsync helpers on Development.
- Large Resume/run lists need explicit pagination; current limits are visible in UI. Polling stops on terminal state, errors, unmount or bounded attempts; requests have deadlines. No manual queue reset endpoint was added.
- Existing trust-auth history outside the accepted Development role path is not remediated or reclassified by these probes. A02/A03/B5 and C/D/E mappings unchanged.
- Trusted recruiter bootstrap helper has syntax-only evidence; no operator password read or recruiter creation was performed. Human supplies email and password through a trusted local console, not chat. Source uses one new application Recruiter account; never alters existing users or PostgreSQL roles.

## Learnings

LEARN-001: separate compilation, InMemory/JWT, real auth/metadata and browser evidence. LEARN-002/006: security tests assert denied file reads and no partial side effects, not only test counts. LEARN-005: processing queries filter correct job/entity types. LEARN-008/009: PostgreSQL concurrency proof remains pending independent contexts. LEARN-010: known pre-write rejection versus unknown commit is handled separately; no blind deletion or retry.

New learning candidate (not auto-added): positional-record validation must be tested through actual MVC binding; service-level tests did not detect the runtime registration500.

Verdict: **LOCAL DATABASE/AUTH ACTIVATED; RECRUITER WORKSPACE SOURCE/OFFLINE ACCEPTED; FULL AI/WORKER MVP STILL PENDING**.

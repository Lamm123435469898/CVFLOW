# CVFlow — project re-audit

Date: 2026-10-29. Scope: read-only source and existing evidence review; only this report created. No build, tests, provider request, database connection, WSL/service operation, configuration or source change occurred. Existing test artifacts were inspected, not rerun. This is a focused readiness audit, not exhaustive penetration testing or a claim that every line/dependency was reviewed.

## Current position

**Integrated local MVP with meaningful security hardening; NOT ready for public users.** The original recruiter MVP is extended by the approved public-JD/private-CV-check design in `implementation_plan.md`. AI assists; a recruiter makes recruitment decisions. The displayed score is semantic similarity /100, not percentage of requirements satisfied or hiring probability (`score_contract.md`).

| Product capability | Source/evidence status | Remaining boundary |
|---|---|---|
| Recruiter Job creation, JD analysis, requirement editing/confirmation | Implemented; previous synthetic persisted/browser acceptance | Input/cost budgets and repeated-trigger controls incomplete |
| Explicit public publication, browsing and cloning | Implemented; snapshot and visibility filtering in MarketplaceStore | Publication capacity mismatch below; clone persistence not freshly verified |
| Candidate registration/login | Implemented; role fixed server-side, bounded registration and login throttle | Email verification, recovery and session revocation not established |
| Private CV self-check and history | Implemented; consent, actor ownership, bounded evaluator | Hard parser containment, provider quality, lifecycle and durable quotas remain |
| Separate application consent and recruiter original CV access | Implemented; historical real PostgreSQL/browser evidence | Retention/withdrawal/deletion and shared-file references need policy and implementation |
| Recruiter parsing, screening, evidence and human decision | Implemented; earlier integrated synthetic-provider evidence | No fresh end-to-end rerun or calibrated AI acceptance in this audit |
| Interview/automation | Backend and FAKE preparation exist | Durable downstream deduplication, crash/outcome handling and live acceptance remain open; do not activate |

## Confirmed source findings

1. **High — publication/self-check capacity mismatch.** `src/CVFlow.Infrastructure/Marketplace/MarketplaceStore.cs:45` requires nonempty confirmed criteria but does not impose the evaluator's count limit. `src/CVFlow.Application/Marketplace/PrivateCvEvaluator.cs:22` rejects more than 20 criteria (or more than 16 CV chunks). A confirmed published job can therefore be visible yet unusable for self-check. Choose and document a consistent bounded contract; never silently discard criteria. This is source evidence, not a newly executed reproduction.
2. **High — authenticated AI work/cost controls incomplete.** `src/CVFlow.Api/Models/CreateJobRequest.cs:14` has no explicit Description length bound; UpdateJobRequest has the same gap. `src/CVFlow.Application/Jobs/Analysis/AnalyzeJobDescriptionService.cs:31` authorizes correctly, but checks only nonempty JD before enqueuing. `src/CVFlow.Infrastructure/Persistence/Repositories/AIProcessingJobRepository.cs:13` adds and saves each entry. Analyze/screening/Copilot controllers have no endpoint-specific rate policy. Existing server/proxy limits and effective worker/provider enablement are unverified, so this does not claim unlimited runtime requests or demonstrated spending. Manual requirement DTO/service also lack a consistent count/text budget (`EditJobRequirementsRequest.cs`, `JobRequirementService.cs:75`).
3. **High — parser resource containment incomplete.** `src/CVFlow.Infrastructure/Resumes/PdfResumeTextExtractor.cs:20` and `DocxResumeTextExtractor.cs:19` execute synchronous library parsing in-process. Cooperative cancellation and upload guards exist, but cannot establish a hard CPU/RAM/deadline boundary around library calls. No malicious file was executed in this audit.
4. **High — account and personal-data lifecycle incomplete.** `MarketplaceService.cs` registers an active Candidate without an email-verification step. Its CheckAsync saves files then records, explicitly preserving files on uncertain persistence. `MarketplaceStore.ApplyAsync` reuses the private check StorageKey for the applied Resume. Any future delete must preserve files still referenced by applications. No account recovery/revocation or CV withdrawal/delete endpoints were found in the inspected controller inventory; absence of those routes is not proof that all operational mechanisms are absent.
5. **Medium — deployment abuse controls remain local.** `MarketplaceRateLimiting.cs:13–18` uses in-memory fixed-window policies: marketplace 30/min, self-check 3/min, login 5/min by observed IP. Correct login subject-bypass fix is present. Multi-instance enforcement and trusted-proxy behavior require deployment design. `Program.cs` does not establish forwarded-header handling; external proxy behavior was not inspected.
6. **Operational caution — worker default is enabled in bootstrap.** `src/CVFlow.Api/Program.cs:48` defaults Workers:Enabled to true if absent. N8nOptions.IsEnabled defaults false. Neither establishes the effective running configuration. Review queue scope and actual sanitized enablement before any normal-host launch; do not infer that acceptance-host 'no workers' applies to the application host.

## Authorization review

The previous broad 'JWT alone protects all jobs' concern must not be reported as an unchanged confirmed vulnerability. `JobAccessAuthorizer` requires an authenticated Recruiter/Admin; for ordinary recruiters it compares Job.CreatedBy with actor ID, returning not-found on denied resources. Admin is an explicit exception in the current implementation. Run/interview access resolves the parent Job before authorizing it.

Current Job CRUD, analysis, requirement operations, screening start, recruiter workspace/download and marketplace publication/application listing call this authorizer. `RecruiterReviewQueryService.cs:29,75` authorizes the run before protected queries; candidate detail selects the result using both runId and candidateId, and scopes resumes by Job. Marketplace private check reads select both check ID and user ID; applying requires separate consent and current-publication policy. These are positive source findings for the traced paths, not proof of every endpoint or race. Existing authorization regression results remain historical.

## Open security/release gates, not newly proven runtime defects

- **Database authentication containment:** previous reports record trust exposure/wrong-password acceptance in a verification target. Current HBA, Unix socket access, server identity and authentication are NOT reverified. Historical dedicated Development-role SCRAM evidence does not close every local impersonation path. Any remediation needs a precise approved target, admin recovery and independent negative tests.
- **AI quality and reliability:** user-reported four-request HTTP 200 smoke and 76.43/100 synthetic result establish a narrow provider-path observation, not calibration, fairness, hiring validity or production reliability. Use fictional labelled cases, missing/contradictory evidence, prompt injection and bounded latency/cost evaluation.
- **Deployment:** TLS/headers/CSP, proxy trust, private storage ACLs, secrets, redacted monitoring, backup/restore and incident procedures lack current release acceptance. Source UseHttpsRedirection alone is insufficient evidence.
- **Automation:** n8n import/activation, durable dedupe, unknown provider outcome and OAuth/Gmail/Calendar runtime acceptance remain separate; no activation was performed or inferred.

## Evidence reconciliation

| Existing evidence | Recorded result | What it establishes |
|---|---|---|
| `security_logic_continuation_2026-10-29.md` and `scratch/security-continuation-evidence/api-final.trx` | API 161 pass / 0 fail / 0 skipped | TRX counters independently read in this audit; execution was earlier, not rerun |
| Same report | Application 206; AI/storage 73; frontend contracts 14; browser 5 new + 4 existing; Vite build succeeded | Historical scoped synthetic/local results, not full-solution or PostgreSQL acceptance |
| `persisted_acceptance_followup_2026-10-29.md` | 12/12 real React/API/PostgreSQL assertions with FAKE provider | Historical isolated Job → publication → check → separate apply → authorized original download |
| `milestone04_integrated_acceptance_2026-10-28.md`, `milestone05_hour_2026-10-28.md` | Earlier integrated recruiter/queue checks | Historical scoped evidence; not repeated after latest source changes |
| User's LIVE observations | HTTP 200 and completed synthetic self-check | Operator-reported, narrow Live evidence; not current host/configuration or quality acceptance |

Do not add overlapping suites/reruns into a project-wide total. Normal binaries/frontend dist and running-host source parity are not established by isolated builds. No defensible completion percentage follows from this evidence.

## Recommended next work, in order

1. **Next source milestone: consistent JD/criteria/AI-work budgets.** Define explicit JD, criterion-count/text and aggregate bounds; enforce before persistence/queue/provider calls. Resolve publication versus evaluator capacity with clear UI errors. Add actor-specific recruiter trigger throttles and duplicate in-flight work handling using the existing queue model. Acceptance: oversized inputs produce no persisted changes/queue/provider sends; exactly-at-boundary works; repeated triggers cannot multiply equivalent work; another actor cannot spend the owner's quota; older confirmed versions remain intact. Process-local throttling must not be called a durable spending cap. Any persistence/schema design is a separate reviewed change.
2. **Close private-data and account lifecycle design, then implement.** Email verification/recovery/revocation; recruiter onboarding; consent receipts; retention, withdrawal/deletion and reference-safe orphan reconciliation. Policy decisions require user agreement before destructive behavior.
3. **Parser isolation and resource-abuse acceptance.** Bound CPU/memory/wall time outside the API process, with owned-process cleanup and synthetic adversarial fixtures. Do not equate CancellationToken with containment.
4. **Separately scoped database authentication verification/remediation.** Confirm intended target and recovery first; do not reuse historical success as current proof or reset any DB.
5. **Re-run both integrated golden paths on isolated PostgreSQL with FAKE provider after fixes.** Test resource substitution, concurrent publish/apply, stale revisions, cancellation and duplicate work. Then separately approve capped synthetic Live quality tests.
6. **Staging release gate:** deploy only after TLS/proxy/secrets/storage/backups/monitoring and abuse tests are accepted; limited pilot before public launch.
7. **Automation after core gates:** FAKE → durable dedupe/crash acceptance → separate OAuth/live approval. It is not necessary to unblock core JD/CV readiness.

## Authorization boundary

This audit does not execute the roadmap. Source changes, database-connected regression, provider sends, credential/HBA remediation, process/service startup and deployment must stay within the specific scope of a subsequent implementation task. No need for the operator to stop or restart a host merely to read this report; current host state was not inspected.

AGENT LEARNINGS APPLIED

- LEARN-001: source implementation, existing artifacts, operator reports and fresh runtime proof separated.
- LEARN-002 / LEARN-006: next acceptance criteria require denied side effects and exact state, not only test counts.
- LEARN-008: historical PostgreSQL evidence was not replaced by mocks or source inference.

NEW LEARNING CANDIDATES: none; no execution failure or new verification defect occurred during this audit.

**Verdict: LOCAL INTEGRATED MVP — PUBLIC RELEASE BLOCKED.**

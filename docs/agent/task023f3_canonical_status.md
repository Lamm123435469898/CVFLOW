# TASK023F.3 — canonical task map and blocker triage

Date: 2026-10-03 (Asia/Bangkok). Mode: read-only investigation; this new report is the only authorized write.

**Verdict: canonical map incomplete; operational continuation BLOCKED.** B5 has an original definition and offline artifacts, but no verified Windows-to-WSL transport evidence. B6 has an original user-authorized planning work package, not authorization to execute its proposed experiment. Original definitions for C, D, E1, E2 and E3 were **NOT FOUND**. Those labels cannot safely be assigned to credential rotation, HBA remediation or ledger work by inference.

## 1. Sources and interpretation

Original user attachments were searched alongside repository documents and historical reports. Task-specific user instructions establish task scope and approvals; canonical product documents establish product invariants. Historical reports describe observations, not new authorization. Overnight recommendations and frontend audit findings do not redefine original phase names.

Original sources (absolute paths; section names below are the traceability anchors):

| Ref | Original source | Relevant sections |
|---|---|---|
| O1 | `C:\Users\ADMIN\.codex\attachments\010bae07-ed35-424c-83cf-b3d4e0cca363\Pasted text.txt` | “PHASE B5: WINDOWS-TO-WSL TRANSPORT VERIFICATION”; sections 0–10, especially preflight, 18 test groups, cleanup and final verdict |
| O2 | `C:\Users\ADMIN\.codex\attachments\7b663a98-f1f3-4265-8657-bfad3e3b11d7\Pasted text.txt` | Final Overnight Engineering Master Prompt; §4 Work Package 2 — B6 Isolated PSQL Protocol Plan; work packages 3–6 and final quality gate |
| O3 | `C:\Users\ADMIN\.codex\attachments\fa0053b9-9266-419b-95ae-414137249124\Pasted text.txt` | SCRAM Credential Rotation & Authentication Hardening Plan; status PROPOSED — NOT AUTHORIZED; numbered phases 0–4 |
| O4 | `C:\Users\ADMIN\.codex\attachments\a1a0a4f2-e621-4ba6-93b5-faad85c5ef1b\Pasted text.txt` | Durable Deduplication Design; design scope, storage/acceptance/effect semantics, acceptance scenarios and approval gate |
| O5 | `C:\Users\ADMIN\.codex\attachments\fdfb9e79-1b4b-4db7-a615-18edc034fb64\Pasted text.txt` | Test-only Implementation & Verification; allowed test objects, prerequisites, forbidden changes, test/evidence requirements |
| O6 | `C:\Users\ADMIN\.codex\attachments\c7ea1424-87e4-4034-8d86-50723afaa250\Pasted text.txt` | Resume Test Implementation; revised isolation preflight, mandatory stop, scoped provisioning, 22 scenarios and publication/restart gates |

The later original user message “B5 RESUME: OFFLINE HARNESS PREPARATION” is available in this chat, not as a recovered standalone source file. It prohibits WSL execution, preserves B2/B3/B4, requires fixed ADMIN identity and explicit verified ordinary Linux user, and permits source preparation/static verification only. It narrows B5 execution authority. The present task permits investigation only.

Canonical documents consulted: `D:\CVFlow\docs\agent\ANTIGRAVITY_MASTER_PROMPT.md`, `FEATURE_MAP.md`, `IMPLEMENTATION_RULES.md`, `AGENT_LEARNINGS.md`, and `D:\CVFlow\docs\source-of-truth\ARCHITECTURE.md`. They do not supply the missing phase-label definitions. Architecture §33 requires authorized access to Jobs and related resources; §29 establishes latest job-specific CandidateDecision/Shortlist eligibility. No new ownership model is inferred.

Search limitations: findings cover available workspace files and supplied attachment texts, not unavailable Antigravity chats or operator records. Searches included B6/E1/E2/E3 and punctuation variants plus Phase C/D. A B2 attachment's headings “C. Secure stdin handoff” and “D. Scoped test-runner launcher” are subsections of B2, not original Phase C/D definitions. E2E references are not E2 phase definitions.

## 2. Canonical task map

### B5 — PARTIAL; execution BLOCKED / NOT VERIFIED

- **Exact original name:** TASK023F.3 — PHASE B5: WINDOWS-TO-WSL TRANSPORT VERIFICATION (O1).
- **Scope:** harmless synthetic Windows-to-WSL transport; bounded independent streams; incremental prompts; Unicode/line endings; EOF, cancellation/timeouts, terminal metadata and ownership-limited cleanup. Existing Python standard library only under the later offline preparation instruction.
- **Exclusions:** real secrets/vault; PostgreSQL/psql/pg_isready; privileged Linux users; environment-secret inspection; terminal-input reading; installation, services, network/config changes, real rotation/HBA/provisioning. The current task also forbids any WSL launch.
- **Dependencies:** historical B2/B3/B4 synthetic baseline; intended ADMIN SID `S-1-5-21-1092538559-2466953273-3291896789-1002`; trusted absolute `C:\Windows\System32\wsl.exe`; PowerShell supporting ProcessStartInfo.ArgumentList; explicit Ubuntu-24.04 and existing independently verified ordinary Linux username. Sandbox SID ending 1008 is not authorized; no identity bypass is acceptable. Nobody is only a candidate pending suitability preflight; numeric UID alone is insufficient.
- **Acceptance:** O1 §6 defines 18 groups: distro/user, redirected streams, distinct stdout/stderr, two non-newline prompts, partial/flush handling, EOF, unexpected output, bounded output, Unicode/CRLF/LF, timeouts before/after response, cancellation, descendant containment, secret-free arguments, no persisted password, SID/logging/ACL, no forbidden clients/services, eligible B2–B4 regressions. Descendant containment must be proven or explicitly BLOCKED. Metadata is not actual psql protocol proof.
- **Artifacts:** `D:\CVFlow\scratch\task023f3-credential-handoff\B5WslTransport.cs`, `b5-wsl-emulator.py`, `b5-wsl-tests.ps1`, `test-b5-static.ps1`, `b5-static-python.py`, `b5-static-results.json`; `D:\CVFlow\docs\agent\task023f3_b5_wsl_transport_review.md`; overnight `b5_preparation.md`.
- **Evidence:** historical offline checks 21 PASS / 0 FAIL / 0 BLOCKED; transport 0 PASS / 0 FAIL / 18 BLOCKED/unexecuted. Historical ADMIN B2/B3/B4 totals 19/23/32 PASS respectively are synthetic evidence, not transport. Fresh source inspection confirms fixed SID enforcement, additional CLI gates and missing independent Linux cleanup; no tests rerun.
- **Remaining:** address A02/A03 and assertion-quality gap A08 before treating the harness as safe for broader adapter reuse; independently verify Linux identity/prerequisites; obtain actual operator transport evidence. Preparation is READY TO TEST only in its stated limited sense, not B5 TRANSPORT VERIFIED.
- **Approval:** separately scoped source repair and subsequently explicit ADMIN WSL synthetic execution approval; current authorization permits neither. No inherited permission to call psql or rotate passwords.
- **Safest next action:** review a concrete proposal for shared entry-point prerequisites and independently owned Linux containment, offline first. Do not launch timeout/flood/cancel experiments without a reviewed containment boundary.

### B6 — PARTIAL planning; experiment NOT STARTED / BLOCKED

- **Exact recovered original name:** O2 §4, “WORK PACKAGE 2 — B6 ISOLATED PSQL PROTOCOL PLAN.” A standalone original operational “Phase B6” task/approval is **NOT FOUND**.
- **Scope:** prepare a plan to test actual psql password protocol against an isolated nonproduction endpoint using dummy credentials and an independently identified disposable cluster if needed.
- **Exclusions:** O2 forbids WSL/psql execution, cluster setup, real credentials/vault, existing DB/HBA/role mutations, live providers and installations. Its approval is for planning, not the experiment.
- **Dependencies:** safe transport/identity/containment evidence before future Windows-to-WSL experiments; installed executable and provenance; separately approved isolated endpoint/cluster, resource limits, dummy identity, logging review, setup and teardown. A successful disposable experiment would not establish cvflow_test_user correspondence on the existing cluster.
- **Acceptance of the authorized planning work:** specify topology/isolation, exact executable/version/provenance, terminal-versus-stdin route, prompts/confirmation/EOF, algorithm/verifier handling without disclosure, connection-loss ambiguity, error/commit semantics, independent positive and wrong-password SCRAM checks, logging/exposure assessment and recovery. No exit-code-only proof. The detailed B6-01…11 matrix and dummy role name in the resulting document are later design proposals, not separately approved operational requirements.
- **Artifact:** `D:\CVFlow\docs\agent\overnight\b6_protocol_test_plan.md`.
- **Evidence:** plan exists and was freshly read; no actual psql/WSL protocol experiment evidence. B4 synthetic tests are not a substitute.
- **Remaining:** resolve containment and protocol/logging risks, review the proposed isolation/cleanup plan, obtain separate operational authorization, then collect real disposable-endpoint evidence.
- **Approval:** executable/identity probes, disposable setup/start/role/password actions, protocol/fault sessions, and teardown must be explicitly scoped. No approval to use CVFlow's running database is present here.
- **Safest next action:** review the existing plan against O2 and prepare an approval-ready experiment boundary; execute nothing.

### C — BLOCKED: original definition NOT FOUND

- Exact original name, source section, scope/exclusions, dependencies and acceptance criteria: **NOT FOUND**.
- Existing artifacts explicitly proving completion of Phase C: **NOT FOUND**. Credential runbooks exist but cannot be relabeled C.
- Fresh evidence: searches and document inspection only. Historical evidence attributable to this phase: **NOT FOUND**.
- Remaining: recover original task/approval or obtain an explicit new definition. Implementation status is unknown; BLOCKED denotes definition/evidence failure, not a proven missing implementation.
- Required approval/safest next action: user confirms authoritative source and intended scope before any phase C work. Do not infer password rotation authority.

### D — BLOCKED: original definition NOT FOUND

- Exact original name, source section, scope/exclusions, dependencies and acceptance criteria: **NOT FOUND**.
- Existing artifacts explicitly proving completion of Phase D: **NOT FOUND**. HBA plans/execution reports are unlettered and cannot establish this mapping.
- Fresh evidence: searches and inspection only; historical phase-specific evidence **NOT FOUND**.
- Remaining: recover original task/approval or explicitly define a new task; execution status unknown.
- Required approval/safest next action: confirm the original definition before implementation. No inferred HBA/reload authority.

### E1 — BLOCKED: original definition NOT FOUND

- Exact original name, source section, scope/exclusions, dependencies and acceptance criteria: **NOT FOUND**.
- Explicit E1 artifacts and historical completion evidence: **NOT FOUND**. Existing deduplication plans/approvals do not assign this label.
- Fresh evidence: searches only. Remaining: recover/confirm the original definition; actual phase implementation status unknown.
- Required approval/safest next action: obtain authoritative mapping; no inferred provisioning or schema authority.

### E2 — BLOCKED: original definition NOT FOUND

- Exact original name, source section, scope/exclusions, dependencies and acceptance criteria: **NOT FOUND**.
- Explicit E2 artifacts and historical completion evidence: **NOT FOUND**. Workflow/E2E recommendations do not define E2.
- Fresh evidence: searches only. Remaining: recover/confirm original definition; actual phase implementation status unknown.
- Required approval/safest next action: obtain authoritative mapping; no inferred import, activation, restart or provider authority.

### E3 — BLOCKED: original definition NOT FOUND

- Exact original name, source section, scope/exclusions, dependencies and acceptance criteria: **NOT FOUND**.
- Explicit E3 artifacts and historical completion evidence: **NOT FOUND**. Reliability/closure recommendations do not define E3.
- Fresh evidence: searches only. Remaining: recover/confirm original definition; actual phase implementation status unknown.
- Required approval/safest next action: obtain authoritative mapping; do not invent closure criteria or run regression suites.

### Unlettered work that must not be silently mapped to C/D/E

| Work | Original authority | Actual evidence/status |
|---|---|---|
| Credential rotation / authentication hardening | O3 proposed numbered phases 0–4; separate approval gates | Private handoff/B1–B4 synthetic artifacts; real rotation not established. Existing SCRAM attempt failed fixture correspondence and was rolled back |
| Durable dedup design | O4 read-only design | `D:\CVFlow\docs\agent\task023f3_dedup_design.md`; design only |
| Isolated ledger implementation | O5/O6 limited test implementation approvals with isolation stop | `D:\CVFlow\docs\agent\task023f3_test_implementation_report.md`: BLOCKED; no test DB, roles, schema, functions or migrations created; 22 acceptance scenarios BLOCKED/unverified |
| Later credential/HBA/ledger/reliability recommendations | O2 planning work packages | Eight overnight artifacts; preparation only. Proposed four-table ledger is a later refinement of the original three-table blueprint, not an approved applied migration |

O6 accepts inherited PUBLIC CONNECT/TEMPORARY if there is no protected-data path; that clarification did not waive role impersonation. The demonstrated passwordless superuser connection triggered its mandatory stop. Do not reopen the resolved CONNECT/TEMPORARY or FAKE sent=false/created=false questions as new blockers.

## 3. Dependency graph

```mermaid
flowchart TD
  SYN[Historical B2/B3/B4 synthetic baseline] --> B5[B5 transport verification: runtime unverified]
  PRE[ADMIN identity + trusted executable + verified ordinary user] --> B5
  B5 -. Proposed operational prerequisite .-> B6[B6 isolated protocol plan: experiment not authorized]
  AUTH[Original SCRAM numbered phase 0 prerequisites] --> ROT[Numbered phase 1: separately approved test-role rotation]
  ROT --> HBA[Numbered phase 2: separately approved socket and TCP SCRAM]
  HBA --> VERIFY[Fresh independent auth proof + peer recovery]
  VERIFY --> ISO[O6 isolation preflight]
  ISO --> LEDGER[Separately resumed test-only ledger implementation]
  LEDGER --> SQL[Actual transaction and permission tests]
  SQL --> FAKE[FAKE workflow and isolated callback tests]
  FAKE --> GATES[Separate publication/restart/E2E approvals]
  UNKNOWN[C / D / E1 / E2 / E3: original definitions NOT FOUND]
```

Solid edges summarize recovered prerequisites, not current execution permission. The B5→B6 operational edge is a later planning dependency, explicitly dashed. O2 allows offline B6 planning without completed B5 runtime tests. O3's rotation→HBA sequence has a correspondence-proof limitation under trust: independent SCRAM proof requires a separately approved authenticated test window; trust success cannot close it. O2's additional protocol/key-custody safeguards are recommendations, not retroactive originals. Unknown labels remain disconnected.

## 4. Blocker triage

### A01 — historical PostgreSQL trust exposure — CRITICAL

**Classification: Historical observation; unresolved.** `task023f3_test_implementation_report.md` §§1–3 records an identity-only connection from Linux nobody to TCP PostgreSQL postgres/superuser on 55432 without a password. `task023f3_auth_remediation_execution_report.md` records the failed SCRAM attempt and exact HBA rollback. Historical relevant ordering: local all postgres peer; local all all trust; host all all 127.0.0.1/32 trust. Peer protects that socket postgres route, not TCP superuser impersonation or socket impersonation of other roles.

Fresh evidence here is inspection of those reports, not effective running HBA. Current exposure cannot be asserted from an offline audit. A separate database/restricted grants cannot prevent a client choosing another role through trust. TCP-only changes would leave socket impersonation of the test role. Priority: preserve the isolation stop and avoid expanding exposure; separately review credential correspondence, peer recovery and coherent socket/TCP remediation. No privileged containment action performed.

### A02 — B5 public entry-point bypass — HIGH

**Classification: Confirmed by source; unresolved.** `B5WslTransport.cs` public Run (line 38) invokes fixed VerifyOperator, validates input and checks executable availability. `b5-wsl-tests.ps1` Assert-FixedPrerequisites adds policy/logging, path/reparse, Authenticode/owner and ordinary-user confirmation gates. Those extra checks are not enforced by public Run itself. Direct invocation by an otherwise eligible caller can skip CLI gates. This is not an ADMIN SID bypass and no runtime exploit was attempted.

Priority: do not reuse the lower-level method as an independently secured public interface. Recommend an approved shared launch gate plus isolated negative tests; no patch in this task.

### A03 — Linux descendant containment — HIGH

**Classification: Confirmed by source; runtime effects require test.** Result initializes LinuxCleanupVerified=false; Windows child termination in `B5WslTransport.cs` line 138 does not independently prove Linux descendants exited. The Python emulator's own alarm and lack of deliberate child spawning reduce scope but do not establish independent ownership/termination proof.

Priority: keep cancellation/timeouts/flood/descendant tests BLOCKED until test-owned process identity and cleanup are proven. No broad kill, WSL restart, sudo or inferred PID ownership. Review a narrowly owned supervisor/containment design before new execution approval.

### A04 — unknown provider outcome — HIGH

**Classification: Resolved in design only; runtime reconciliation unimplemented.** O4 already identifies provider-success/local-receipt crash ambiguity. Overnight ledger design proposes OutcomeUnknown/quarantine and an independent durable fake oracle. Lease fencing constrains local mutations, not a completed remote action. Existing deterministic FAKE receipt strings do not prove durable deduplication. No actual ledger/provider fault tests exist.

Priority: keep FAKE-only guarded ingress; implement/test the approved store and oracle only after isolation and scoped authorization. Do not blindly resend ambiguous live effects or claim exactly-once delivery.

### A05 — approval revocation/current eligibility — HIGH

**Classification: Confirmed source boundary; resolved in design only for FAKE scope.** `D:\CVFlow\src\CVFlow.Api\Workers\InterviewOutboxDispatcherWorker.cs` lines 78–87 checks Approved/Scheduled and current Shortlist before approved-event dispatch. This is useful existing protection, not proof of current eligibility after durable acceptance or during a provider call. Overnight design intentionally limits its snapshot to FAKE mode; no implemented revocation/current-eligibility contract for future live workers is established.

Priority: remain FAKE-only. Any new eligibility timing rule, revocation protocol or API requires explicit product/architecture approval. No invented event or endpoint is recommended as already canonical.

### A06 — ledger transaction/constraint gaps — HIGH

**Classification: Confirmed by source; partial design treatment only.** Historical test implementation report §3 says no store/functions/migration were implemented. `D:\CVFlow\docs\agent\overnight\durable_ledger_schema_proposal.sql` is a proposal, with structural constraints and transaction templates, not applied transition functions. Runtime privileges, exact immutable request/plan semantics, acceptance commit-before-200, concurrent claiming, fencing and atomic finish require actual independent PostgreSQL tests.

Existing CVFlow outbox atomic claiming is a different store and cannot establish n8n outbound dedup. Four-table overnight refinement must be reviewed against the original three-table approval before implementation. Priority: no successful acceptance acknowledgment without a committed durable implementation; preserve guarded failure behavior pending reviewed scope and real tests.

### A07 — key custody/logging — HIGH

**Classification: Historical synthetic protection evidence; resolved in design only for live custody.** B2 private ACL/DPAPI CurrentUser and synthetic scoped handoff tests are historical. B3/B4 do not prove actual psql, host tracing, PostgreSQL logging or a real vault safe. Overnight cipher/AAD/private staging/recovery proposals are not live custody verification. No secret, verifier or real vault was read here.

Priority: real rotation remains gated on reviewed private handoff, exposure assessment and recovery custody. Stdin still leaves sensitive material in process memory; child environments can expose inherited secrets; server/client SQL logging may capture generated verifier material. Do not claim zero exposure or activate a live adapter based on synthetic passes.

### NEW — recruiter resource-level authorization — HIGH

**Classification: Confirmed by source discrepancy; cross-user exploit requires an isolated runtime test.** Architecture §33 (line 925) requires authorized job/resource access. `D:\CVFlow\src\CVFlow.Application\Jobs\JobService.cs` retrieves/updates by supplied ID without actor access checks. `D:\CVFlow\src\CVFlow.Infrastructure\Persistence\Queries\RecruiterReviewQueryService.cs` queries by run/candidate IDs and returns candidate names/email/evidence without a resource access predicate. Frontend audit also identifies decision/interview paths with actor/role checks but no established resource ownership policy enforcement. Roles alone are not evidence of the required resource boundary.

No new owner field, tenant model or access policy is inferred. Priority: avoid public backend/real CV exposure; obtain product clarification of the existing intended policy, then separately approve implementation and two-identity object-access tests. A browser-only synthetic portfolio can remain independent of backend remediation, but is outside this task.

None of A01–A07 or NEW is claimed **Resolved in implementation with tests** by this investigation. Synthetic custody tests and existing dispatcher checks are narrower evidence, not closure of the corresponding blocker.

## 5. Missing evidence and overnight-summary consistency

Exact `D:\CVFlow\docs\agent\overnight\overnight_summary.md`: **ABSENT** (fresh Test-Path). The directory contains exactly these eight files: b5_preparation.md, b6_protocol_test_plan.md, credential_rotation_runbook.md, hba_scram_plan.md, durable_ledger_design.md, durable_ledger_schema_proposal.sql, reliability_test_plan.md, cross_document_audit.md. Workspace file-name searches found no alternate overnight summary. TASK023E verification-summary JSON files concern a different task.

Git inventory/history queries failed with “not a git repository”; no `.git` entry was found in this workspace root. Therefore **versioned-under-another-name status is NOT VERIFIED**, not proven absent from all historical versions. Available interruption context and missing finalization artifacts support “final summary was not completed”; filesystem inspection alone cannot prove it was never created and later removed. Do not fabricate the missing summary. The cross-document audit's reference to a “morning summary” is an unsupported artifact reference.

Historical saved offline evidence in `D:\CVFlow\scratch\task023f3-credential-handoff\overnight-prep\`:

- model_results.json: 15 PASS / 0 FAIL / 0 BLOCKED; explicitly PURE_SEQUENTIAL_MODEL_NOT_DB.
- validation_pass_a.json: 54 PASS / 1 FAIL / 1 BLOCKED; explicitly OFFLINE_STATIC_NOT_RUNTIME. The reported scanner failure involves a forbidden provisioning token in proposal/comment content; it is not evidence that provisioning executed. The interrupted task did not repair/revalidate it.
- No completed final validator Pass B or overnight summary evidence recovered. Written adversarial review text in cross_document_audit.md is not an executed second validator pass.

Other missing gates: original C/D/E definitions and operational B6 approval; actual B5 transport/owned cleanup; actual psql protocol/logging proof; fresh SCRAM correspondence on both intended paths plus independent negative tests and peer recovery; current authentication state; isolated-role effective access tests; implemented ledger functions, SQL concurrency/crash/restart/permission tests; durable FAKE provider oracle; imported/activated workflow evidence for the new ledger; live eligibility contract; isolated cross-recruiter authorization tests.

Historical TASK023E 461/461 remains historical. Existing imported inactive guarded ingress/FAKE runs reported by the operator do not demonstrate new ledger implementation or current n8n state. No historical test was rerun here; operational tests executed: **0**.

## 6. Exact recommended next task

**TASK023F.3 — Original Phase Definition Recovery and Approval Reconciliation (read-only).** Obtain the original records defining C, D, E1, E2, E3 and any standalone operational B6 task. For each, record exact title, source, acceptance criteria and approval boundary, or have the user explicitly confirm that the definitions are unavailable and authorize a new canonical definition. Do not relabel the unlettered SCRAM/dedup/overnight work. This is the smallest task that resolves the present canonical-map blocker without risking the running system.

After definition reconciliation, the smallest technical proposal is **B5 shared launch-gate and owned-process containment review**, offline only, with concrete patch/test scope for later approval. It precedes approval of new WSL transport execution and real protocol reuse. In parallel planning, prioritize A01 containment/remediation and NEW resource-policy clarification; neither requires deploying a frontend or changing infrastructure in this investigation.

## 7. Explicit authorization boundary

Current authorization ends with this new report. No source/configuration/credential/database/network/service change, test execution, WSL launch, PostgreSQL connection, n8n action, installation or deployment occurred. Historical grants are not a standing authorization to resume operations after this read-only task.

Separate future approvals are required for: B5 source repair; ADMIN harmless WSL probes/transport tests; disposable B6 setup/protocol tests/teardown; private real-vault setup and credential handoff; rotation of only cvflow_test_user; socket/TCP HBA edits and reload/rollback; database-writing regression; resumed isolated ledger objects/roles/functions/tests; workflow import/manual execution/publication/restart and callback tests; product access-policy decisions and implementation; frontend/deployment. Rotation approval is not HBA approval, and neither authorizes database-writing regression or live providers.

Maintain the documented stop boundaries against real dispatcher/provider use and guard replacement. Their running state was not inspected; no claim of freshly verified disablement is made. No privileged exposure-containment action is authorized or performed.

AGENT LEARNINGS APPLIED: LEARN-001/002/006 — separate inspected source, saved evidence and unexecuted runtime gates; preserve uncertainty and failed checks. LEARN-004 — use existing local tools without dependency installation. NEW LEARNING CANDIDATES: none. No agent-rule files changed.

**STOP — report only; no implementation.**

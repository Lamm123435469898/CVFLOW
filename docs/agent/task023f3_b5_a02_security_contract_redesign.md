# TASK023F.3 — B5-A02 security contract redesign

2026-10-03 (Asia/Bangkok). **Proposal only, awaiting approval. A02 acceptance is unresolved; A03 remains BLOCKED; B5 transport is NOT VERIFIED.** This new report is the only write. No implementation, acceptance fixture, compilation, test execution or operational action was performed.

## 1. Authority and evidence

Inspected current B5WslTransport.cs, b5-wsl-tests.ps1 and Handoff.psm1 under `D:\CVFlow\scratch\task023f3-credential-handoff\`; applicable master prompt, implementation rules and agent learnings under `D:\CVFlow\docs\agent\`; architecture under `D:\CVFlow\docs\source-of-truth\ARCHITECTURE.md`. Read relevant implementation/feasibility/fixture-review reports and the original B5 acceptance matrix in `C:\Users\ADMIN\.codex\attachments\010bae07-ed35-424c-83cf-b3d4e0cca363\Pasted text.txt`, §6.

Prior 39/0/2 offline results are historical synthetic evidence. Prior agent ADMIN acceptance was blocked by effective SID ending 1008. Later operator reports of SID ending 1002 and favorable host/signature/policy/provenance observations are operator-reported facts, not independently verified complete assessment. No new execution evidence is claimed here. No C/D/E phase mappings are inferred.

## 2. Current architecture

Current supported call flow:

```text
runner Preview → early return, no gate/transport

runner Preflight/Test
  → early SID/source-path check, module import, type/revision check
  → public Run
      → AssertLaunchPrerequisites
          → actual SID + request validation
          → AssessCaller in actual current runspace
              → host/command/source/helper/policy checks
              → genuine runner Preflight/Test frame + user confirmation
              → wsl.exe signature + TrustedInstaller owner
              → strict one-result validation
      → deadline/dummy/executable-existence validation
      → private Execute, synchronously through Start
          → same complete gate again
          → sole process.Start()
          → asynchronous bounded transport
```

References: public Run at B5WslTransport.cs:138; gate at line 120; private Execute at line 176; complete gate and sole Start at line 198. There is no await before the launch-time gate. Signature/owner checks currently follow the runner-frame requirement, so standalone gate refusal cannot establish those later checks ran. Preview returns before Run.

Test-HandoffPolicy has no success-output expression in the inspected source. Get-HandoffPolicy returns a hashtable assigned to a local variable. No helper-output defect has been demonstrated; strict output cardinality must be preserved rather than relaxed.

## 3. Classification of checks

| Class | Current checks | Proposed location |
|---|---|---|
| Environment identity/context | Actual fixed SID; exact approved pwsh path; Windows/64-bit/PowerShell 7+; FullLanguage; usable actual caller runspace | Shared read-only environment evaluator; repeated for launch |
| Logging prerequisites | Four policy values across two hives/two families; reject enabled/unknown/unreadable values; current Debug/Verbose/helper checks | Same shared evaluator, no policy supplied by caller |
| Executable/source/helper provenance | Fixed paths; no reparse ancestors/files; wsl.exe signature/Microsoft signer/TrustedInstaller owner; pinned Handoff source hash; loaded helper module path/body; prerequisite cmdlet origins | Same evaluator, including signature/owner regardless of launch authorization |
| Request safety | Explicit Linux username, root/postgres rejection; scenario whitelist; supplied UID/GID shape; deadlines; dummy bounds; fixed executable/distro/arguments; sanitized environment | Run/launch request validation; lexical input tests offline |
| Operator transport authorization | Genuine fixed-runner ExternalScriptInfo frame; bound Preflight/Test action; matching LinuxUser; actual OrdinaryUserConfirmed switch | Separate private launch-authorization check, never removed from Run |
| Runtime identity/containment | Fresh child's actual UID/GID equality; stream/TTY observations; ownership/cleanup | Future separately approved Linux execution, not read-only assessment |

The existing operator switch attests suitability; it is not proof that an account exists, is ordinary or has been verified. The genuine action/frame is an invocation-intent check, not a cryptographic record of the user's task authorization. Human approval remains an operational requirement. Source paths and call frames are not identities stronger than the trusted local ADMIN/source boundary.

## 4. Proposed minimal contract

**Keep one environment evaluator and a distinct mandatory transport authorization check.** Extracting these responsibilities, rather than creating a special case in Run, removes the assessment/launch coupling while preserving the launch requirements.

### Read-only assessment entry

Propose a parameterless public `AssessPrerequisites()` entry, naming illustrative pending approval. It:

1. Verifies the actual fixed ADMIN SID and supported intrinsic caller runspace synchronously.
2. Runs the shared fixed environment/provenance/policy evaluator, including signature and owner checks. It does not demand a Preflight/Test frame because it is not asking to launch transport.
3. Returns a small immutable informational result: environment status, safe categorical failures, `LaunchAuthorized=false`, and Linux identity/containment `NotAssessed`. It returns no reusable capability, nonce, token, callback or writable internal state.
4. Never calls Run, Execute, Process.Start, child-process APIs, arbitrary command paths, synthetic scope/secret APIs or a Linux client. It creates no launch permission or successful-assessment cache.

The public result may be serialized for diagnostics, but no launch API takes it as input. A caller-created lookalike result, a copied earlier report or a manipulated public status cannot alter launch decisions. The evaluator obtains facts itself; no caller verification dictionary or bool is accepted.

The actual approved operator's explicit invocation of this read-only entry authorizes only assessment. No Linux user confirmation is requested by assessment, because it cannot establish Linux suitability. Retain that explicit attestation exclusively on the transport path. Do not reinterpret environment-ready as a verified user, a reviewed runtime request or B5 readiness.

A future operator can load the approved current type/helper in-process and call assessment in a fresh actual ADMIN host. Loaded helper missing/unknown origin causes refusal. Loading the helper must be from its fixed inspected path after source/reparse/hash verification, not an arbitrary supplied module; no new default runspace substitutes for the caller. The proposed entry can simply require the existing helper to be preloaded and validated, avoiding module-import side effects inside the assessor.

### Launch path

```text
actual ADMIN read-only invocation
  → AssessPrerequisites
      → actual SID/current runspace
      → EvaluateEnvironment (complete, fixed, read-only)
      → informational result; no transport edge

genuine authorized runner Preflight/Test
  → Run
      → ValidateRequest
      → AssertLaunchGate
          → actual SID/current runspace
          → EvaluateEnvironment again
          → AssertOperatorTransportAuthorization
      → Execute, same calling thread until Start
          → AssertLaunchGate again, using fresh observations
          → sole Start
          → bounded transport
```

Ordering of existing request checks may be preserved during migration to minimize changes. The key requirement is that every request check and the full gate succeed before Start. The second full gate remains adjacent to Start and before the first await. A failure in any stage denies launch; read-only assessment's status is never consulted as authority.

`AssertOperatorTransportAuthorization` retains the existing exact runner path/action/user/switch requirements and command-origin validation for any frame inspection. AssessPrerequisites is not added to the launch action whitelist. Preview remains early-return and non-launching. No new runner action is necessary for the minimal design; a UI/CLI assessment action would be an optional separately approved addition with an isolated non-launch branch.

### Explicit semantic change

Today `A02_READY` effectively means combined prerequisites plus approved runner context. Under the proposal, environment readiness and authorized transport are separate states. Any new environment result must be named/documented accordingly and must not reuse a combined READY marker as a launch credential. Internal evaluator output retains strict cardinality, type and error checks; malformed/extra results deny. Successful helper output must still be zero objects.

This changes the supported assessment contract and requires approval. It does **not** permit Run to omit its operator frame or weaken any identity, policy, provenance or request check.

## 5. Security invariants and threat model

1. Assessment is read-only and has no reachable process-creation path. Its success creates no authority, state transition or cached permit.
2. The only supported launch sink is reached through a full freshly evaluated gate and genuine operator transport authorization. Direct public Run from a standalone assessment caller remains refused.
3. Exact SID, pinned host/module/source paths, helper bodies, policy checks and command origins remain enforced. Missing, unreadable, unknown or malformed facts deny.
4. Actual caller context is assessed synchronously; no replacement runspace or async inheritance assumption. If a host cannot support the nested assessment reliably, both relevant operations fail closed.
5. No overrides, trusted callbacks, assessment-result arguments, synthetic identity or fabricated operator confirmation in production APIs.
6. Assessment cannot verify Linux metadata. Run preserves explicit user policy and future runtime identity checks; A03 stays blocked without independent containment evidence.
7. Public diagnostics contain safe categories only; no raw ErrorRecord, environment secrets, policy dumps, credentials or terminal bytes. Historical artifacts remain historical.

Threats addressed: accidental direct API calls omitting prerequisites, accidental launch from an assessment path, stale-assessment reuse, command/helper shadowing, malformed assessment output, unsupported host/runspace and missing operator transport intent.

Trust assumptions: the reviewed installed local host/source and actual ADMIN process are trusted. The design is not a sandbox against malicious ADMIN, arbitrary code in the same process, reflection or deliberate replacement of the trusted harness. A local API cannot prove that an invocation was authorized in this chat or prevent an ADMIN from independently starting WSL. These limits must be documented rather than hidden behind frame checks.

## 6. Bypass and residual-risk analysis

| Risk | Required treatment | Residual boundary |
|---|---|---|
| Assessment report reused as permit | Run has no result/token input; reevaluates internally at both gates | Informational output never authenticates launch |
| Direct Run after assessment | Requires real runner action, matching user and real confirmation again | Same-process hostile ADMIN outside model |
| Forged frames / fixture renamed as runner | Do not alter frame predicate or expected path for acceptance; validate the actual approved runner and trusted source | Path alone is not content authenticity; current runner lacks a pinned content hash |
| Mutable source paths | Retain no-reparse checks and pinned Handoff file/body; fail on known provenance change | Other B5 sources have path/reparse checks, not complete content/custody attestation. Additional manifest/ACL/hash design requires separate scope |
| TOCTOU | Fresh full gate adjacent to Start; avoid assessment caches; keep synchronous boundary | Signature/ACL/path checks and OS process creation are not atomic pinning |
| Command shadowing | Resolve/validate fixed cmdlet/helper origins; bind inspected command references where supported; deny shadowed commands | Helper-internal dynamic resolution and concurrent same-process mutation need review/testing; directory membership is narrower than full assembly authenticity |
| Current diagnostic preferences | Assess actual runspace/helper context and verify compatibility | Module-local preference scopes must not conceal disallowed caller preferences; test both. If necessary, add explicit current-caller preference checks in the future patch, not a default-runspace probe |
| Cache-managed pwsh | Retain exact current pinned path; require fresh host and approved revision | Cache update/eviction may break contract. No PATH fallback. Stable-host replacement needs explicit approval/provenance review |
| Logging inspection | Preserve all sixteen source-defined policy locations and helper checks; unknown/unreadable denies | Not a guarantee of zero tracing/transcription by other host/security components |
| Call-frame inference | Treat it as supported invocation intent, not a signed approval | Stronger durable authorization mechanism is not part of this minimal proposal |
| Native signature verification | Keep fixed-target verification and no installers/process launch | Platform trust-provider checks may perform network retrieval depending on configuration. An offline execution plan must prove/cache an acceptable non-network validation path or block; do not disable revocation silently |

The last risk affects future offline acceptance: using a signature API is not by itself proof of zero network traffic. No signature check was executed by this design task. If the no-network constraint cannot be honored by existing API behavior, report BLOCKED and seek a reviewed verification plan rather than altering trust settings.

## 7. Migration plan — not executed

1. Approve the contract split and exact source/test scope. Review the informational result shape and ensure it cannot be supplied to Run. Keep genuine runner authorization solely on launch.
2. In B5WslTransport.cs, extract the environment evaluator from the combined assessment, moving all signature/owner checks into that evaluator. Add the read-only public assessment wrapper; keep public Run and both complete gates. Keep fixed helper pin/body checks and Handoff.psm1 unchanged.
3. In b5-wsl-tests.ps1, preserve Preview and runtime actions; adjust only revision/contract integration as necessary. Do not add an implicit launch or confirmation to the read-only path. Use a fresh type/host to avoid stale loaded classes.
4. Add isolated offline tests and a non-launching assessment fixture under separately approved new-file scope. All source-copy tests replace the native Start sink unconditionally before compilation; never expose fake sinks in the production API. Retain actual identity and actual evaluator for eligible ADMIN assessment tests.
5. Run authorized offline compilation/negative tests, then actual ADMIN read-only assessment. Record operator/context prerequisites and named evidence, not target pass counts. Keep historical results untouched.
6. Do not attempt a complete positive launch gate via forged runner frame. Full launch authorization/runtime evidence remains separately gated. Resolve A03 and obtain explicit bounded WSL approval before any real transport test.

Optional source-integrity hardening, a stable pwsh migration, extra runner assessment UI or a stronger authorization mechanism must be reviewed as explicit additions; none is silently included or implemented here.

## 8. Proposed acceptance matrix

All criteria below are future requirements, not results from this report.

| ID | Acceptance criterion | Safe evidence / blocking condition |
|---|---|---|
| R01 | Actual ADMIN assessment runs from genuine approved host/runspace without a Preflight/Test frame | Future real ADMIN read-only invocation; wrong/missing identity/context blocks |
| R02 | All environment/helper/policy/signature/owner checks complete, and result remains informational | Per-check categorical observations; network-free signature path must be established |
| R03 | Test-HandoffPolicy emits zero success objects; evaluator returns exactly its documented shape | Actual eligible-host capture; extra output/errors deny, no suppression to obtain a pass |
| R04 | Assessment has no process creation, transport calls, synthetic scope or secret generation | Source/API reachability review plus isolated launch counters; zero real process starts |
| R05 | Passing assessment followed by standalone copied Run cannot authorize launch | Actual identity/evaluator retained; absent real frame must deny with zero fake-sink calls |
| R06 | Fabricated/stale reports or caller results cannot be given to Run | API shape/type checks and negative tests; no overload accepting assessment permits |
| R07 | Wrong SID, host/path, runspace, policy, command/helper origin or malformed output denies | Actual in-process negative/context cases where safe; simulated metadata labeled synthetic |
| R08 | Explicit user validation and genuine operator intent still mandatory for every launch route | Pure request tests and standalone refusal; real authorized frame acceptance remains separately scoped |
| R09 | Complete launch-time environment/authorization checks precede the sole Start without await | Instrumented source copy and control-flow tests; fake frame cannot count as real authorization |
| R10 | Environment changes between assessment and launch cannot reuse a prior verdict | Isolated race/change models; no real policy edits. Underlying OS TOCTOU still disclosed |
| R11 | Current-runspace diagnostics and module preferences cannot mask each other | Synthetic in-process preference-scope tests, restoring test state; no registry/policy changes |
| R12 | Preview stays non-launching and cannot authorize transport | Genuine Preview observations after authorization; no gate/Start reachable |
| R13 | Fresh real authorized runner launch uses expected executable/distro/user/streams and observed child identity | **BLOCKED offline**; separately approved WSL/runtime evidence |
| R14 | Timeout/cancel/flood/descendant cleanup independently verified | **A03 BLOCKED**; no Windows-kill inference or broad Linux cleanup |

The newly permitted positive offline result is **environment assessment acceptance**, not permission to reach a launch sink. A full copied-Run positive sink test with genuine runner authorization remains blocked under the current no-Preflight/Test restrictions. A generic counting-sink positive control can establish wiring only if explicitly labeled synthetic; it cannot establish operator authorization.

Original B5 groups: group 16 gains genuine non-launching prerequisite evidence after approval; groups 14/15/17 gain only relevant offline source/negative evidence. Group 1's actual Linux identity and groups 2–12's transport behavior require runtime evidence. Group 13 remains explicitly BLOCKED. Group 18's B2/B3/B4 regressions are separate and not rerun by assessment. No subset closes B5.

## 9. Explicit changes requiring operator approval

- Adopt the assessment-versus-launch contract split and new informational result/API semantics.
- Edit B5WslTransport.cs to extract the evaluator/add public read-only assessment while retaining both launch gates; adjust runner revision/integration only within named scope.
- Create isolated offline tests and non-launching fixture files; execute compilation/synthetic tests under the separately authorized offline scope.
- Execute actual ADMIN read-only assessment, including a reviewed no-network signature-validation plan and helper/preference-origin checks.
- Any additional source manifest/hash/custody enforcement, host-path migration, optional runner assessment action or stronger authorization design.
- Separately review/approve A03 work, explicit Linux-user identity preflight and each bounded runtime scenario before WSL execution. Assessment approval does not authorize these.

No approval here permits fixture execution, existing-source changes, WSL, PostgreSQL/psql, HBA, credentials, registry/logging policy changes, services, installations, n8n, frontend or deployment. No approval question is issued because this task requires stopping with a concrete report.

## 10. Evidence status and stop

Only source/document review executed. Tests/acceptance assertions executed: **0**. No A02, A03 or B5 PASS is claimed. A02 contract redesign is proposed; current positive acceptance remains unresolved; A03 is BLOCKED.

AGENT LEARNINGS APPLIED: LEARN-001/002/006 — distinguish source design, operator reports, historical synthetic results and blocked runtime proof; LEARN-004 — propose reuse of installed APIs without installation. No agent-rule edit or new learning claimed.

**STOP — report only; proposal not implemented.**

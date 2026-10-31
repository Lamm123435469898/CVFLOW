# TASK023F.3 — B5 offline feasibility spike

2026-10-03, Asia/Bangkok. **A02: conditionally feasible with existing installed APIs; approved-host security integration not fully verified. A03: BLOCKED for complete independently verified containment.** No implementation or B5 completion claimed. This report is the only new file; existing B5/B2/B3/B4 source and evidence remain untouched.

## Sources and execution boundary

Reviewed `D:\CVFlow\docs\agent\task023f3_canonical_status.md`, `task023f3_b5_remediation_proposal.md`; original B5 specification `C:\Users\ADMIN\.codex\attachments\010bae07-ed35-424c-83cf-b3d4e0cca363\Pasted text.txt` §6 and ownership/resource requirements; current B5WslTransport.cs, b5-wsl-tests.ps1 and Handoff.psm1 under `D:\CVFlow\scratch\task023f3-credential-handoff`; implementation rules and learnings under docs\agent and architecture under docs\source-of-truth.

Only existing Windows PowerShell host, reflection, source inspection and in-memory C# compilation/runspace probes were used. No probe started an external child process. Tool commands themselves run in the existing tool-managed PowerShell host; no WSL, Linux, psql, PostgreSQL, network probe, service, installer or credential operation was invoked. No real policy/provenance check was represented as an approved ADMIN result. No Linux platform support was queried.

## Fresh evidence: PowerShell/.NET

Observed installed host: PowerShell 7.6.5 Core, .NET 10.0.11, 64-bit-host requirement retained. Executable `C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe`; SMA assembly alongside it, `System.Management.Automation.dll`. This is the current tool host, not proof of an independently authenticated ADMIN session or approved binary provenance.

Reflection confirmed public APIs:

- PowerShell.Create(RunspaceMode), Create(Runspace), Create(InitialSessionState), and parameterless Create.
- Runspace.DefaultRunspace, InstanceId, SessionStateProxy and RunspaceAvailability.
- PowerShell.AddCommand(CommandInfo), as well as string overloads; command metadata includes Module, ModuleName, Source and CommandType.
- Signature metadata includes Status, SignerCertificate and Path; installed registry and FileSecurity.GetAccessRules APIs are available. API presence is not execution of signature/ACL validation.

Synthetic in-process observations:

| Probe | Actual result | Meaning |
|---|---|---|
| C# invokes PowerShell.Create(CurrentRunspace), fixed script, synthetic session marker and DebugPreference | One result, Errors=False; correct marker and SilentlyContinue observed | Nested pipeline can assess actual active caller runspace synchronously in this host |
| C# reads SessionStateProxy during that active invocation | PSInvalidOperationException | Do not use this route to read live session state while its pipeline is active |
| PowerShell scriptblock scheduled on a worker thread | Task failed: no runspace available | PowerShell scriptblocks are not valid arbitrary worker callbacks without context; this failed exploratory attempt launched nothing |
| Pure C# Task.Run checks DefaultRunspace | NO_RUNSPACE | Do not rely on inherited runspace in asynchronous transport continuations |
| New independent runspace queried for caller's synthetic marker | Present=False; Value=NULL | Separate default runspace does not prove caller context |

The three explicit boolean assertions yielded **2 PASS / 1 FAIL**. The failed assertion incorrectly inferred marker presence from pipeline result count: an undefined variable can yield a null result object. A follow-up diagnostic confirmed absence by variable existence/value, with a nonterminating missing-variable error recorded (Errors=True). This was a probe-assertion defect, not evidence of context leakage. No historical test artifact was changed and no fabricated corrected suite count is reported. Other observations above are exploratory API evidence, not extra passing assertions.

## A02 — feasibility and smallest safe choice

**Recommendation: internal C# gate with synchronous current-runspace assessment, preserving existing PowerShell semantics.** This uses installed SMA and avoids rebuilding certificate/provenance logic unnecessarily. The gate is owned by C#, but its host assessment can use the existing PowerShell APIs. Pure native C# is larger and cannot independently infer active PowerShell preferences merely from registry policy.

Current source has one public Run entry and one private Execute Start sink. Run currently checks SID/input/deadlines/dummy/executable presence; the runner additionally checks Handoff policy, fixed source/no reparse, valid Microsoft Authenticode, TrustedInstaller owner and user confirmation. Those extra checks must be inseparable from supported Run calls.

Minimal supported contract:

1. Internal AssertLaunchPrerequisites executes inside Run before any asynchronous work, process creation or dummy submission. It obtains intrinsic DefaultRunspace and current Windows identity; missing/unsupported context fails closed. No caller-supplied policy result, callback, expected SID, executable path or “verified” token.
2. Use a fixed nested pipeline bound to the actual caller runspace, not a new default runspace. Require known runtime and fixed ADMIN SID `S-1-5-21-1092538559-2466953273-3291896789-1002`. Do not call arbitrary dynamic strings supplied by the caller.
3. Evaluate the existing policy semantics: both HKLM/HKCU WindowsPowerShell/PowerShellCore keys and current Debug/Verbose preferences; preserve errors as denial. Source helper Get-HandoffPolicy initializes missing policy settings false; preserve that established absent-key semantics, while unreadable/malformed assessments must not silently become false.
4. Preserve exact wsl.exe/source path, reparse, owner and Authenticode checks; explicit Ubuntu-24.04/user and fixed Python/env arguments; ordinary-user confirmation plus fresh observed Linux UID/GID; private synthetic scope ACL check. The operator confirmation is inherently an attestation, not a machine-proof of ordinary-user suitability. Keep separate identity/suitability preflight before releasing scenario input.
5. Do not resolve assessment helpers by bare function names. Verify exact module file path and reviewed implementation origin, use bound CommandInfo/module-qualified commands where appropriate, and reject shadowed/replaced helpers. CommandInfo APIs exist, but helper-origin validation was not implemented/tested here. A trusted-source fixed assessment block is preferable to accepting a hashtable furnished by Run's caller.
6. Complete host/runspace checks synchronously; keep later Start on that validated thread or explicitly return to the same approved runspace/thread for a fresh assessment. The current ConfigureAwait(false) transport means re-running a nested runspace gate in arbitrary continuations is unsafe. Never reuse a caller-forgeable cached result as the solution. Path/SID checks adjacent to Start remain mandatory.
7. Runner delegates to the gate; Preview remains non-launching. Direct Run in a host without assessment context denies. No test hooks in public operational methods.

### Comparison

| Option | Advantages | Remaining cost/risk | Verdict |
|---|---|---|---|
| C# gate with fixed current-runspace assessment | Existing installed API; actual preferences observed; reuse trusted PowerShell signature/ACL functionality | Module/helper origin, nested-context constraints, malformed result tests and trusted host review | Smallest recommended option, conditional |
| Entirely native C# checks | SID/registry/path/DACL APIs available; fewer PowerShell command-resolution concerns | Native Authenticode/chain behavior and certificate checks must be replicated; actual host diagnostic/transcript state still needs assessment | More complexity without eliminating host-context dependency |
| Accept policy dictionary/boolean/token from caller | Easy plumbing | Recreates A02 bypass | Reject |
| Assess in a new default runspace or async worker | Avoids active-pipeline conflicts | Loses actual caller state; false assurance | Reject |

Trust limit: an ADMIN able to replace source, mutate the runspace or use reflection is not confined by a local C# method. DefaultRunspace is not an unforgeable host identity primitive. The achievable guarantee is non-bypassable checks through the supported API under trusted installed source/host; a hostile same-process caller cannot be comprehensively constrained by this design. If “cannot accept caller-forged results” is intended to require defense against malicious ADMIN-run code itself, **that stronger requirement is BLOCKED**, not solved by nested pipelines.

Current probe establishes API feasibility only. Actual ADMIN identity, signature/owner checks, helper-origin enforcement, repeated assessment at launch, and failure behavior are not verified. Manual transcription, host tracing/security agents and atomic file replacement remain logging/provenance limits. No zero-exposure claim.

## A03 — compare containment options

Original group 13 explicitly allows **Linux descendant-process containment or BLOCKED if safe cleanup cannot be established**. It does not demand an elaborate watcher architecture to manufacture a PASS. Groups 10–12 require safe timeout/cancellation cleanup; Windows wsl.exe exit is insufficient. Original spec prohibits process-list inspection and authorizes only proven test-owned targets.

| Option | Ownership and reuse | Crash/timeout/flood behavior | Offline conclusion |
|---|---|---|---|
| Current single emulator, no descendants, own alarm | No independent exit confirmation | Windows kill/self-alarm does not establish Linux death | Simplest existing graph, remains group 13 BLOCKED |
| One supervisor with fixed direct children | Child-creation return/parent wait relationship; pidfd can give stable references | Bounded independent pumps/control can survive worker flood and terminate owned children; supervisor failure loses cleanup authority | Smallest useful enhancement for worker cleanup, not complete containment |
| Supervisor plus verifier | Could transfer stable child references over anonymous socketpair/SCM_RIGHTS | Separate verifier can observe/clean children if supervisor fails, if its independent output/liveness path works | Added routing/root-lifetime problem unresolved; do not select by default |
| Linux parent-death signal | Ties process behavior to parent lifetime, not complete independent evidence | Threads/parent races/reparenting and descendants matter; not standard Python API alone | Additional complexity; not sufficient closure |
| Process groups/session plus group kill | Numeric group identity can outlive/reuse membership; membership not independently proven | Broad targets conflict with original ownership rule | Reject as cleanup shortcut |
| Subreaper | Allows waiting for certain reparented descendants | Does not prevent escape or guarantee cleanup after supervisor dies | Not containment by itself |
| Existing delegated cgroup scope with kernel membership/kill controls | Potential stronger scope if delegation and ownership already established | Could contain the graph across supervisor failure | Availability/permissions/kernel/interface not inspected; creating/configuring scope not authorized; BLOCKED |
| Windows job/process-tree termination | Windows ownership only | Does not prove lifetime of WSL Linux processes | Reject as Linux containment proof |

Linux API semantics above are design-level platform knowledge, not observations of this WSL distro/kernel/Python. No online documentation was fetched because this task allows offline verification only. Before adopting an API, corroborate it with installed official headers/documentation and approved platform preflight. Python pidfd_open, signal.pidfd_send_signal, anonymous socketpair/sendmsg/SCM_RIGHTS and kernel support are **not verified in Linux** here. Windows API availability cannot establish them.

### Minimum safe graph and independent channel

Recommend avoiding a supervisor-plus-verifier implementation now. First keep the existing no-descendant emulator and the honest group 13 BLOCKED state. If approved to improve bounded worker cleanup, use **one fixed supervisor plus one direct emulator worker**; add at most one direct harmless sleeper solely for an explicitly approved descendant fixture. No arbitrary worker path, shell, worker-created grandchildren or general-purpose launcher.

Supervisor creates the exact child, holds its direct-parent relationship and stable pidfd before releasing a start barrier, checks nonce-bound own-process UID/GID, and uses bounded TERM/KILL on held references only, followed by independent wait/exit readiness. If stable reference acquisition fails, do not release work; reap only that proven direct child. Never discover/signal a target from a printed arbitrary PID or unrelated /proc scan. PID reuse invalidates numeric-PID-only signal approaches.

For this graph, anonymous pipes and socketpair can carry separate scenario and supervisor control data without public sockets or filesystem rendezvous. This is **independent worker observation by its parent**, not independent verification of the parent's own lifetime. Scenario EOF must not close the cleanup channel; stream floods must not block control handling; deadline/heartbeat/error must stop input and execute cleanup. A worker completion marker and successful wait need separate outcome fields; UNKNOWN after possible submission remains UNKNOWN.

A forked observer can inherit an anonymous channel without public sockets, but proving its independent Windows-facing exit evidence after supervisor death needs a reviewed descriptor topology: inherited output handles must not be shared with untrusted/flooding workers, and verifier/root exits must themselves be observed. Separately launching a verifier through WSL would need an authenticated private rendezvous; two separate WSL stdin/stdout sets do not automatically provide SCM_RIGHTS transfer. Neither topology has been demonstrated offline. Nonce matching alone does not supply stable process ownership.

Consequently **no compared approach currently satisfies full independent Linux containment**, especially supervisor/verifier crash or lost proof. A supervisor's bounded own-child wait is valuable but cannot close group 13 by claiming its own death. Simultaneous watcher failure, escaped/untracked children, permission errors or absent final cleanup evidence remain BLOCKED. No privileged kill, broad enumeration, shutdown or restart is a permitted fallback.

## Original acceptance-group disposition

| Groups | Feasibility effect / required evidence |
|---|---|
| 1 | Explicit ordinary user/SID and fresh Linux identity remain operator prerequisites, not offline proof |
| 2–5 | Existing stream/prompt handling can be retained; supervisor plumbing must preserve distinct streams and partial non-newline prompts; actual WSL tests required |
| 6 | Scenario stdin EOF must be separate from supervisor cleanup control |
| 7–9 | Strict unexpected-output parser, bounded queues/flood and Unicode behavior need real transport evidence; model checks are narrower |
| 10–12 | Timeout before input, UNKNOWN after second input and cancellation must preserve bounded owned cleanup; no full PASS while Linux cleanup uncertain |
| 13 | BLOCKED; original explicitly permits this outcome. No containment runtime capability established |
| 14–15 | No sensitive argv/persistence; preserve sanitized environment and disposable synthetic scope; no credential operation in spike |
| 16 | Shared gate API route feasible; approved identity/provenance/logging/ACL integration and negative bypass tests still required |
| 17 | No prohibited clients/services; proposed supervisor has exact allowlisted ownership APIs only |
| 18 | Historical B2/B3/B4 results unchanged; fresh regressions require separate authorized invocation |

## Minimal proposed source changes

After explicit source authorization, under `D:\CVFlow\scratch\task023f3-credential-handoff\`:

- B5WslTransport.cs: add internal synchronous shared gate and strict intrinsic host assessment; remove insufficient old contract or make it deny without required inputs; preserve fixed SID/user/path/arguments. Restructure launch timing so the complete gate precedes each Start in the approved context.
- b5-wsl-tests.ps1: delegate checks, preserve Preview/user attestation, require IdentityVerified for isatty assertions, use fresh host to avoid stale loaded types; retain blocked exit semantics.
- Isolated new offline gate tests: actual nested-context assessment, helper shadowing/replacement, malformed result, wrong SID, unsupported host, async/no-context denial, provenance/policy failures; no real Start. Preserve historical evidence files.
- **Do not implement a verifier/supervisor yet.** If a limited supervisor patch is separately approved, add one fixed standard-library supervisor and narrowly adapt emulator/runner/tests; label supervisor-failure containment BLOCKED. Full topology requires another concrete review before implementation.

Preserve Handoff.psm1/B2/B3/B4. If reuse needs modifying them or installing assemblies, stop for expanded scope. Do not widen API/source access solely to obtain passing tests.

## Required approvals and unresolved blockers

Current scope permits only this report and in-process feasibility checks. Next source approval must name the gate/runner/new offline tests; it does not authorize WSL execution. An ADMIN-context metadata/policy/provenance review and explicit ordinary Linux-user suitability approval are separate from subsequent harmless WSL transport tests. Linux capability/owned-handle inspection requires separate WSL authorization, no default user or installations.

Before group 13 testing: approve a concrete ownership graph, independent proof route, deadlines and failure/recovery boundary. Supervisor-crash/flood/cancel tests must not proceed merely because a watcher is proposed. If ordinary-user containment remains impossible, retain BLOCKED rather than changing security policy or elevating.

Unresolved: helper origin and trusted-host boundary; busy/nested host compatibility beyond this host; actual approved ADMIN context; path/provenance races and tracing limits; existing Linux pidfd/channel/delegation capabilities; supervisor/verifier final exit proof and crash containment. No PostgreSQL, role/password/HBA, DB-writing regression, vault, n8n or live integration authority follows from any of these approvals.

AGENT LEARNINGS APPLIED: LEARN-001/002/006 — report exploratory failures, narrow API success and unverified Linux assumptions separately; LEARN-004 — installed tools only. NEW LEARNING CANDIDATE: a synthetic runspace probe incorrectly treated result count as variable presence; null result objects require explicit value/existence checks. No learning file modified.

**STOP. A02 API feasibility is conditional; A03 remains BLOCKED. No implementation or B5 completion.**

# TASK023F.3 — B5 remediation proposal

2026-10-03 (Asia/Bangkok). **Offline proposal only. A02 patch not applied; A03 containment remains BLOCKED. B5 transport is NOT VERIFIED.** Only this report is created. No existing implementation, evidence or configuration is changed; no WSL, Linux, database or synthetic transport execution occurred.

## Authority and evidence

Original authority: `C:\Users\ADMIN\.codex\attachments\010bae07-ed35-424c-83cf-b3d4e0cca363\Pasted text.txt`, “PHASE B5: WINDOWS-TO-WSL TRANSPORT VERIFICATION,” especially §§3–9 and the 18 acceptance groups in §6. The later user offline-resume instruction narrows execution authority and requires an explicitly verified ordinary Linux user. Neither that instruction nor this proposal authorizes WSL execution now.

Reviewed `D:\CVFlow\docs\agent\task023f3_canonical_status.md`, `task023f3_b5_wsl_transport_review.md`, `overnight\b5_preparation.md`; master prompt, implementation rules and agent learnings under `D:\CVFlow\docs\agent`; architecture under `D:\CVFlow\docs\source-of-truth\ARCHITECTURE.md`. Read current launcher, runner, emulator and relevant existing Handoff.psm1 policy helpers. No new business rule, database privilege or task-phase definition is introduced.

Relevant learnings: LEARN-001/002/006 require distinguishing source review, historical assertions and actual runtime evidence; LEARN-004 requires reusing installed tools. No rule file is edited.

### Callable entry points and launch sites

| Source / location | Callable path | Present controls / consequence |
|---|---|---|
| `D:\CVFlow\scratch\task023f3-credential-handoff\B5WslTransport.cs:27` | public VerifyOperator() | Fixed Windows ADMIN SID check; no process creation |
| Same file, line 31 | public ValidateInput(user,mode,uid,gid) | Username/mode/identity shape checks; no process creation |
| Same file, line 38 | public Run(...) | Public synchronous launch entry; SID, input, deadlines, dummy shape, executable existence; calls private Execute |
| Same file, line 77 | private async Execute(...) | Builds fixed WSL ArgumentList, clears child environment, streams protocol; only actual process.Start at line 98; repeats SID only |
| `D:\CVFlow\scratch\task023f3-credential-handoff\b5-wsl-tests.ps1:16` | Assert-FixedPrerequisites | Additional host/policy/path/provenance/user checks; does not itself launch |
| Runner, Action=Preview | Top-level script | Early categorical output/exit; no import, compilation or WSL launch |
| Runner, Action=Preflight | Run(...,Identity,...) at line 51 | CLI gates, then identity-only launch; no dummy generation |
| Runner, Action=Test | Identity Run at line 51, scenario Run at line 64 | CLI gates before each; scope/dummy created after identity preflight |

Run is the only public C# launch method. Public Result fields/constants and validation helpers do not launch. Execute is private; reflection/source replacement by the same trusted operator is not a security boundary this harness can enforce. There are two script call sites, one private production launch sink, and no alternative shell start in these files.

**A02 confirmed by source:** Run's direct caller does not encounter the CLI's logging/policy, source/reparse, Microsoft signature/TrustedInstaller and ordinary-user-confirmation checks. Fixed SID remains enforced: this is a prerequisite bypass by an eligible caller, not SID bypass or an observed remote exploit.

**A03 confirmed by source:** Result.LinuxCleanupVerified is always false. Finally kills/waits the Windows child, not independently identified Linux descendants. Emulator has no child creation and an eight-second self-alarm; neither is independent death evidence. Existing isatty assertion can pass its default false fields without IdentityVerified, which must be corrected in proposed tests.

Historical 21 offline passes and B2/B3/B4 synthetic passes are unchanged historical evidence. They do not prove either remediation or Linux transport.

## A02 — one non-optional launch gate

Propose one internal **AssertLaunchPrerequisites** operation owned by WslTransport. Both public Run entry and the sole Start sink must call it. PowerShell delegates to that operation rather than holding a second, weaker/stronger implementation. Private Execute still repeats the gate immediately before Start; any future verifier/supervisor launch must use that same sink. Gate failures are categorical and launch count stays zero. Preview remains non-launching.

The public API must not accept a caller's policy dictionary, verified=true, gate callback, expected SID, executable path, distro, arbitrary source path or cached gate token. Remove/reject any overload retaining the old insufficient contract. UID/GID supplied by a caller are expected values, never proof. A private immutable launch request may carry explicit user/mode/deadlines and suitability confirmation, but only internal runtime checks establish observed identity.

Gate requirements:

1. Exact fixed ADMIN SID `S-1-5-21-1092538559-2466953273-3291896789-1002`; Windows, approved 64-bit PowerShell 7+ host. No sandbox SID exception or elevation.
2. Exact installed `C:\Windows\System32\wsl.exe`, Microsoft Authenticode validity, TrustedInstaller owner and no reparse ancestors. No PATH lookup, Sysnative fallback, copied executable or caller-selected path. Preserve ArgumentList, explicit Ubuntu-24.04/-u/--exec, fixed env/Python paths, redirects and no shell.
3. Exact authorized source root and no reparse sources/ancestors; verify required source/module presence and approved integrity/provenance before import/launch. Read DACL/owner metadata only; never request SACL or modify ACL. Distinguish existing executable/source checks from the stricter private disposable-scope ACL gate used by B2.
4. Preserve the existing Handoff policy evaluation: both WindowsPowerShell/PowerShellCore HKLM/HKCU transcription/module/script-block settings and current diagnostic preferences. Missing/error/unknown assessment blocks. Preserve synthetic scope ACL validation before scenario input. Do not relax checks merely because data is dummy.
5. Explicit syntactically allowed existing Linux username, root/postgres rejection, explicit operator suitability confirmation. Keep UID/GID threshold and fresh own-process identity equality. Nobody gets no exemption. Numeric IDs and confirmation alone cannot prove ordinary-user suitability; require the separately approved operator identity preflight and documented suitability assessment before scenario execution. Do not enumerate groups, account files or environment secrets implicitly.
6. No dummy input before observed identity, ready/ownership frame and gate success. Bounded deadlines and whitelisted mode; child environment sanitization preserved without reading credential contents. No sensitive output/raw exception serialization.

### Supported-host implementation choice and limits

Minimal recommended approach: retain the existing PowerShell policy/provenance helpers as the authoritative assessment implementation, invoked synchronously **inside the C# gate** through the approved current PowerShell runspace, using a fixed internal assessment script and exact verified module/command origin. The C# gate validates intrinsic host/runspace availability and origin itself and consumes only a strict categorical result. It must not accept an assessment result supplied by its caller or resolve a shadowed command from the session. A public Run call from a host without a verifiable approved runspace refuses before Start.

Existing System.Management.Automation from the installed PowerShell host may be referenced; no package installation. The exact nested-pipeline API, busy-runspace behavior, module loading/origin verification and access to actual current logging preferences require an offline compatibility spike after source authorization. Do not use a newly created default runspace as evidence of the caller's logging state. If a secure intrinsic host assessment cannot be implemented, **A02 remains BLOCKED**, rather than accepting a boolean attestation or skipping logging checks.

A native C# gate is an alternative only if it faithfully reproduces policy/provenance checks and can evaluate the actual host context; it is a larger patch and not selected automatically. Manual transcripts, ETW/security software and administrative tracing are not exhaustively detectable by the existing helper. Require operator logging review; do not claim zero exposure. Approved same-user code can alter memory/source or invoke reflection; the claimed boundary is the supported API under trusted installed source, not a sandbox against hostile ADMIN.

Immediately repeated path/provenance checks reduce replacement races but do not make check-to-CreateProcess atomic. Writable source/mapped-drive provenance, hot-reloaded module/type reuse and executable replacement assumptions must be reviewed. A stale already-loaded type is not automatically upgraded by Add-Type; operator testing must use a fresh approved host.

## A03 — ownership-limited supervisor design

### Proposed bounded process graph

Add a fixed standard-library Linux supervisor, launched through the shared gate and exact Python path. It creates only the reviewed emulator worker and, for the specific descendant fixture, one fixed harmless sleeper. Prefer both as **direct children of the supervisor**, never arbitrary shell commands or worker-created untracked grandchildren. This graph demonstrates test-created descendant cleanup relative to the launched supervisor; it does not promise containment of arbitrary programs.

Supervisor owns independent pipes to workers, bounded protocol pumps and a separate small control channel to Windows. Child scenario output cannot impersonate supervisor control frames. Preserve non-newline stdout/stderr behavior and stream attribution; supervisor framing must not merge streams or conceal output flood. Windows and supervisor must enforce quotas independently so a stopped Windows reader cannot strand a blocked writer. EOF, heartbeat loss, CANCEL, local deadline or protocol rejection triggers supervisor cleanup without waiting for an output queue to drain. Cleanup control input remains available after scenario stdin EOF.

Before any child is allowed to run its scenario:

- supervisor records the PID returned by its own child-creation API, exact effective UID/GID and run-bound nonce;
- acquire a Linux pidfd for that direct child while it remains stopped on an internal start barrier; capability failure aborts and reaps the inert direct child without releasing work;
- establish the own-child relationship using the child handle/direct parent wait relationship and a nonce-bound identity handshake, not a caller-selected PID;
- retain pidfds until final cleanup. Numeric PID/start time alone is not permission to signal because PID reuse races remain;
- forbid fork/exec beyond the fixed reviewed graph; do not accept arbitrary worker paths, signal targets or commands. Missing Python/kernel pidfd functionality is BLOCKED, no installation or numeric-PID kill fallback.

On cancellation/deadline/error, stop forwarding dummy input and signal only held child pidfds using installed Python's supported pidfd signal interface. Apply bounded TERM grace, then KILL only to that same held process reference. Reap direct children with waitpid and verify pidfd exit readiness. A signal sent, missing output, self-alarm or Windows exit alone is not cleanup proof. Drain/close streams within limits; report only run-bound categorical child identities/status, counts and cleanup observations. Never scan `/proc`, run ps/pgrep, signal a process group or access unrelated process metadata.

This is independent of the emulator's assertion about itself: the supervisor creates, observes and reaps its children. It is **not** fully independent verification of the supervisor's own lifetime.

### Independent verification and the remaining root-process gap

For group 13 closure, propose a second fixed verifier process under the same explicit ordinary user, also launched through the shared gate. Before releasing scenario work, it must obtain stable pidfds for the supervisor and the complete closed set of test-created children through a reviewed ownership handshake. Transfer child pidfds over an anonymous Unix socketpair with standard-library SCM_RIGHTS where supported; do not use a public socket pathname or PID discovered from unrelated process enumeration. Its authority comes from the pre-established test-owned creation/channel chain, not a PID printed by arbitrary output. Same-user adversarial interference is outside the benign fixture model and must be disclosed.

Exact topology and Windows-to-verifier connection routing are **unresolved**: a verifier forked by the supervisor can observe its parent but still needs an independent bounded output/confirmation route if the supervisor dies. A separately launched WSL verifier needs a safe rendezvous that proves ownership without public files or unrelated process lookup. Neither may be hand-waved as already available. Receiving a nonce and PID alone is insufficient stable ownership proof. Specify this route in a further design review before implementation/execution.

The verifier must independently observe held pidfd exit states and report only authenticated run-bound cleanup results. If supervisor dies, verifier may terminate only its already-established child pidfds; without those references, it must report BLOCKED, never improvise a search/kill. Unknown extra descendants, absent final ownership frame, missing verifier response, verifier death or unproven channel origin all block cleanup closure.

Supervisor+verifier does not create a universal containment guarantee: simultaneous death, kernel failure or an untracked escape cannot be remedied by adding watchers indefinitely. Reliable outer containment might need a preexisting operator-approved unprivileged cgroup/subreaper arrangement, but availability is not inspected and setup is not authorized here. Do not introduce cgroup configuration, privileges or service changes as part of this minimal patch. If the closed graph and independent exit proof cannot be established under existing ordinary-user capabilities, **retain group 13 and relevant negative tests BLOCKED**.

Windows finalization must preserve separate ProtocolStatus, WindowsCleanupStatus and LinuxCleanupStatus. LinuxCleanupVerified=true requires complete independently observed evidence; never infer it from marker/exit 0. Possible submission followed by timeout remains UNKNOWN regardless of successful cleanup. A cleanup failure overrides any overall success verdict but must not erase the protocol diagnosis. Bounded reporting ends with BLOCKED when proof is absent; no blind retry or WSL shutdown.

## Minimal future file-by-file patch plan

All paths in this table are under `D:\CVFlow\scratch\task023f3-credential-handoff\`; these are proposed changes, not current authorization.

| File | Minimal planned change / dependency |
|---|---|
| B5WslTransport.cs | Internal shared non-optional gate; reject insufficient old public contract; single gated launch sink; host-policy adapter; separate bounded control/protocol streams and cleanup classifications; no public bypass hook |
| b5-wsl-tests.ps1 | Delegate prerequisite enforcement to shared gate; preserve Preview and explicit user policy; identity-gated isatty assertions; retain exit 20 for blocked/incomplete and exit 1 for genuine assertion failures; fresh-host instruction |
| b5-wsl-emulator.py | Preserve transport semantics; only minimal adaptation for supervisor pipes/start barrier. No arbitrary subprocess or environment inspection |
| NEW b5-linux-supervisor.py | Fixed direct-child graph, bounded pumps/control/heartbeat/deadlines, pidfd ownership and reap evidence; no general command runner |
| NEW b5-linux-verifier.py, only after topology review | Independent stable-reference ownership/exit proof; fixed input schema; no broad process access. Do not create a nominal verifier that merely trusts a supervisor success string |
| test-b5-static.ps1 / b5-static-python.py | Offline syntax, call-graph/negative gate probes, allowlisted ownership APIs; intentionally adapt old “no subprocess” rule only for exact proposed supervisor fixture, keep emulator restricted |
| NEW isolated gate/cleanup model tests | No actual launch sink; synthetic policy/process handles, adversarial transitions and instrumented launch counter. Injection seams internal/test-only and unavailable from operational public API |

Preserve Handoff.psm1 and B2/B3/B4 implementation/evidence. If reuse cannot safely work without modifying Handoff.psm1, stop and request an expanded concrete scope. Do not weaken its ACL checks. New Linux files and expanded AST allowances need explicit source approval. Do not overwrite historical b5-static-results.json with proposal results; future fresh results use a separately authorized new evidence artifact.

## Security invariants

- Every supported launch route reaches the same complete fail-closed gate; zero child starts on denial. No callable privileged/unguarded Start adapter.
- Exact ADMIN, executable, distro, paths and explicit ordinary user; fresh observed identity is required before input and before attributing metadata.
- Ownership originates in fixed process creation and stable handles; only verified test-owned targets may be signaled. No group kill, broad enumeration, sudo, shutdown or restart.
- Runtime bounds apply to protocol, control, aggregate queues, startup, work, heartbeat, cleanup and drain. Cleanup must remain executable after stream overflow or input closure.
- No real secret/vault use, application environment inspection, sensitive argv/file/log output, terminal-input reads or database/service/network clients.
- No global PASS from only selected scenario success; cleanup, prerequisite and evidence uncertainty remains BLOCKED. Do not silently turn fixture setup failure into product validation PASS.

## Proposed tests mapped to original groups

O=offline unit/static or Windows-only isolated probe after authorization; R=actual ADMIN WSL evidence after separate authorization. All tests below are **planned, not executed**. Tests using fake process handles establish logic only.

| ID | Negative/positive test and meaningful assertion | Groups | Evidence |
|---|---|---|---|
| T01 | Direct public Run without approved host assessment, shadowed helper, forged/cached result or alternate overload: denied, actual instrumented launch count zero | 16,17 | O; eligible-host R prerequisite later |
| T02 | Sandbox/incorrect SID, unsupported host/bitness, unknown logging state or enabled logging: deny before input/process start | 16 | O; ADMIN policy refusal later |
| T03 | Invalid signature/owner, reparse ancestor, source substitution/changed source between gate and sink: fail closed; no fallback | 14,16,17 | O simulated; real metadata later |
| T04 | Missing/invalid/root/postgres user, unconfirmed suitability, guessed/mismatched UID/GID, nobody without preflight: no scenario input; absence of WSL identity remains BLOCKED | 1,16 | O input probes; R fresh identity |
| T05 | Missing env/Python/pidfd API or ownership establishment failure: inert fixture stopped/reaped if provably owned; no scenario released; distinguish setup BLOCKED from gate failure | 1,13,17 | O models; R capabilities |
| T06 | Independent streams, verified isatty and categorical tty opens; no input reads; no identity frame must not produce a passing metadata assertion | 1,2,3 | O assertions; R stream/tty |
| T07 | Two non-newline prompts split at every boundary, coalesced frames/flush timing, premature stdout marker: exact state handling | 4,5,7 | O parser; R actual pipes |
| T08 | EOF before first/between/after responses: bounded exit, independent cleanup channel unaffected | 6,12,13 | O model; R |
| T09 | Unexpected stdout/stderr/control frame, wrong nonce or worker-forged cleanup frame: reject, owned cleanup, no forged LinuxCleanupVerified | 7,13 | O parser/model; R |
| T10 | Flood each stream/control queue separately: strict bounded memory; cleanup progresses even when receiver stopped; no raw payload leakage | 3,8,12,13 | O bounds/model; R |
| T11 | Unicode split UTF-8/CRLF/LF and exact ASCII control framing: no corruption or cross-channel confusion | 9,3,5 | O bytes; R |
| T12 | Timeout before first response: correct timeout category, no false submission, each held process observed exited | 10,13 | O model; R |
| T13 | Timeout after second response: UNKNOWN preserved, no automatic retry, independent cleanup proof | 11,13 | O model; R |
| T14 | Cancellation during startup/prompt/write/drain: bounded completion, no deadlock, owned children reaped; no Windows-kill inference | 12,13 | O model; R |
| T15 | Fixed child ignores TERM: held pidfd-only KILL then wait; fake PID-reuse model must never retarget numeric PID | 12,13 | O handles/model; R fixed benign fixture |
| T16 | Supervisor crashes or verifier/control route disappears: proof missing => BLOCKED, never broad kill. Actual crash experiment prohibited until independently reviewed outer cleanup exists | 13,12 | O model; R conditional |
| T17 | Wrong run/foreign PID/untracked child, stale handle, permission error, kill/reap deadline: refuse unauthorized targeting; cleanup unverified => BLOCKED, success never promoted | 13,16 | O models; R only test-owned setup |
| T18 | Synthetic-only argument/output/persistence checks: dummy not in argv/environment/exported streams; scope ACL validated; cleanup removes only owned temporary scope | 14,15,16 | O synthetic; R approved observation |
| T19 | AST/call-site inspection: no database/service/shell/network clients, arbitrary command paths, process enumeration or broad kill; new ownership API allowlist exact | 17,13,14 | O source; R actual fixed arguments |
| T20 | Fresh authorized ADMIN B2/B3/B4 synthetic regressions with independent stdout/stderr/exit status; historical counts not copied | 18,16,15 | Windows-only future separate invocation |

Negative identity tests must not bypass the real gate to reach WSL. Real unsafe ACL/signature fixtures belong in private disposable Windows test directories using DACL-only APIs; do not alter System32, project source ACLs or real credential locations. Simulated provenance failures are not real Authenticode runtime proof. Foreign-process refusal tests use models, never an unrelated live process.

## Offline verification plan

After separately approved source implementation: parse PowerShell without invoking runner; compile C# in memory with existing host assemblies; Python AST/compile without importing Linux modules, executing Linux source or producing bytecode. Inspect all Start sites and API reachability; prove via instrumented internal test sinks that direct Run cannot omit prerequisites. Test denial before Start, before dummy generation and before input writes. Ensure no production API exposes test seams.

Model child-handle lifecycle, EOF/backpressure, cancellation races, stale generation/nonce, TERM/KILL/reap and missing cleanup evidence; test actual bounded parser/queue implementation where possible. Count models as models, not Linux behavior. Use synthetic fixture text only; no credential creation/access. Verify existing B2/B3/B4 and historical evidence preservation using source/evidence hashes only, never secrets or verifiers. Record fresh named assertions and PASS/FAIL/BLOCKED; no target pass count.

Current task performed source/document review only: automated checks executed **0**, transport tests **0**, remediation PASS **0**. Historical 21 offline assertions remain historical; the original 18 runtime groups remain unverified. This report is not a compilation/security test result.

## Future runtime verification and approval boundary

1. Approve a concrete source-only patch scope after resolving host-gate feasibility and containment topology. Compile/inspect offline; do not implement a partial verifier and call A03 fixed.
2. Separately approve ADMIN-context read-only prerequisite/identity preflight: exact host, fixed SID and Ubuntu-24.04, explicit existing ordinary user, installed Python/pidfd availability, own metadata only. Do not infer distro default user or install prerequisites. Unknown suitability blocks.
3. Review actual provenance/logging/identity results and ownership-channel setup. Approve bounded harmless Success/stream scenarios only if cleanup for the complete fixed graph is independently verifiable.
4. Separately approve negative scenarios with explicit mode/time/process limits and reviewed owned cleanup. Execute cancellation/timeout/flood incrementally; retain blocked cases rather than escalating privileges. Supervisor-crash tests require a proved independent recovery boundary first.
5. Capture named group evidence, independent cleanup statuses and sanitized exit classifications; run authorized Windows-only B2/B3/B4 regressions deliberately. B5 VERIFIED requires the original acceptance matrix and disclosed bounds; group 13 BLOCKED forbids full transport verification.

No ready-to-run WSL command is supplied: Linux identity and containment prerequisites remain unresolved. Source approval does not authorize runtime; WSL runtime approval does not authorize psql, password rotation, HBA, provisioning, live dispatcher/providers or n8n. Stop on missing ownership, changed provenance, unknown policy, output leaks, unexpected processes or unverified cleanup. Never repair uncertainty using privilege elevation or infrastructure changes.

## Remaining decisions and risks

1. Verify supported PowerShell nested-host assessment and non-shadowable helper provenance. If unavailable, choose/review a larger native gate or keep A02 BLOCKED.
2. Resolve exact supervisor/verifier topology and independent stable-handle/control routing; assess installed Python/kernel API support only under future preflight approval. No mechanism has been proven here.
3. Define the bounded benign process-graph threat model. Closed-source fixtures are not a sandbox for arbitrary or malicious Linux descendants; unforeseen descendants invalidate cleanup proof.
4. Address supervisor/verifier simultaneous failure and final root-process exit evidence. Ordinary-user process handles may prove specific exits but do not guarantee global containment. No infinite-watcher or Windows-kill assumption.
5. Preserve source/module trust across mapped Windows files and fresh-host type loading; metadata checks are not atomic executable pinning or complete logging assurance.
6. Review stdout/stderr framing and independent cleanup channel without weakening prompt tests or exposing dummy content. Loss of cleanup proof remains a blocker even if work appears finished.

**Verdict: A02 remediation specified pending host-feasibility verification; A03 design incomplete / BLOCKED. No B5 PASS claimed. STOP after this proposal.**

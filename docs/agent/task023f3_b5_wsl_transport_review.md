# TASK023F.3 B5 offline harness preparation — current review

2026-10-02, Asia/Bangkok. **Verdict: READY TO TEST (partial harness); B5 TRANSPORT UNVERIFIED.** Linux descendant ownership/termination remains DESIGN BLOCKED. This update supersedes the earlier report's statement that no B5 source exists; the earlier evidence is retained verbatim below.

## Authorized changes and inventory

New files only under `D:\CVFlow\scratch\task023f3-credential-handoff`:

| File | Purpose |
|---|---|
| `B5WslTransport.cs` | Memory-compiled fixed launcher; bounded asynchronous protocol and sanitized metadata |
| `b5-wsl-emulator.py` | Fixed Python stdlib-only emulator; no descendants, database clients or network |
| `b5-wsl-tests.ps1` | Default Preview; explicit operator Preflight and one selected synthetic scenario |
| `test-b5-static.ps1` | Offline compilation, parser, input-validation, identity-gate and inspection assertions |
| `b5-static-python.py` | Windows AST/syntax inspector; does not import or execute the emulator |
| `b5-static-results.json` | Fresh offline assertion results only |

Updated report: `D:\CVFlow\docs\agent\task023f3_b5_wsl_transport_review.md`. No existing B2/B3/B4 implementation, test or evidence file was edited or rerun. No real vault, credential, database, network configuration or service was accessed/changed. Git comparison was unavailable: the workspace command reports that this is not a Git repository. No repository-based preservation claim is made.

## Fresh static evidence and counts

Executed the offline script using existing PowerShell 7.6.5, 64-bit, at `C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe`. Windows Python 3.11 at `C:\Users\ADMIN\AppData\Local\Programs\Python\Python311\python.exe` parsed/compiled the emulator AST only, with `-I`; no Linux or emulator execution and no bytecode file creation.

**Offline checks: 21 PASS / 0 FAIL / 0 BLOCKED.** Fresh per-assertion evidence is in `b5-static-results.json`. These cover C# in-memory compilation, both new PowerShell files' syntax, accepted/rejected usernames, missing UID/GID, rejected scenarios, actual fixed-SID refusal, launch argument/source inspection, environment sanitization, stream/deadline source inspection, forbidden call-site inspection, operator prerequisite source inspection, actual Preview execution, and Python syntax/AST allowlist inspection.

**B5 requested transport groups: 0 PASS / 0 FAIL / 18 BLOCKED (unexecuted).** Zero WSL launches, zero Linux tests, zero B5 dummy credentials generated. The 21 offline assertions do not constitute 21 transport passes. Stream behavior, quota enforcement, Unicode, EOF, deadlines, cancellation, tty classification and disposal are implemented but remain runtime-unverified. The test runner does not pretend to execute all eighteen historical groups: it emits selected-scenario observations, keeps descendant cleanup and fresh regressions BLOCKED, and exits 20 for incomplete evidence even when its selected assertions pass.

## Fixed contract and identities

Expected Windows identity: `S-1-5-21-1092538559-2466953273-3291896789-1002` (ADMIN). Actual preparation identity: SID ending `1008` (sandbox). SID refusal is expected, not a product failure. There is no caller-selectable expected SID or bypass. The entry script gates before importing/compiling; C# gates on entry and immediately adjacent to every future process start.

Executable is exactly `C:\Windows\System32\wsl.exe`, with `UseShellExecute=false`, all three streams redirected, and `ProcessStartInfo.ArgumentList`. Fixed future arguments:

```text
-d Ubuntu-24.04 -u <explicit-validated-user> --exec /usr/bin/env -i /usr/bin/python3 -I /mnt/d/CVFlow/scratch/task023f3-credential-handoff/b5-wsl-emulator.py --scenario <fixed-whitelist-mode>
```

No shell command, default distro/user inference, relative executable or alternate source path. Root/postgres, path characters, spaces and argument injection are rejected. Linux username is currently **UNSPECIFIED**; UID/GID are **UNVERIFIED**, not invented. Preflight must observe UID/GID >=1000; each subsequent Test requires those explicit values and repeats identity preflight, then checks the emulator's own identity before responding to prompts. UID/GID threshold alone does not prove ordinary-user suitability or absence of privileged supplementary groups. Existing low-privilege suitability requires independent operator confirmation; no group/account-file inspection is implemented.

`nobody` is not selected or recommended by default. Consider it only after a separate ADMIN-context identity preflight has confirmed that account exists and independently established its suitability. Do not use `-OrdinaryUserConfirmed` merely to get past a refusal. No user creation, sudo/admin account or distro default is a fallback.

Linux process reads only bounded protocol stdin, its own UID/GID, standard-stream isatty, and categorical `/dev/tty` open status. Tty read/write opens are nonblocking and immediately closed; terminal bytes are never read or written. No supplementary groups, process list, application records or environment values are inspected. The fixed emulator imports argparse/errno/os/signal/sys/time only; AST checks reject forbidden OS APIs, dynamic execution/imports and file opens beyond `/dev/tty`.

The protocol sends a nonsecret nonce, validates exact identity/READY frames, sends an ACK, incrementally matches two stderr prompts without newline, and sends dummy responses only over stdin. Completion requires expected output and exit status. Success checks stdin EOF after the second response. Modes cover split prompts, EOF between responses, Unicode/CRLF, unexpected output, stdout/stderr floods, timeout before/after submission, cancellation and deliberate dummy echo. No raw stream or ErrorRecord is returned. Dummy echo is rejected internally and reported categorically. Possible submission followed by failure is UNKNOWN; no automatic retry.

Capture is bounded to 4096 bytes **per stream**, read chunks <=128 bytes, stdin writes <=256 bytes. Startup deadline 10 seconds; protocol deadline 3 seconds in runner; cancellation case 500ms after READY. Final Windows wait/drain are bounded. Fixed emulator has an eight-second own-process alarm; that alarm is a mitigation, not independent cleanup proof. Unexpected framing, quota limits, prerequisites, identity mismatch and nonzero exits fail closed without fallback/install.

Windows child environment is cleared and populated only with fixed SystemRoot/WINDIR; Linux `/usr/bin/env -i` clears inherited variables. No application code reads variable values or forwards application password variables/WSLENV. The framework may materialize inherited environment before clearing, and managed dummy strings cannot be guaranteed erased. Plaintext necessarily exists in memory/pipe buffers. Existing logging-policy gates do not detect all manual transcripts, EDR, debugger, ETW or external recording. **No zero-exposure claim.**

## ADMIN prerequisites and safe operator commands (not executed here)

Use a fresh, ordinary ADMIN PowerShell session with the exact SID above, not elevation/impersonation to bypass a mismatch. Confirm no transcription, debugger, tracing or external capture. Review source files as trusted local inputs before execution; do not change their fixed paths. The runner rejects reparse points, requires a Valid Microsoft Authenticode signature for wsl.exe and TrustedInstaller ownership, and applies existing B2 logging-policy gates. Signature validation is a future operator prerequisite, not an already verified result. If Windows cannot validate provenance, stop; do not relax the check.

Independently establish that Ubuntu-24.04 already exists, the explicitly named user is an existing suitable ordinary account, `/usr/bin/env` and `/usr/bin/python3` are already available, and the exact `/mnt/d/CVFlow/...` mapping exposes this reviewed source. No installation, service operation, mount/network change or alternate path is authorized. Missing prerequisites produce BLOCKED. Current distro/user/Python/mapping state has not been queried by this agent.

Replace placeholders with independently established username and the actual UID/GID returned by the separate preflight; never insert any password. These commands launch harmless WSL processes **only when the operator chooses to run them**:

```powershell
$b5Pwsh = 'C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe'
& $b5Pwsh -NoProfile -File 'D:\CVFlow\scratch\task023f3-credential-handoff\b5-wsl-tests.ps1' -Action Preview
& $b5Pwsh -NoProfile -File 'D:\CVFlow\scratch\task023f3-credential-handoff\b5-wsl-tests.ps1' -Action Preflight -LinuxUser '<existing-ordinary-user>' -OrdinaryUserConfirmed
# Only after successful separate preflight and review of returned identity:
& $b5Pwsh -NoProfile -File 'D:\CVFlow\scratch\task023f3-credential-handoff\b5-wsl-tests.ps1' -Action Test -LinuxUser '<same-user>' -VerifiedUid <observed-uid> -VerifiedGid <observed-gid> -OrdinaryUserConfirmed -Scenario Success
```

The placeholders intentionally make the latter commands non-executable until operator inputs are supplied. Success creates a disposable B2-owned synthetic directory and generates a new dummy in memory only, after preflight; no DPAPI vault operation or plaintext persistence. Finally removes the disposable scope; cleanup failure exits 21. Preflight failure exits 20 with sanitized categorical output; selected assertion failure exits 1; incomplete selected evidence exits 20. Do not interpret that final exit 20 as successful completion of B5.

For initial execution, use Preflight then Success only. Other fixed modes are prepared, not verified. Timeout/cancellation/flood/error-path execution and any full transport closure must wait for review of the cleanup limitation below. No report file is automatically overwritten by the operator runner; it prints sanitized JSON only. Existing B2/B3/B4 evidence remains intact. Fresh regressions require separate deliberate operator invocation within their authorized synthetic scopes; they are not hidden side effects of this runner.

## Descendant cleanup limitation and stop boundary

The emulator deliberately creates **no Linux descendants**. No Linux PID is enumerated or targeted. There is no pkill/killall/group kill, WSL termination, sudo or unrelated-process cleanup. The launcher can terminate its own Windows wsl.exe process only; this does **not** establish termination of Linux processes. LinuxCleanupVerified remains false unconditionally. The eight-second Python self-alarm is not evidence of independent ownership, descendant containment or observed death.

Accordingly, historical group 13 stays BLOCKED; cancellation/timeout cleanup cannot be declared transport PASS. A later reviewed supervisor must establish independent ownership for each test-created child and safely wait/terminate only those verified children, or that test remains BLOCKED. This task does not implement an unsafe substitute or claim the gap closed. Do not run the negative cleanup scenarios as a route to full verification with this partial harness. Unexpected Linux ownership/liveness uncertainty requires STOP, not a broad kill or restart.

No PostgreSQL/psql/pg_isready, actual credential rotation, vault access, HBA, database/schema/role, service, networking, provisioning or n8n work is authorized by these operator instructions. Full B5 verification requires actual ADMIN WSL evidence plus resolution of the cleanup blocker and fresh specified regressions.

AGENT LEARNINGS APPLIED: LEARN-001/002/006 distinguish compilation/static checks, historical synthetic results and unexecuted transport; LEARN-004 reuses existing runtimes/helpers without installation. NEW LEARNING CANDIDATES: none requiring a rules update. STOP after this report.

---

# Historical B5 blocked attempt — retained evidence (superseded status)

Date: 2026-10-02, Asia/Bangkok. **Verdict: B5 BLOCKED.** Preflight refused the current Windows identity before any WSL invocation. No WSL transport implementation or execution is claimed.

## Executed preflight evidence

| Item | Direct observation |
|---|---|
| Current Windows account | THANHLAMDEPTRAI\CodexSandboxOffline |
| Current Windows SID | S-1-5-21-1092538559-2466953273-3291896789-1008 |
| Intended ADMIN SID from existing operator evidence | S-1-5-21-1092538559-2466953273-3291896789-1002 |
| Existing B2 identity/policy gate | Executed with intended ADMIN SID; refused with WrongIdentity |
| PowerShell | 7.6.5; 64-bit process |
| Transcription/module/script-block policy flags | Each false in the existing helper's current visible policy checks |
| Diagnostic tracing preference flag | False |
| Absolute Windows executable metadata | C:\Windows\System32\wsl.exe exists |
| File owner | NT SERVICE\TrustedInstaller |
| Company/version metadata | Microsoft Corporation; 10.0.19041.2311 (WinBuild.160101.0800) |

These file metadata observations did not execute wsl.exe. Version/company strings and owner alone are not complete executable trust proof. Authenticode/provenance review and the eligible ADMIN-context checks remain unfinished. The visible logging flags do not prove absence of manually started transcription, configuration-file recording, ETW/EDR or privileged instrumentation.

The initial Windows metadata command incorrectly used Import-Module -LiteralPath, so its logging fields were unavailable. That command was corrected to Import-Module -Name and the policy/identity gate was executed successfully. The final observations above come from the corrected command; the initial empty policy fields were not counted as passing checks.

## Blocking conditions and stopping point

The task requires verification of the intended Windows operator SID before WSL invocation. The current process is the sandbox account, not ADMIN. The expected SID was not changed to make that gate pass. No impersonation, elevation, outside-sandbox identity switch or Windows security change was performed.

The supplied task does not name an existing ordinary Linux user. The relevant inspected B2/B3/B4 context does not establish one. Its previous PostgreSQL administrative OS user is postgres, explicitly prohibited for B5. No Linux user was selected or asserted verified; root/postgres were not used. Because the Windows gate failed, no WSL enumeration or user-discovery process was launched. This is a missing verified prerequisite, not evidence that Ubuntu lacks a suitable user.

Ubuntu-24.04 is the sole intended distribution, supported by historical project evidence. Its current registration, running state, ordinary-user availability, Python installation and /mnt/d mapping were not freshly verified. No default-distribution fallback was attempted.

## Scenario matrix and exact counts

**B5 requested transport tests: 0 PASS / 0 FAIL / 18 BLOCKED.** These are unexecuted requested groups blocked by preflight, not eighteen failed WSL probes. Windows metadata inspection and the expected identity refusal are reported separately; they are not transport PASS results.

| Group | Requested evidence | Status |
|---|---|---|
| 01 | Exact distribution and ordinary Linux identity | BLOCKED |
| 02 | Redirected standard streams | BLOCKED |
| 03 | Distinct stdout/stderr | BLOCKED |
| 04 | Two non-newline dummy prompts | BLOCKED |
| 05 | Partial prompts and flush | BLOCKED |
| 06 | Linux stdin EOF | BLOCKED |
| 07 | Unexpected output rejection through WSL | BLOCKED |
| 08 | Bounded WSL output | BLOCKED |
| 09 | Unicode and CRLF/LF forwarding | BLOCKED |
| 10 | Timeout before first dummy response | BLOCKED |
| 11 | Timeout after second dummy response | BLOCKED |
| 12 | Cancellation and child cleanup | BLOCKED |
| 13 | Verified test-owned Linux descendant containment | BLOCKED |
| 14 | Secret-free actual WSL process arguments | BLOCKED |
| 15 | Dummy-only execution with no plaintext persistence | BLOCKED |
| 16 | Intended operator SID/logging/ACL prerequisites | BLOCKED: SID mismatch; no synthetic scope created |
| 17 | Implemented B5 database/service call-site inspection | BLOCKED: no B5 launcher/emulator created |
| 18 | Fresh B2/B3/B4 regression for B5 | BLOCKED: stopped at preflight; not rerun |

No Linux PID/UID/GID/session identity, terminal-open result or stream byte was observed. /dev/tty was not opened or read. No dummy secret was generated in B5. There was no WSL child to cancel, kill or clean up, and no descendant cleanup success is claimed.

## Preserved baseline

Existing sanitized operator artifacts were read, without executing their tests:

| Phase | Recorded ADMIN SID | Historical operator counts |
|---|---|---|
| B2 synthetic-results.json | ends 1002 | 19 PASS / 0 FAIL / 0 BLOCKED |
| B3 b3-synthetic-results.json | ends 1002 | 23 PASS / 0 FAIL / 0 BLOCKED |
| B4 b4-synthetic-results.json | ends 1002 | 32 PASS / 0 FAIL / 0 BLOCKED |

All three are consistent with the supplied baseline and remain intact. They establish earlier synthetic behavior, not current WSL transport, actual psql, SCRAM correspondence or a fresh B5 regression. Existing B2/B3/B4 source, tests and result files were not changed.

## Source inventory and boundaries

Only this report was created: `D:\CVFlow\docs\agent\task023f3_b5_wsl_transport_review.md`.

No B5 source/test/result files were created because required execution prerequisites could not be established before the mandated stop. No application source, wrapper, TestConnectionHelper, canonical document, database/HBA configuration/script, permission, service, role or n8n export was changed. No real credential location, home directory, password variable contents, verifier, application record, clipboard or Linux process list was accessed. No psql, pg_isready, WSL, network/database client, privileged Linux command or external provider was invoked.

## Source-backed findings versus unresolved WSL behavior

B4's pinned PostgreSQL source inspection establishes that Unix password prompting prefers tty handles and falls back to stdin/stderr if either tty open fails. It does not establish the controlling-terminal status of this proposed WSL launch. There is no B5 runtime basis to classify the future psql path as tty-first or fallback. Windows wsl.exe termination alone would not prove Linux descendant termination; that remains an explicit blocking safety condition for implementation.

No Python installation, process group behavior, Unicode/line ending preservation, Linux EOF behavior, cancellation propagation or test-owned-PID termination mechanism was assumed or tested here. These remain UNVERIFIED.

## Minimum next actions and authorization boundaries

To resume this already scoped transport task, establish an approved execution context running as the intended Windows ADMIN SID and supply the name of an **existing** ordinary low-privilege Ubuntu-24.04 user. Do not create a user or substitute root/postgres. Any request to move agent execution outside the sandbox needs the applicable execution approval; this report does not grant it or perform that identity switch. Alternatively, the operator can conduct the resumed transport work directly in the eligible ADMIN context.

The first resumed WSL action must be an explicitly reviewed identity-only preflight with absolute trusted wsl.exe, -d Ubuntu-24.04, -u the named user, --exec and fixed harmless utility arguments. Verify the user's own UID/GID and low-privilege suitability, then installed Python/mapping prerequisites without reading unrelated files. Abort on an unavailable distribution/user/executable or identity mismatch; do not fall back, install packages or alter settings.

Only after those prerequisites pass should new B5 source implement a fixed stdlib emulator under the permitted /mnt/d/CVFlow mapping, bounded redirected streams, TTY-open metadata without reading terminal input, explicit deadlines, dummy-only input and proven ownership/containment of its own Linux descendants. If safe descendant cleanup cannot be established without broad kills or unrelated process inspection, stop BLOCKED. Rerun the specified transport matrix and authorized synthetic regressions; do not infer passing counts from earlier phases.

The current authorization covers harmless WSL transport processes only. Actual psql execution, PostgreSQL connections, dummy-role/cluster creation, live adapter changes, real vault/password rotation, HBA remediation, database-writing tests/provisioning and n8n activation require their own future explicit scopes. None is a next automatic action.

## Learnings and stop conditions

LEARN-001/002/006: historical results, executed metadata, identity refusal and unexecuted transport checks remain distinct; no mock or unexecuted scenario is marked PASS. LEARN-004: existing runtime/helper reused; no installation. No agent learning/rule document was changed.

Stop on wrong Windows SID, unresolved ordinary Linux user, executable provenance/logging uncertainty, distribution fallback, unsupported byte framing or unproven descendant ownership/cleanup. **STOP after this report.**

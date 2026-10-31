# Schema Gate Step 05C — historical relay recovery preparation

Date: 2026-10-04 (Asia/Bangkok). Source/document inspection only.

**Verdict: historical mechanism reconstructed; conditional recovery proposal prepared, not execution-ready.** Existing scripts are unchanged and potentially reusable without file/configuration edits, but current prerequisites, wildcard exposure acceptance and owned Linux-process cleanup remain unresolved. No recovery is authorized or performed.

## A. Historical topology and evidence

The [TASK023E verification report](D:/CVFlow/docs/agent/task023e_postgresql_verification_report.md:15), lines 17–22, records:

- Ubuntu-24.04 Running; PostgreSQL cluster 16/main on 55432.
- Linux Python `wsl_fwd.py` listening on `0.0.0.0:55433`.
- A Windows `wsl.exe` launcher and Windows built-in `wslrelay`, with the latter owning Windows `127.0.0.1:55432` and `127.0.0.1:55433` listeners.
- **Windows `win_fwd.py` was not started**, because wslrelay already owned the required Windows endpoint.

The documented successful recovery command at line 33 was:

```powershell
# Historical command only; not executed here and not the proposed bounded invocation.
Start-Process wsl.exe -ArgumentList 'python3 /mnt/d/CVFlow/.tmp/wsl_fwd.py' -WindowStyle Hidden
```

That command relied on default distribution/user/executable resolution. Its reported success does not validate those defaults for future use. The report says launching the forwarder brought up WSL and its existing PostgreSQL service configuration; no PostgreSQL restart command was issued.

Source establishes two distinct paths:

```text
Observed successful Windows entry:
Windows client -> Windows 127.0.0.1:55432 (owned by wslrelay)
               -> WSL PostgreSQL path -> Linux PostgreSQL :55432

Optional explicit chain implemented by the two existing scripts:
Windows client -> win_fwd.py, Windows 127.0.0.1:55432
               -> Windows 127.0.0.1:55433 / WSL forwarding
               -> wsl_fwd.py, Linux 0.0.0.0:55433
               -> Linux 127.0.0.1:55432
```

The optional chain is a **source-defined capability**, not the actual two-Python-process chain of the successful recovery. Because win_fwd.py was absent and no packet trace was recorded, the history does not prove that traffic to Windows 55432 traversed Linux Python 55433. Nor does it establish why starting that Linux forwarder coincided with Windows 55432 forwarding. The [historical authentication plan](D:/CVFlow/docs/agent/task023f3_auth_remediation_plan.md:75), lines 75–94, explicitly preserves this distinction.

Built-in wslrelay is managed by WSL; it is not either Python script. No direct wslrelay launch, service restart or network-setting change is proposed. Historical PIDs are obsolete identity evidence and must not be used for cleanup.

## B. Existing files, dependencies and executable paths

| Item | Source facts / current static evidence |
|---|---|
| [Linux relay source](D:/CVFlow/.tmp/wsl_fwd.py:1) | Existing Windows file `D:\CVFlow\.tmp\wsl_fwd.py`; historically mounted as `/mnt/d/CVFlow/.tmp/wsl_fwd.py`. Lines 1–2 import Python standard-library socket/threading. Line 31 binds Linux `0.0.0.0:55433`; line 7 forwards accepted clients to Linux `127.0.0.1:55432`. Lines 32–36 accept indefinitely and emit `WSL_FORWARDER_READY` after bind/listen. |
| [Windows relay source](D:/CVFlow/.tmp/win_fwd.py:1) | Existing `D:\CVFlow\.tmp\win_fwd.py`. Line 31 binds Windows `127.0.0.1:55432`; line 7 connects to Windows `127.0.0.1:55433`. Emits `WIN_FORWARDER_READY` after bind/listen. Not selected for this minimal plan. |
| Windows WSL executable | `C:\Windows\System32\wsl.exe` exists, confirmed by file metadata only. No WSL invocation this task. |
| Linux interpreter | History records executable name `python3`, **not an independently pinned absolute interpreter path**. Proposed `/usr/bin/python3` below requires operator confirmation of an existing executable inside the named distro. No interpreter launch or Linux filesystem inspection occurred. |
| Windows Python interpreter | Exact executable path/version is UNVERIFIED and unnecessary for the selected one-forwarder proposal. No Windows Python launch is proposed. |
| Windows built-in wslrelay | Historical process name is documented; absolute image path, current PID, service ownership and availability are UNVERIFIED. Do not invent a path or launch it manually. |
| Linux source access | Historical `/mnt/d` mapping and current Linux access/permissions are UNVERIFIED; no mount or permission change permitted. |
| Process owner | Historical Linux numeric UID/user and Windows launcher owner were not established by the cited report. Future operator must confirm Windows context and existing ordinary Linux user explicitly. Do not infer default user, root, postgres or nobody. |

Both script SHA-256 fingerprints were freshly computed from these **non-secret relay source files only**, and match the historical fingerprints at TASK023E lines 25–26:

| Source | SHA-256 |
|---|---|
| wsl_fwd.py | `5101A45CA3E869D95AD59E778484298C602405D7EB1449BAC908F5CB279B12DA` |
| win_fwd.py | `701712F24166B49722AD19B511090E1E31ABB8997612B6EB0BF095C89A160C41` |

Matching hashes establish unchanged source, not trusted ownership, a safe bind, runtime dependency availability or successful forwarding. Neither script has TLS termination/authentication, a PID file, a control channel, timeouts, a signal-management implementation or bounded thread limits. Handler connection exceptions are swallowed; the ready marker proves only successful bind/listen, not a reachable destination.

## C. Proposed minimal recovery procedure — NOT EXECUTED

Select **only the existing Linux forwarder** as the historical action to attempt. Do not automatically add win_fwd.py if the expected Windows 55432 listener fails to appear. That would introduce a different topology and needs separate review/approval.

Before approval, resolve section F. Before a future launch, separately authorize fresh bounded OS/status checks establishing that Ubuntu-24.04 is already Running, expected 16/main reports online/55432, relevant Linux/Windows ports are not unexpectedly occupied, and no earlier instance of this relay will be duplicated. Stop if WSL or PostgreSQL would need startup; this proposed action must not implicitly recover stopped infrastructure. Those current-state checks were **not run in Step 05C**.

The smallest proposed operator-managed invocation is foreground execution in one dedicated operator PowerShell console, with no background detachment, log files, script edits or WSL shell profiles. This differs intentionally from the historically detached launcher to retain the foreground session for cleanup:

```powershell
# PROPOSAL ONLY. Replace this non-secret placeholder with the explicitly confirmed
# existing ordinary Linux username; confirm /usr/bin/python3 before approval.
$relayLinuxUser = '<CONFIRMED_EXISTING_ORDINARY_LINUX_USER>'
& 'C:\Windows\System32\wsl.exe' --distribution Ubuntu-24.04 --user $relayLinuxUser --exec /usr/bin/python3 /mnt/d/CVFlow/.tmp/wsl_fwd.py
$relayExit = $LASTEXITCODE
```

This is an exact candidate command with an unresolved identity placeholder, **not a ready-to-run authorization**. No secret belongs in the placeholder. Do not use an invented username or substitute a guessed interpreter. The launch opens a listening socket and, if clients arrive, the script opens destination TCP connections; approval must explicitly acknowledge those relay effects. Merely describing it as “no SQL” does not remove its network/possible database-transport effects.

Expected order: already-available named distro/cluster → approved single Linux relay launch → ready marker → separately approved OS listener observations. If the marker does not appear within an approved short deadline (proposed 10s), if bind fails, output is unexpected, or Windows 55432 metadata remains absent, stop and use only the approved owned-process cleanup. Do not loop/retry, start a second relay, reconfigure WSL or probe the destination. A ready marker without expected Windows metadata is partial evidence, not recovery success.

Reusing unchanged source without security-setting edits is technically plausible, but not proved on the current environment. If wildcard exposure or cleanup cannot be accepted/proven, **retain BLOCKED** rather than modify the script or substitute a replacement relay in this task.

## D. Security and exposure considerations

Linux `0.0.0.0:55433` binds all IPv4 interfaces in its network namespace, **not just loopback**. It may expose PostgreSQL transport beyond the intended Windows-local client depending on existing WSL/network/firewall behavior. Actual reachability is unverified; no network/security configuration was read or changed. Windows loopback metadata does not prove the Linux bind is private. Explicit operator acceptance of this unchanged wildcard listener and its environment exposure is required before launching it. If acceptable containment cannot be established without forbidden changes, stop for a separate design decision.

These relays copy bytes without authenticating clients or terminating TLS. PostgreSQL remains responsible for authentication and TLS. Current HBA/authentication is unknown; historical trust concerns are not resolved by this transport plan. Launching an unauthenticated transport path can allow arriving clients to reach PostgreSQL even if the operator issues no SQL. No zero-exposure or zero-connection claim is appropriate after launch.

No threads/traffic are bounded by the scripts, no destination-connect timeout is set, and errors can be silent. Persistent or unattended operation is not approved by this proposal. No connection-string, credential/env dump, packet capture or raw payload logging is part of verification. Port 5432, firewall/portproxy changes and default-distro recovery remain excluded.

## E. Verification and owned-process cleanup

### Narrow future verification, requiring approval

- Recheck only Windows `Get-NetTCPConnection -State Listen -LocalPort 55432` and `55433`; report address/port/owning PID. For PIDs returned by those exact queries, inspect only Id/ProcessName/Path. Use the same error distinction as Step 05B: access denial is UNVERIFIED, not absence.
- If separately authorized and available without modification, inspect Linux **listener metadata only for 55433** using an existing utility, with owner visibility restricted to the owned relay; do not probe/connect, enumerate unrelated processes or install tools. Exact utility/dependency and output filtering require review before use; none is assumed installed here.
- Ready marker + listener records establish metadata, not route correctness, authentication, TLS, cvflow_test identity or schema. Q0–Q5 needs its own approval and client/principal/TLS/schema confirmations. Development remains unresolved.

### Cleanup / stop boundary

The proposed foreground session permits the operator to request interruption with **Ctrl+C in that dedicated console only**, then wait for that exact invocation to return and record `$relayExit`. **Signal delivery from Windows through WSL to Python has not been verified here.** No production shutdown handler or reliable Linux ownership record exists in these scripts. Therefore Ctrl+C is a cleanup candidate, not a proven descendant-termination guarantee.

Before approving launch, the operator must establish a way to retain and independently verify the created Linux relay's ownership/lifecycle (existing console/signal behavior plus narrowly scoped metadata). After interruption, verify that the specific owned Linux listener/process ended. No “launcher exited ⇒ Linux child ended” inference is allowed. A lingering shared Windows wslrelay process is not evidence that the Python relay remains, and must not be killed.

If verified interruption/owned-process cleanup cannot be established, this plan is **BLOCKED for execution**, not a proven reversible recovery. Do not substitute `Stop-Process` on the Windows wsl.exe launcher, broad `pkill`/`killall`, killing historical PIDs, WSL shutdown, service stop or privileged termination. Any exact-PID Linux termination fallback requires a separately reviewed ownership proof (including PID-reuse handling) and explicit approval; no fallback kill command is supplied on guessed ownership.

This limitation is why the proposal does not repeat detached `Start-Process`: a Windows process handle alone would not establish Linux descendant ownership or termination. No supervisor, PID wrapper, new script or containment implementation is introduced.

## F. Unresolved prerequisites

1. Current named-distro/cluster state and current Linux/Windows listener occupancy; Steps 05A/05B are earlier observations, not fresh state on 2026-10-04. No checks rerun.
2. Exact existing ordinary Linux user/UID, approved Windows operator context, Linux interpreter path and `/mnt/d` source access. Historical default-user startup does not resolve them.
3. Source-path ownership/reparse/provenance requirements and approval-boundary recheck of the matching source fingerprints; hashes alone do not establish private custody or prevent TOCTOU.
4. Operator assessment/acceptance of existing wildcard-bind exposure, authentication risk and incidental incoming transport connections. No current authentication configuration was inspected.
5. A verified narrow cleanup method for the actual Linux process/owned listener; foreground interruption remains unproven. Without this, reversibility is not established.
6. Whether the historical WSL-managed Windows 55432 listener reappears after launching this unchanged forwarder. Source cannot establish that behavior. Failure requires a new proposal, not automatic win_fwd.py fallback.
7. Subsequent database-session prerequisites: intended test identity/schema, inspection/evaluated roles, authentication mechanism, TLS and reviewed client/Q5 binding. Recovery metadata would not resolve them automatically.

## G. Explicit operator approval request — conditional

> After resolving the prerequisites above, approve one operator-supervised launch of the unchanged `D:\CVFlow\.tmp\wsl_fwd.py` in **already-running Ubuntu-24.04**, using the explicitly confirmed ordinary Linux user and existing `/usr/bin/python3` (or a separately reviewed, confirmed absolute interpreter path), through fixed `C:\Windows\System32\wsl.exe`. Acknowledge the unchanged **Linux 0.0.0.0:55433 → Linux 127.0.0.1:55432** bind/forward behavior, its exposure and possible connections from arriving clients. Approve only the reviewed metadata checks on 55432/55433, a bounded launch-observation window, and the independently verified owned-relay cleanup procedure. No WSL/PostgreSQL startup, Windows Python relay fallback, configuration/security change, network probe, SQL, credential access, Q0–Q5 or Phase 01B is included. Stop on mismatch, unexpected output, absent expected forwarding or cleanup uncertainty.

This template does not request immediate execution with unresolved identities/cleanup. Confirmation must identify the actual commands and approved cleanup evidence before launch. If safety requires modifying the wildcard bind or adding containment, request a separate source/design authorization; neither is authorized here.

### Work performed / boundaries

Read the referenced reports, the two existing relay sources, the sanitized topology section of the authentication plan, implementation/master-prompt security rules and relevant learnings. Checked file metadata and SHA-256 of the **relay source files**, not any credential. Only this report was created. No scripts/configurations/historical evidence were edited.

No WSL/Linux/relay process launch or stop, service action, database connection, SQL, network probe, credential/environment/connection-string inspection, build/test or Phase 01B operation occurred. Source inspection did not execute Python or open sockets. LEARN-001/006 applied: reconstruction, matching source hashes and historical success are not current runtime PASS.

**STOP. No recovery is authorized. Minimal unchanged-source reuse remains conditional and BLOCKED until exposure, identity, current-state and owned-cleanup prerequisites are resolved.**

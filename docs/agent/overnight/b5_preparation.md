# B5 read-only engineering review

Verdict: **REVIEW COMPLETE; transport UNVERIFIED; cleanup BLOCKED.** 2026-10-02. No existing B5 file changed. Source: `D:/CVFlow/scratch/task023f3-credential-handoff/B5WslTransport.cs`, `b5-wsl-emulator.py`, `b5-wsl-tests.ps1`, `test-b5-static.ps1`, `b5-static-python.py`; historical report `D:/CVFlow/docs/agent/task023f3_b5_wsl_transport_review.md`.

| Control | Implemented/source observation | Actual verification boundary |
|---|---|---|
| Operator | Hard ADMIN SID S-1-5-21-1092538559-2466953273-3291896789-1002 at CLI entry, C# Run entry and adjacent Start | Historical sandbox SID ends 1008; no identity switch; future ADMIN required |
| Launch | C:/Windows/System32/wsl.exe; ArgumentList; Ubuntu-24.04; explicit validated -u; --exec; no shell/default fallback | No WSL launch or actual arguments observed |
| Linux identity | Username whitelist rejects root/postgres; UID/GID >=1000; explicit Test IDs; fresh preflight plus own-process identity frame | No actual UID/GID; operator attests low privilege; threshold alone is insufficient |
| Executable trust | CLI Valid Microsoft Authenticode, TrustedInstaller, no reparse ancestors, exact source root | Not freshly evaluated in eligible context; C# public Run does not enforce all CLI prerequisite checks |
| Environment | Clear child Windows environment, fixed SystemRoot/WINDIR; Linux env -i and Python -I | Framework may copy inherited variables before clear; no app-level value read; not zero exposure |
| Parser | Exact non-newline stderr prefixes; nonce-bound stdout identity/READY; ACK prevents initial cross-stream race; exact completion | Synthetic invented frames are not psql protocol; code inspection only |
| Bounds | 4096 bytes per stream, <=128-byte reads, <=256-byte writes, bounded queues through shared quota | Quota-reaching read fails closed; exact 4096 even without overflow can be rejected |
| Timing | 10s startup, runner 3s protocol, 500ms cancellation; bounded exit/drain; Python own alarm 8s | No scheduler/process-creation hard real-time guarantee; no WSL timing evidence |
| Cleanup | Own Windows child kill; no Linux descendants created, no broad Linux termination; LinuxCleanupVerified always false | Windows exit and self-alarm do not independently prove Linux death |
| Classification | Possible second response then failure => UNKNOWN; no blind retry; categorical errors/no raw capture | Exit 0 alone not acceptance; metadata failure can mask root cause categorically |

## What the historical 21 assertions prove

The recorded 21/21 is historical, not rerun: compilation, PowerShell parsing, Python AST allowlist/syntax, pure ValidateInput negative checks, SID refusal, Preview execution, plus string/source inspections. It proves neither WSL transport nor Linux EOF/TTY/cleanup nor actual cryptographic executable trust. Several checks inspect strings rather than executable transport behavior. B1 19/B2 19/B3 23/B4 32 ADMIN passes remain historical; application 461/461 remains historical.

## Adversarial findings

- HIGH B5-H1: Linux descendant containment and even independent death confirmation are absent. Cancellation, timeout, output flood, unexpected-output/leak termination and group 13 cannot satisfy cleanup acceptance. Do not run those scenarios until a reviewed ownership supervisor exists.
- HIGH B5-H2: public C# Run enforces SID but not CLI Authenticode/logging/ACL prerequisites. Calling it directly bypasses those CLI controls. This is a trusted local caller boundary, not a remote exploit. Do not expose Run as an approved operational entry point; a future authorized source patch should make checks inseparable or narrow the entry point. Existing source stays unchanged.
- MEDIUM B5-M1: isatty booleans default false; the runner's isatty assertion can PASS even if identity metadata was never verified. Must require IdentityVerified before attributing stream metadata; UID/GID assertion FAIL is insufficient to make that individual PASS meaningful. Future patch/retest approval needed.
- MEDIUM B5-M2: metadata error output collapses prerequisites; useful safe categorical reason codes would improve operator diagnosis. Do not print raw exceptions to solve this.
- MEDIUM B5-M3: runner provides one selected case, not all 18 historical transport groups; groups 14/15 require independent process-argument and persistence observations; fresh B2/B3/B4 regression is intentionally BLOCKED.

## nobody and minimum next action

The operator reports existence of nobody in Ubuntu-24.04; no numeric identity or suitability is established here. On systems where nobody is UID/GID 65534, that value actually passes >=1000. Do not assert it must fail, or that passing implies suitability. If either actual ID is <1000 it fails. Service-account purpose, supplementary privileges and execution availability require independent operator review without reading secrets. No substitute or new account and no relaxed policy.

Smallest safe morning task: review this report and existing CLI source, confirm the Windows ADMIN SID and trusted executable/source/logging conditions, then supply an independently suitable existing Linux username. A separately approved identity-only Preflight (no dummy generation) is the first possible WSL action; this prompt does not authorize its execution. Review H2 before relying on the launcher as a secured adapter. Preflight must use explicit Ubuntu-24.04/user, installed Python/env, exact mapped script; stop rather than install, fall back or bypass. Do not begin negative transport scenarios or live psql. Normal Preflight/Success still cannot establish full cleanup or B5 verification.

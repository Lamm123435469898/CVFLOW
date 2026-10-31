# TASK023F.3 B2 handoff implementation review

Date: 2026-10-02. Verdict: **B2 PARTIALLY PREPARED**.

Only new B2 source and synthetic artifacts were written. Real rotation, real vault access, PostgreSQL/WSL execution, HBA remediation, application tests and live integrations were not performed. Historical TASK023E 461/461 remains historical evidence, not a newly verified result.

## File inventory

All implementation files are under `D:\CVFlow\scratch\task023f3-credential-handoff\`:

| File | Purpose |
|---|---|
| `Handoff.psm1` | SID and logging gates, disposable private scopes, synthetic generation, CurrentUser DPAPI helpers, pending/active lifecycle, recovery, cleanup, inert runner/rotation plans |
| `SyntheticTransport.psm1` | Fixed native synthetic child launcher; private stdin, scoped environment, independent output capture, deadlines and sanitized results |
| `synthetic-child.ps1` | Harmless native probes for input, environment, sibling isolation, failure and timeout |
| `handoff.ps1` | Default preview; all operational actions refuse |
| `test-handoff.ps1` | Nineteen test groups covering the eighteen requested areas plus wrapper stage previews |
| `synthetic-results.json` | Sanitized fresh results, runtime and SID metadata; no credentials |

This report is the only new file outside that directory. Existing wrappers, helpers, B1 sources and earlier reports were not edited.

## Implementation and boundaries

Synthetic scopes require an explicit current SID, live policy checks and a direct-child disposable path. The directory owner and sole FullControl rule are checked before synthetic generation; reparse ancestors are rejected. Generated dummy values use 32 random bytes. DPAPI uses CurrentUser only and independently checks the configured operator SID. There is no LocalMachine fallback.

Pending writes use an exclusive lock, CreateNew temporary file, WriteThrough/Flush(true) and a same-directory non-overwriting move. Activation uses move or File.Replace with a retained prior entry. Interrupted staging is recovered explicitly to pending, never automatically to active. Malformed entries, duplicate pending state and ambiguous recovery fail closed. Synthetic opaque fixtures test filesystem behavior only; they are not encrypted credentials and are never accepted by a live adapter. Abrupt machine power loss and adversarial filesystem races were not tested; these are not a production durability guarantee.

Native probes invoke only the current pwsh executable and the fixed synthetic child script. Arguments contain mode and script path only. Output streams are drained separately while input is written with a deadline; failures expose categorical results, not raw output. Timeout termination targets the created child. This is not yet a general launcher for descendant process trees or a hostile child producing unlimited output.

The intended child receives CVFLOW_TEST_PASSWORD; inherited PGPASSWORD is removed. Parent environment is untouched. A controlled native parent with a synthetic fallback proves child selection and sibling isolation without inspecting the interactive parent's credential values. Preview plans preserve the existing wrapper paths, all six verification stages, and explicit 127.0.0.1:55432 / cvflow_test / cvflow_test_user. No wrapper or application suite was executed. Same-session invocation of the existing wrappers can leave their environment changes behind; future authorized execution must use a child process.

Real operations unconditionally throw RealOperationNotImplemented. No live flag, synthetic scope or approval file unlocks them. This intentionally stronger release gate leaves the operational approval provider, real vault reader, production runner and executable PostgreSQL adapter unimplemented.

## Fresh evidence

Latest ACL-repair run counts are recorded in `synthetic-results.json`: **17 PASS, 0 FAIL, 2 BLOCKED** across 19 groups, process exit 0. Counts are groups, not individual assertions. The prior sandbox run was 16 PASS, 0 FAIL, 3 BLOCKED. The user subsequently reported an ADMIN run of 18 PASS, 0 FAIL, 1 BLOCKED before this repair; that is operator-reported evidence, not a fresh ADMIN run performed by this agent. A repaired full ADMIN run has not been executed here; 19/19 must not be claimed.

Runtime: PowerShell 7.6.5 at `C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe`.

Actual sandbox SID ends in 1008; configured ADMIN SID ends in 1002. Both DPAPI round-trip/encrypted lifecycle and tamper rejection remain BLOCKED in this fresh run because the intended identity is unavailable. No simulated encryption is counted as DPAPI verification. Group 05 now passes with ordinary sandbox user access: verified unsafe DACL, actual product gate rejection, verified restoration, and subsequent acceptance through the missing-entry check. No elevation or privilege adjustment was attempted.

### ACL test repair

Changed files for this maintenance task: `scratch/task023f3-credential-handoff/test-handoff.ps1`, generated `scratch/task023f3-credential-handoff/synthetic-results.json`, and this report. `Handoff.psm1` and its security gate were inspected but not changed. No existing wrapper was changed.

The earlier fixture used Set-Acl even after constructing a supposedly DACL-only object. PowerShell's filesystem provider first copies All security sections, including Audit/SACL. Its privilege-error fallback only excludes Audit under a protection-state comparison; the source compares the incoming audit-protection flag against the destination access-protection flag. For the protected DACL used here, that comparison explains why a nominal DACL change can retain Audit and require SeSecurityPrivilege. This diagnosis is supported by the prior reproducible error and the [PowerShell provider implementation](https://raw.githubusercontent.com/PowerShell/PowerShell/v7.6.0/src/System.Management.Automation/namespaces/FileSystemSecurity.cs); the installed runtime's binary was not reverse-engineered. It is a fixture API problem, not evidence that the product validation failed.

The repaired fixture bypasses that provider for mutations: [FileSystemAclExtensions](https://learn.microsoft.com/en-us/dotnet/api/system.io.filesystemaclextensions?view=net-10.0) reads only Access and persists the modified DACL. It never sets owner, group or Audit, never requests SeSecurityPrivilege, and retains the current owner's FullControl. The target is a registered, lexically validated, privately owned empty disposable scope; no secret is generated or stored in that scope.

Before calling the public Get-HandoffPendingStatus gate, the test independently reads back the actual ACL and checks unchanged owner, protected DACL, exactly two rules, the owner's FullControl and Everyone's Allow Read. Only then must the gate throw UnsafeVaultAcl. Finally, Access-only restoration must exactly match the saved DACL SDDL; a second gate call must reach MissingEnvelope, proving the restored ACL is accepted. Scope cleanup is exercised by group 16 and no disposable synthetic directories remain.

Setup/write/readback failures report BLOCKED with a fixture-specific reason, not PASS or a product-gate failure. A wrong gate result is FAIL. Restoration failure is FAIL with a distinct reason. Original positive-ACL preconditions remain assertions. This is one verified unsafe-DACL example, not exhaustive coverage of every deny rule, inherited rule, owner mismatch, reparse race or concurrent change.

Passing groups cover wrong SID, missing/corrupt entries, lexical path refusal, fixture lifecycle/replacement, child nonzero exit and output before error on both streams, normal and blocked-input timeouts, unexpected-output rejection, argument/output secret checks, child environment and endpoint, fallback removal, parent/sibling isolation, interrupted recovery, disabled real actions and native default preview, logging policy rejection, source parsing/call-site inspection, wrapper stage previews, and disposable cleanup.

The no-external-call check is static inspection plus constrained launch paths, not network packet tracing. Output checks establish that the tested synthetic paths did not emit the generated value; they do not establish absence of OS instrumentation or hostile logging. Cleanup verifies disposable directories are removed, not secure physical erasure. All new PowerShell sources parse in the tested runtime.

## Logging and exposure review

The helper examines relevant HKLM/HKCU Windows PowerShell and PowerShell Core policy keys for transcription, module logging and script-block/invocation logging, and rejects verbose/debug preferences. Test cases reject each enabled setting and missing policy fields. No controls are disabled.

These checks cannot prove the absence of manually started transcription, configuration-file logging, ETW/EDR tracing, debugger capture or policy changes after preflight. Module logging can capture parameter binding before a callee's check. Consequently this is not sufficient live authorization: logging constraints must be reviewed before generation and before launching the operator process. An already instrumented session must not handle the live secret.

Plaintext necessarily exists in managed memory, redirected pipes and the intended child's environment. Clearing byte arrays and references does not reliably erase immutable .NET strings or OS copies. Privileged/same-user inspection, crash dumps and descendant inheritance remain risks. DPAPI protects stored data for a profile; it does not protect against code running as that user. ACL checks are path-based and do not eliminate all check/use races. No zero-exposure claim is made.

PostgreSQL statement, duration, error-statement logging, audit extensions, server/client tracing and psql behavior were not queried or exercised in B2. A future rotation is BLOCKED until reviewers establish that neither plaintext nor a sensitive verifier can enter those logs. Do not disable required auditing automatically.

## Review-only PostgreSQL sequence

The recorded cluster identifier 7686188509103464071 is historical context, not a B2 observation. Future separately reviewed code must start a single controlled peer-admin session as OS postgres in Ubuntu-24.04, using the Unix socket and explicit port 55432. Before sending any password input in that same still-open session, require exact cluster identifier, server port/version, session/current admin identity, expected database, dedicated role identity/login properties, peer-admin policy and approved logging state. Reject any mismatch or unexpected output. Do not reconnect between validation and password handling.

Only after every gate succeeds may the adapter send `\password cvflow_test_user` and the private prompt responses through redirected input. Exact psql stdin/prompt semantics and Windows-to-WSL transport must be separately validated; B2 provides no functioning rotation adapter. A verifier or password must never be interpolated into SQL arguments or a source file. Server success must be followed by independent password authentication where trust cannot bypass validation; trust-authenticated success proves nothing about the password.

## Operator commands and remaining approvals

Safe synthetic command for a normal, separately approved ADMIN session with reviewed logging controls; it never accesses the real vault or PostgreSQL:

```powershell
& 'C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe' -NoProfile -NonInteractive -File 'D:\CVFlow\scratch\task023f3-credential-handoff\test-handoff.ps1' -ExpectedOperatorSid 'S-1-5-21-1092538559-2466953273-3291896789-1002'
```

Review-only preview command:

```powershell
& 'C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe' -NoProfile -NonInteractive -File 'D:\CVFlow\scratch\task023f3-credential-handoff\handoff.ps1' -Action Preview -Wrapper Verification -Stage Targeted
```

The future operational entry-point shape is the same command with `-Action Stage`, `Rotate`, `LaunchTests` or `Recover` and `-ExpectedOperatorSid` set to the ADMIN SID above. **Every such command currently refuses; none is an executable rotation procedure.** Publishing a runnable rotation command before the adapter and approval provider exist would be misleading.

Minimum remaining work requires separate explicit authorization to implement/review the real adapter and approval provider, define the exact approved executable and logging environment, obtain a fresh repaired ADMIN run to verify combined operator DPAPI and ACL results, and review process/output bounds and filesystem race handling. ACL rejection itself is now executed successfully in the sandbox. An operational approval must bind operator SID, cluster, role, purpose and credential transaction; a CLI flag alone cannot grant it.

Then obtain distinct approvals for (1) real vault creation and rotation of only cvflow_test_user, including recovery handling; (2) HBA remediation/reload and independent negative authentication tests, covering sockets and TCP; and (3) database-writing regression suites with named wrappers/stages. B2 grants none of these.

## Recovery, cleanup and rollback limits

Future staging must preserve an encrypted pending entry and keep the old active entry until independent authentication confirms the new password. A crash with unknown database outcome requires peer-admin recovery and explicit operator adjudication; never assume pending or active matches the server. A fresh approved re-rotation may be needed. File replacement or restoring an old encrypted entry does not revert a PostgreSQL password. The prior plaintext may be unavailable, so password rollback cannot be promised.

DPAPI recovery depends on the same eligible Windows profile/master keys; profile loss or administrative password-reset consequences may require another separately approved rotation. Backups need the same confidentiality and retention review as active entries. Synthetic cleanup removes only registered, validated disposable paths and recognized artifacts; it refuses unexpected content. It does not delete the real vault, sanitize logs, or erase storage media. Stop on identity, ACL, logging, transport, cluster or authentication uncertainty; retain recoverable encrypted state privately rather than guessing or retrying a real operation.

B2 stops here. No credential rotation, HBA change or provisioning follows this report.

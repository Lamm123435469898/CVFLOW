# TASK023F.3 — Phase B1 secure credential handoff POC

Date: 2026-10-02. Scope: explicitly approved FAKE credentials only.

**Verdict: PARTIALLY VERIFIED.** Native redirected stdin, independent stdout/stderr capture, scoped child environments, timeout/error handling, restricted disposable-directory ACLs, and cleanup succeeded. DPAPI CurrentUser protection failed under the available sandbox identity. Operator-context DPAPI and cross-user isolation remain NOT VERIFIED. No real credential or PostgreSQL operation occurred.

## Identity and platform

| Field | Observed |
| --- | --- |
| Executing account | THANHLAMDEPTRAI\CodexSandboxOffline |
| Executing SID | S-1-5-21-1092538559-2466953273-3291896789-1008 |
| Intended operator SID | S-1-5-21-1092538559-2466953273-3291896789-1002 |
| PowerShell used for runner/native children | pwsh 7.6.5 |
| .NET used | .NET 10.0.11 |
| Windows reported by runtime | Microsoft Windows 10.0.19045 |
| Windows PowerShell 5.1 executable | Available; POC was not run on that engine |
| Requested DPAPI scope | CurrentUser only |

The operator SID was established by the preceding planning task. This task did not access its profile, impersonate it, escalate, create a user, or use a second identity. Safe synthetic simulation continued under the available identity, as authorized by the B1 identity gate. No LocalMachine fallback was used.

## Implementation and actual verification

The runner uses RandomNumberGenerator.Create().GetBytes() with a fixed 32-byte allocation. Base64 is used only inside private comparisons and handoff. Values, secret-derived hashes/fingerprints, and ciphertext are never output or persisted in verification artifacts. No fixture, existing credential, or proposed real credential location is read.

The DPAPI code prepares an encrypted-only file named synthetic.dpapi in a unique disposable directory, privately decrypts for equality, and tests corrupted/invalid input only after a successful valid round-trip. In actual execution, ProtectedData.Protect failed with **System.Security.Cryptography.CryptographicException**. Only the stage and exception type were recorded; no exception message or sensitive material was displayed. Therefore encrypted-file persistence, its inherited file ACL, valid decryption, and ciphertext-negative behavior were not verified. The presence of a DPAPI type was not counted as successful DPAPI operation.

The disposable directory ACL was successfully restricted: inheritance disabled, owner set to the current sandbox SID, and that SID the sole allowed identity with inheritable FullControl. Only this newly created directory was changed. No operator ACL or host permission outside the POC directory was modified. No secret bytes were written before ACL validation.

Native children are harmless PowerShell scripts. Launches use UseShellExecute=false, redirected stdin/stdout/stderr, asynchronous independent stream draining, finite waits, and categorical outputs. The child validates synthetic stdin format without echoing it. Environment equality is checked privately against the stdin value. The child never invokes PostgreSQL, libpq, WSL, SQL, n8n, dotnet, or CVFlow tests.

The environment controller itself receives only synthetic fallback material. It checks exact before/after environment equality around its child launches, proves removal of inherited PGPASSWORD from an injected child, and launches an uninjected sibling. Real parent credential values are not read; the launcher removes inherited CVFLOW_TEST_PASSWORD/PGPASSWORD from each synthetic child and never calls persistent environment setters. Unrelated environment settings are retained.

### Fresh final results

| ID | Check | Result |
| --- | --- | --- |
| 1 | Available-identity DPAPI valid round-trip | BLOCKED — protection API failure |
| 2 | Modified ciphertext rejected | BLOCKED — valid DPAPI round-trip unavailable |
| 3 | Invalid ciphertext rejected | BLOCKED — dependent DPAPI verification unavailable |
| 4 | Restricted isolated storage directory | PASS |
| 5 | Native private stdin delivery/format validation | PASS |
| 6 | Missing stdin rejected with actual process exit 10 | PASS |
| 7 | Malformed stdin rejected with actual process exit 17 | PASS |
| 8 | Finite timeout; only own synthetic child killed | PASS |
| 9 | Failure exit 17; pre-error stdout and stderr retained independently | PASS |
| 10 | Synthetic credential absent from launch arguments | PASS |
| 11 | Synthetic credential absent from captured stdout | PASS |
| 12 | Synthetic credential absent from captured stderr | PASS |
| 13 | Injected primary privately matches intended synthetic value | PASS |
| 14 | Inherited synthetic fallback excluded from child | PASS |
| 15 | Synthetic controller's parent environment unchanged | PASS |
| 16 | Uninjected sibling receives no injected primary | PASS |
| 17 | Disposable directory removed; cleanup target constrained | PASS |
| 18 | Wrong SID and simulated missing capability gates fail closed | PASS |
| 19 | Unexpected output rejected despite zero process exit | PASS |

**Final complete run: 16 PASS, 0 FAIL, 3 BLOCKED, 0 SKIPPED.** IDs 1–18 are the requested matrix; ID 19 is the additional output-contract check. Three complete synthetic runs were made as sanitized failure metadata and the recording-policy gate were refined; each produced the same counts. Counts above are per final run, not an inflated aggregate. All three source files passed PowerShell parser validation with zero errors.

Operator-context execution and genuine cross-user DPAPI testing were not performed and are separately NOT VERIFIED; neither is counted as PASS or a runner skip. ID 18 checks refusal logic, not successful encryption under a different identity.

## Logging, exposure, and cleanup limits

The runner checks visible Windows PowerShell/pwsh transcription and module-logging policy keys before generating material. No enabled policy was detected. Enabled module logging causes a stop because parameter-binding events could record Payload/SyntheticSecret values. Diagnostic preferences are checked; mandatory controls are never disabled. Source contains no generated secret literals, shell-history commands containing values, debug/verbose value output, clipboard calls, or plaintext file writes.

These checks are not proof of the absence of active/manual recording, endpoint monitoring, privileged process inspection, dumps, or runtime instrumentation. The synthetic secret necessarily exists temporarily in managed memory and pipe buffers. The injected environment is plaintext and visible to sufficiently privileged inspection. CurrentUser DPAPI would not protect against a compromised same-user context or host administrators. This POC does not claim zero exposure.

Child stdout/stderr stay private to the launcher and are scanned for the synthetic value; only categories and booleans escape the module. A terminating synthetic child emitted benign markers before failure, and both were captured. The malformed-input child suppresses the raw JSON exception. No child was deliberately made to print a generated credential.

Process/crypto resources and stdin pipes are disposed; mutable buffers are cleared where practical. All three uniquely named disposable directories were removed after their respective runs, leaving **zero disposable directories**. Because protection failed before file writing, no ciphertext artifact was created; successful deletion of a persisted encrypted credential is not claimed. No plaintext artifact path is used. Managed strings, internal copies, pagefiles, or forensic remnants cannot be reliably erased or ruled out.

## Files and preserved boundaries

Created only:

- scratch/task023f3-credential-poc/Poc.psm1 — isolated launch, identity, ACL, and checked cleanup helpers.
- scratch/task023f3-credential-poc/child.ps1 — harmless categorical synthetic children/controller.
- scratch/task023f3-credential-poc/run-poc.ps1 — synthetic generation, DPAPI/transport tests, recording gate, and sanitized results.
- scratch/task023f3-credential-poc/verification.json — final categories, counts, identity/platform metadata; no values, blobs, or fingerprints.
- scratch/task023f3-credential-poc/protected-file-metadata.json — before-run filenames/size/timestamps only.
- docs/agent/task023f3_credential_handoff_poc_report.md — this report.

The two standardized wrappers, TestConnectionHelper, and files under scratch/task023f3-auth retained their recorded size/modification metadata. Their contents were not used as credential sources. Metadata comparison is a scoped preservation check, not a comprehensive filesystem audit. No preexisting source was edited; the prior test-harness revision remains a separate pending task.

No PostgreSQL connection, psql execution, ALTER ROLE, verifier read, HBA edit/reload, database/schema/role/grant mutation, real test suite, WSL command, network configuration, service restart, dispatcher/workflow activation, automation provisioning, installation, elevation, or external-provider action occurred.

## Next operator action and future approval gates

An operator-context synthetic rerun is required to establish DPAPI feasibility. It must run under the already authorized ADMIN Windows context, still use only this isolated POC directory, and remain subject to recording/ACL gates. Codex must not elevate or impersonate to do that. Safe POC command, for the operator to run if approved in that context:

```powershell
pwsh -NoProfile -NonInteractive -File D:\CVFlow\scratch\task023f3-credential-poc\run-poc.ps1
```

A successful rerun under one operator identity would still not establish genuine cross-user isolation unless a second already-authorized identity is separately tested. PowerShell 5.1 compatibility of this implementation is not claimed: the driver uses pwsh's ArgumentList API.

This POC establishes no PostgreSQL password handoff or authentication correctness. Before real rotation, explicit approval must cover a reviewed real handoff implementation, the private store location/ACL and recovery/deletion procedures, logging safeguards, and changing only cvflow_test_user's password. Any session logging controls need review; this POC changed none. HBA edits/reloads/authentication probes require a distinct operational approval; database-writing regression requires another. The unknown previous role password cannot be restored merely by reverting HBA.

AGENT LEARNINGS APPLIED: LEARN-001/002/006 separate real native-process evidence from blocked DPAPI/operator/PostgreSQL work; LEARN-004 reuses installed PowerShell/.NET APIs without dependencies. New learning candidate: a visible DPAPI CurrentUser API did not establish usability in this sandbox identity; its actual Protect call failed. No AGENT_LEARNINGS.md change.

**PARTIALLY VERIFIED. Stop after the report. No password rotation or authentication hardening is authorized by this POC.**

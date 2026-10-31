# B5-A02 — non-launching ADMIN fixture review

2026-10-03 (Asia/Bangkok). **Verdict: limited non-launching assessment/refusal fixture is designable; complete positive acceptance is BLOCKED by the supported runner-context contract.** Only this report was created. No fixture was created, compiled or executed; no production source, helper, historical evidence or policy was changed.

## Evidence and provenance

Fresh evidence is read-only inspection of `D:\CVFlow\scratch\task023f3-credential-handoff\B5WslTransport.cs`, `Handoff.psm1` and `b5-wsl-tests.ps1`. Implementation rules and relevant agent learnings were consulted. Previous reports remain historical evidence, not this task's test results.

The operator reports a matching ADMIN SID ending 1002, pinned PowerShell 7.6.5/64-bit host, valid Microsoft wsl.exe signature and TrustedInstaller owner, silent Debug/Verbose preferences, twelve unconfigured logging-policy settings, no inspected source/ancestor reparse points and matching helper SHA256. These are **operator-reported observations**, not independently verified acceptance results. No fresh identity or policy acceptance probe was performed in this review.

The source scans four policy values over two hives and two PowerShell families: sixteen potential locations. The reported twelve observations do not establish coverage of every source-defined location unless the exact inventory is reconciled. The source also checks host ancestors and helper loaded-body/command origins; matching file SHA alone does not prove those loaded origins.

## 1. Helper success-stream output

`Handoff.psm1:5` defines Test-HandoffPolicy. It evaluates platform/version, actual SID and required policy fields and throws on refusal. Its successful path contains **no return value, bare value expression, Write-Output or other emitting command**. Conditions are consumed by if statements; foreach itself contributes nothing when its body emits nothing. By inspection, successful completion should produce zero success-stream objects.

Get-HandoffPolicy at line 14 deliberately returns a hashtable; AssessmentScript assigns that output to `$policy`, so it is not forwarded as assessment output. The unsuppressed Test-HandoffPolicy invocation at `B5WslTransport.cs:88` therefore does not, in the inspected implementation, introduce an extra successful result.

ValidateAssessment at line 108 requires exactly one string `A02_READY` and no error-stream flag. No helper-output defect was found by source review; runtime count remains unverified here. Replacing the helper with one that emits true or other output would not be a valid acceptance setup: loaded helper origin/body checks should reject replacement, and output shape must remain strict. Do not broaden ValidateAssessment or edit Handoff.psm1 to address an unobserved defect.

A future eligible-host check may capture the real helper's success output count as metadata only, with actual independently obtained policy and real SID. It must verify helper origin first, not feed invented policy flags or suppress observed extra results to obtain a PASS. Unexpected output should fail that assertion.

## 2. Complete launch path

1. Public Run (`B5WslTransport.cs:138`) invokes AssertLaunchPrerequisites immediately.
2. The gate checks actual fixed ADMIN SID and explicit username/mode/UID/GID, then AssessCaller obtains the actual current runspace and invokes the fixed AssessmentScript synchronously.
3. Assessment checks host, command/source/helper origins, reparse paths and policy. It then demands a matching real ExternalScriptInfo frame for the fixed runner, matching bound LinuxUser, present OrdinaryUserConfirmed, and bound Action equal to Preflight or Test (lines 91–100).
4. **Signature and TrustedInstaller checks come after that frame requirement.** A standalone refusal cannot prove these later branches ran.
5. ValidateAssessment enforces its strict result contract. Run then validates deadlines/dummy shape and executable existence before calling private Execute.
6. Execute constructs Process/ProcessStartInfo and fixed arguments/environment; those constructions do not start a child. It repeats the complete gate immediately before the sole `process.Start()` at line 198. There is no preceding await; both assessments execute on the original call thread. First protocol await follows at line 200.
7. After launch, pumps/protocol/cancellation and finally handle streams and the Windows child. A second-gate refusal is caught as TRANSPORT_FAILURE rather than reaching Start. LinuxCleanupVerified remains false.

Runner Preview returns before importing/compiling or calling Run. Runner Preflight and Test both call Identity Run at `b5-wsl-tests.ps1:32`. Test later calls scenario Run at line 44 and can create synthetic scope/dummy material. Thus neither action is an allowed route for this fixture. The approved action string passed to Run's mode is not the same as the prohibited runner Action.

## 3. Smallest safe future fixture

The limited fixture can be designed without changing the supported security contract, but is **not prepared as executable code under this report-only task**.

- Require a fresh actual ADMIN host with exact SID, pinned executable, version/bitness and usable caller runspace before assessment. Stop on mismatch; no substituted identity or new runspace presented as original context.
- Read and parse current source; compile an isolated namespace copy in memory. Preserve the SID, fixed paths, AssessmentScript, helper/policy/provenance evaluation and caller-frame checks byte-for-byte apart from the namespace change.
- Require exactly one known native launch expression before transformation. Replace only `process.Start()` with a private unconditional counter sink returning false, or throwing a dedicated categorical test exception. The sink must contain no Process.Start call, callback or alternate process API. Reject unexpected source structure; never compile an untransformed fallback.
- Review the transformed copy for every process-creation route, including static Process.Start or alternate APIs, and ensure only the fixed inert sink is reachable. Keep production type separate; never preload a replacement under the production namespace, load the real runner, or intercept its types to imitate an approved frame.
- Do not copy the historical harness's synthetic SID/assessment substitutions. Import only the inspected pinned helper in-process after origin checks; no external tooling/process invocation. Do not run a fixture from a forged runner filename, rewrite a call-frame predicate or pass a fabricated confirmation.
- Use only pure Identity-mode inputs (`uid=-1`, `gid=-1`, empty dummy) for standalone copied Run refusal tests; do not generate synthetic credentials/scopes. Require explicit input strings without claiming the Linux account exists or is suitable. No Linux identity can be verified offline.
- Independently read permitted signature/owner/reparse/policy metadata because a missing frame blocks those later assessment branches. Label those as component observations, not full gate acceptance. Capture result/error counts and categorical verdicts only, not raw policy/error contents or arbitrary stream data.

This design guarantees the fixture's launch boundary is inert by construction and reviewed transformation, not merely by relying on a prerequisite denial. Nevertheless, the unchanged complete assessment should refuse a standalone fixture: the required approved runner frame is absent. Fake-sink count must remain zero in that refusal test. A claim that it reached the sink would require investigation, not automatic acceptance.

Do not use arbitrary reflection to set private state, synthesize assessment output or manipulate DefaultRunspace/call frames as an acceptance mechanism. Private-method inspection/component invocation can expose the unchanged assessment for diagnosis, but does not establish the supported Run context or legitimate positive acceptance.

## 4. Safe assertions versus blocked assertions

All entries below are proposed checks, **not executed results**.

| Assertion | Safely verifiable later in real ADMIN host? | Evidence limit |
|---|---|---|
| Exact actual SID/path/version/bitness/runspace | Yes, read-only | Does not prove full gate acceptance |
| Real loaded helper origin, pinned file/body | Yes, in-process | Origin check itself needs execution and command-shadow review |
| Real helper emits zero successful objects | Yes, actual policy/identity, captured output count | No helper/source alteration or output suppression |
| All source-defined logging policy locations and diagnostic preferences | Yes, read-only | Reconcile operator inventory; report categorical state |
| Actual signature/owner/reparse prerequisites | Yes, separate read-only component checks | Not evidence that complete gate reached those branches |
| Production code copy compiles with one unconditional inert sink | Yes, memory only, future authorization | No original production type invocation |
| Standalone copied Run refuses absent approved frame with zero sink calls | Yes | Expected denial, not positive acceptance |
| Malformed assessment rejection | Only as isolated synthetic/component testing | Must not count invented READY/identity as real ADMIN acceptance |
| Preview preserves non-launching behavior | Source inspection now; later Preview execution possible | Preview does not exercise gate or approved Preflight/Test frame |
| Real approved runner frame and actual operator confirmation | **BLOCKED** | Required actions are explicitly forbidden; no equivalent Preview frame |
| Valid unchanged complete assessment reaches fake sink | **BLOCKED** | Cannot satisfy required frame honestly under current restrictions |
| Second complete launch-time gate passes in approved context | **BLOCKED** | Positive Run cannot reach Execute without that frame |
| Linux identity, transport and A03 cleanup | **BLOCKED** | No WSL execution; no containment implementation |

The previous harmless frame fixture changes the expected filename for a component test. It does not satisfy this task's real-frame requirement. Likewise the historical positive fake-sink control supplied synthetic assessment acquisition; it is not real ADMIN acceptance.

## 5. Supported-contract conflict and stop

The current contract ties acceptance to invoking the actual runner with Preflight/Test. This task forbids both invocations and forbids forged frames/confirmation. Namespace isolation plus an inert sink does not remove that contradiction. Invoking Preview, renaming a fixture to the runner, replacing the frame predicate, synthesizing A02_READY or preloading an altered production type would not be an authorized solution.

**A complete positive non-launching acceptance fixture therefore requires a separately approved change to the supported security contract or an explicit change in allowed verification scope.** No such change is implemented or selected here. A future proposal might separate read-only prerequisite assessment from transport invocation while preserving actual identity/origin/user-attestation enforcement; its precise contract must be reviewed before source changes. Do not add a bypass flag, caller-provided verification object or an offline action opportunistically.

## Results, risks and next boundary

Executed acceptance assertions: **0 PASS / 0 FAIL**; no fixture execution. Design blockers: complete real runner-context acceptance, positive fake-sink reachability and A03/runtime proof. These are not runner-generated test counts. Fresh findings are static source observations only.

Runtime path remains a cache-managed pinned host dependency; operator-reported current match does not prove stability across cache updates. Same-process ADMIN/source trust, file check/use races and logging visibility limits remain. No report converts these into independently verified acceptance.

Next safe action: review/approve the limited component/refusal fixture if useful, or explicitly authorize a concrete security-contract proposal for genuine non-launching assessment. That approval must state new-file/source scope and must preserve the prohibition on real process launch. **A03 remains BLOCKED; B5 transport NOT VERIFIED.**

AGENT LEARNINGS APPLIED: LEARN-001/002/006 — distinguish operator observations, source conclusions, synthetic fixtures and unexecuted acceptance. No rule file changed and no new learning claimed.

**STOP — report only; no bypass or fixture implementation.**

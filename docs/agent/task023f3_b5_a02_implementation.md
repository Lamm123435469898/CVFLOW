# TASK023F.3 — B5-A02 offline implementation

2026-10-03, Asia/Bangkok. **A02 supported-API gate implemented and tested offline; eligible ADMIN acceptance remains unverified. A03 BLOCKED. B5 transport NOT VERIFIED.**

## Files changed

Under `D:\CVFlow\scratch\task023f3-credential-handoff\`:

| File | Change |
|---|---|
| B5WslTransport.cs | Complete internal prerequisite gate at public Run entry and immediately before the sole process.Start; fixed current-runspace assessment and strict response validation |
| b5-wsl-tests.ps1 | Delegates security checks to Run; rejects legacy loaded types by gate revision; isatty verdict requires IdentityVerified |
| test-b5-a02-offline.ps1 | New isolated offline tests; copied production code has its sole native launch replaced before compilation with a counting sink; no production test hooks |
| b5-a02-frame-fixture.ps1 | New harmless external-script call-stack fixture; exercises actual bound parameters and operator-attestation frame predicate |

This report is the only new docs/agent file. No Handoff.psm1, B2/B3/B4, emulator, application, database, service, n8n or frontend source was edited. Existing historical evidence was not overwritten.

## Implementation

The public Run signature accepts no policy dictionary, verification boolean, bypass token, callback, executable override or caller-selected SID. It calls AssertLaunchPrerequisites, which enforces fixed ADMIN identity and existing username/mode/UID/GID validation, then evaluates a fixed internal assessment in the actual current PowerShell runspace. Missing/unusable runspace or malformed/errored assessment fails closed with a categorical exception.

Execute has no await before its second complete gate and sole Start call. Therefore that assessment runs synchronously on the original calling thread; no DefaultRunspace inheritance on async continuations is assumed. The fake-sink positive control observed two assessments before one fake start. Transport reads/writes remain asynchronous after launch.

The assessment enforces:

- Exact existing approved pwsh path `C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe`, 64-bit process, PowerShell 7+ and FullLanguage context. Missing/changed host is denied rather than silently selecting another installation.
- Fixed `C:\Windows\System32\wsl.exe`, valid Microsoft Authenticode signer, TrustedInstaller owner, fixed source root and no reparse ancestors/files. Runner is now included in checked source files.
- Prerequisite command resolution must produce CmdletInfo from the installed host directory; shadowed functions/aliases are refused.
- Handoff.psm1's reviewed source SHA256 is pinned (source bytes only, not secret material). Both policy helpers must originate from that exact module path and their loaded bodies must match its parsed definitions. Missing/replaced/shadowed helpers deny.
- Existing policy helper checks plus explicit native registry validation: enabled, unknown-typed or invalid stored logging values deny; absent policy values retain the established absent-setting semantics. Registry reads use DoNotExpandEnvironmentNames. Actual current diagnostic preferences are evaluated through the existing helper in the current runspace.
- Ordinary-user suitability remains an explicit operator attestation. The gate obtains it from the actual ExternalScriptInfo call frame for the fixed runner, with matching LinuxUser, explicit Preflight/Test action and present OrdinaryUserConfirmed switch. The public API does not accept an assertion that verification already happened. Direct calls outside that supported runner context fail closed. Numeric identity checks and separate fresh Linux identity observation remain required.

The runner keeps early identity/path checks before importing/compiling and preserves Preview's early exit. Its former duplicate prerequisite function was removed; Run now owns the complete launch gate. B2 private synthetic scope operations and their ACL enforcement remain unchanged. Existing input/deadline validation, fixed distro/arguments, cleared child environment, bounded streams, categorical errors and UNKNOWN submission behavior remain intact.

GateRevision prevents the updated runner from quietly reusing the older already-loaded class. It is a compatibility marker, not a security token. A fresh approved host is still required after source updates.

## Executed verification

Fresh final command executed the new offline harness with existing installed PowerShell and propagated its exit code:

```powershell
$a02Json = & 'D:\CVFlow\scratch\task023f3-credential-handoff\test-b5-a02-offline.ps1'
$a02Exit = $LASTEXITCODE
$a02Json | ConvertFrom-Json | Select-Object Kind,RealWslLaunches,PASS,FAIL,BLOCKED
exit $a02Exit
```

**Final suite: 39 PASS / 0 FAIL / 2 BLOCKED. Exit code: 20. Real WSL launches: 0.** Named results are emitted to stdout; no historical result file is written. Check names go to stderr; no raw exception/policy/credential content is printed.

Coverage and limits:

| Evidence | Actual coverage |
|---|---|
| Production compilation; assessment/runner/harness parsing | Existing PowerShell 7.6.5/.NET 10.0.11 in-memory compilation and syntax |
| Isolated compiled source copy | Exact-count guard requires one process.Start and replaces it with a counter returning false; production type has no configurable fake sink |
| Direct Run negative cases | Wrong SID, missing context, refused/null/empty/boolean/multiple/incorrect assessment, error stream and invalid usernames deny with zero instrumented starts |
| Positive synthetic control | Valid synthetic assessment reaches only the fake sink, after both complete gate call sites; ensures tests are not passing solely because every route is inert |
| Real current-context assessment text | Shadowed prerequisite cmdlet and replaced helper rejected; unchanged pinned helper bodies accepted by origin validation; unsupported host predicate rejected |
| Actual predicates with synthetic metadata | Unknown/disallowed logging, invalid signature/owner, reparse source and missing operator attestation rejected; explicit fixture call-frame accepted |
| Runner behavior | Actual Preview branch executes without launch; actual isatty predicate refuses unverified default fields and accepts verified non-TTY fields |
| Existing pure input behavior | Valid explicit identity accepted; invalid user, prefilled identity-preflight IDs and unknown scenario rejected |

The tests of signature/owner/source denial execute production predicates against synthetic metadata; they are not real executable provenance verification. Missing-context public-Run testing uses the isolated copy; real approved-host context remains a separate gate. Copied-code tests substitute only assessment acquisition/SID/context fixtures and the launch sink; actual assessment predicates and helper origin checks are also tested separately. This is stronger than source-string inspection but is not end-to-end ADMIN launch validation.

Two BLOCKED entries:

1. Eligible ADMIN complete real provenance/runspace acceptance.
2. B5 Linux transport and A03 containment.

Nine additional source/evidence preservation comparisons matched their pre-edit SHA256 values with **0 mismatches**: Handoff.psm1, B4ProtocolTransport.cs, RotationAdapter.psm1, SyntheticTransport.psm1, b5-static-results.json, b5-wsl-emulator.py, b3-synthetic-results.json, b4-synthetic-results.json and synthetic-results.json. These are separate preservation checks, not additional transport passes. Other files were outside the write operations.

The historical test-b5-static.ps1 was deliberately not executed: it writes historical b5-static-results.json and contains old source-shape assertions about the CLI checks. Both remain unchanged. New offline evidence is this report and the fresh harness output, not a rewritten historical 21-pass record.

## Failed development checks

- Initial compilation failed because CanUseDefaultRunspace was accessed through an instance. Corrected to the static Runspace API; final compilation passed.
- First complete suite: **31 PASS / 1 FAIL / 2 BLOCKED**. The replaced-helper test found that StrictMode could raise on null Module before the intended categorical helper-origin refusal. Added explicit null-module rejection; subsequent suite was 32/0/2.
- Expanded test suite was interrupted twice after its owner-predicate fixture recursed due to a PowerShell dynamic-scope variable collision with the Refused helper's Body parameter. Only the owned offline PowerShell test process was interrupted; no service or WSL process existed. Renamed/precompiled the fixture predicate. These interrupted runs have no completed count and are not counted as passing.
- Final expanded suite after the fix and revision guard: **39/0/2**, observed exit 20.

No failure was hidden or converted into a transport PASS. No real credential was generated, read or passed to these tests; all identity/policy/frame inputs were synthetic or safe metadata.

## Remaining A02 risks

This closes the supported public API's omission of CLI prerequisites in source, with negative and synthetic integration evidence. It does not sandbox hostile code running as ADMIN: source replacement, reflection and same-process runspace manipulation remain outside that trust model. Cmdlet assembly-directory and helper-body/path checks depend on the approved installed-host/source custody. File checks and subsequent process creation are not atomic executable pinning.

The exact installed pwsh path and pinned Handoff source are deliberately restrictive. A legitimate host relocation or helper edit requires review; it must not be fixed by disabling origin checks. Manual transcripts/host tracing/security agents are not exhaustively detected by policy keys/preferences; no zero-exposure claim is made. No actual WSL signature/owner acceptance or full ADMIN assessment was exercised here.

The fixed-runner call-frame requirement narrows direct public invocation: callers cannot separately provide a suitability flag to Run. External automation must use the reviewed runner; arbitrary C# host use is refused. The frame predicate was tested using a harmless distinct external-script fixture, not by executing a WSL-capable runner action.

## Remaining B5 acceptance groups

| Original group | Current status |
|---|---|
| 1 — exact distro/ordinary user | BLOCKED/unverified; explicit Linux identity not probed |
| 2–5 — redirected/distinct streams, prompts and flushing | Historical source preparation only; no fresh WSL evidence |
| 6–9 — EOF, unexpected output, bounds, Unicode | No actual transport execution; preserved source behavior only |
| 10–12 — timeouts and cancellation/cleanup | BLOCKED pending independently safe Linux cleanup |
| 13 — Linux descendant containment or explicit BLOCKED | **BLOCKED**; no supervisor/verifier implemented |
| 14–15 — secret-free arguments/no persistence | Existing constraints preserved; no new actual Linux observation |
| 16 — SID/logging/ACL gates | A02 offline implementation and negative checks completed; real eligible ADMIN/provenance acceptance still unverified |
| 17 — no database/service calls | Source boundary preserved; no such calls performed |
| 18 — B2/B3/B4 regressions | Historical evidence preserved; not rerun |

The original 18 groups are not replaced by the 39 offline assertions. B5 cannot be marked verified while group 13 and runtime evidence remain blocked.

## Exact next approval

Separately authorize an **ADMIN-context offline end-to-end gate acceptance check using a non-launching sink**, in a fresh approved host, to verify real policy/helper/provenance assessment and fixed runner context without starting WSL. Any harness changes needed for that proof must be explicitly scoped; do not invoke Preflight/Test as an offline shortcut because those supported actions can launch WSL after acceptance.

Before any WSL transport tests, separately resolve/review A03 containment and approve explicit Linux identity/preflight and bounded harmless scenarios. This implementation grants no WSL, psql/PostgreSQL, credentials/vault, HBA, provisioning, service, n8n, frontend or live-provider authority.

AGENT LEARNINGS APPLIED: LEARN-001/002/006 — preserve failed-run evidence, separate offline checks from runtime and leave blocked gates visible; LEARN-004 — existing installed tooling only. New learning candidate: offline PowerShell fixture predicates must avoid dynamic-scope parameter-name collisions; agent rules not edited.

**STOP — A02 implemented/offline tested; ADMIN acceptance unverified; A03 BLOCKED; B5 NOT VERIFIED.**

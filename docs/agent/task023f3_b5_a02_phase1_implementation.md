# TASK023F.3 — B5-A02 implementation Phase 1

2026-10-03 (Asia/Bangkok). **Assessment/launch separation implemented; offline tests passed with blocked acceptance gates. Signature trust remains unverified, so complete environment readiness and all transport launches currently fail closed. A03 BLOCKED; B5 runtime NOT VERIFIED.**

Authority: original Phase 1 request at `C:\Users\ADMIN\.codex\attachments\f4623ad3-1c40-4cc3-9aca-4d9a0903e61f\Pasted text.txt`. Required source, redesign/fixture-review reports, master prompt, implementation rules, learnings and architecture were consulted. Historical results were not reused as fresh evidence.

## Exact changed files

| Absolute file | Locations / change |
|---|---|
| `D:\CVFlow\scratch\task023f3-credential-handoff\B5WslTransport.cs` | Line 15: immutable informational type; line 33: revision; line 39: environment evaluator; line 103: separate authorization evaluator; lines 126–153: strict decoding/shared execution/public assessment; lines 155,177,236: complete gates and launch boundary |
| `D:\CVFlow\scratch\task023f3-credential-handoff\b5-wsl-tests.ps1` | Line 29: revision compatibility only; no new action or invocation path |
| `D:\CVFlow\scratch\task023f3-credential-handoff\test-b5-a02-phase1-offline.ps1` | New isolated, in-process offline harness; unconditional native-sink replacement before compilation |
| `D:\CVFlow\docs\agent\task023f3_b5_a02_phase1_implementation.md` | This new report |

Handoff.psm1, existing tests/reports/results, emulator, B2/B3/B4, architecture, application and database files were not modified. No supervisor/verifier was implemented.

## Before and after flow

Before:

```text
Run → combined SID/request/environment/runner-frame gate
    → request bounds → Execute
    → same combined gate → sole Start → async transport
```

The runner-frame requirement preceded signature/owner checks, blocking standalone complete assessment.

After:

```text
AssessPrerequisites() → actual SID → actual current runspace
                     → fixed environment evaluator
                     → immutable informational outcome; no transport call

Run → actual SID + request validation
    → fresh environment evaluation → genuine transport authorization
    → request bounds → Execute (synchronous up to Start)
    → same complete gate again → sole Start → async transport
```

Environment evaluation no longer depends on a runner frame. The transport authorization evaluator still demands the genuine fixed ExternalScriptInfo path, matching bound LinuxUser, explicit OrdinaryUserConfirmed and bound Preflight/Test action, with command-origin validation. Public Run accepts no assessment result or callback. Assessment sets no permit, token, cache or mutable trusted state.

The informational type has getter-only Status/Reason, LaunchAuthorized permanently false, LinuxIdentity=NOT_ASSESSED and LinuxContainment=BLOCKED. Its internal constructor is not a public verification-object entry point. No method accepts that object as launch authorization. Assessment denial returns categorical diagnostics rather than raw exceptions.

## Signature prerequisite: deliberate fail-closed limitation

The authorization prohibits network operations, and no strictly offline signature verification method was established from the installed tooling in this phase. Get-AuthenticodeSignature can delegate to platform trust machinery; its name alone does not establish absence of retrieval/network activity. It is **not invoked** by the new assessment path.

The evaluator retains host/source/helper/policy checks and independently checks wsl.exe TrustedInstaller ownership before producing `ENV_SIGNATURE_OFFLINE_UNVERIFIED`. It never emits ENV_READY in the current Phase 1 implementation. The public assessment reports SIGNATURE_OFFLINE_UNVERIFIED if it reaches that point; earlier unknown/failed prerequisites yield categorical refusal. Neither status authorizes launch.

**This is not completed signature validation.** Signature/Microsoft signer acceptance is intentionally unavailable until a separately reviewed offline trust method is implemented. No revocation check was disabled, trust configuration changed, operator report treated as a substitute, signature bypass introduced or alternate executable selected. This restrictive outcome makes previously potentially launchable paths refuse; it must not be concealed as successful environment assessment. Phase 1 achieves the contract split, while positive acceptance remains blocked by signature capability and actual ADMIN evidence.

There is one strict internal string decoder for environment/authorization outputs. It requires exactly one recognized string and no error-stream flag. Authorized and informational markers have different meanings. No output suppression was added to Handoff.psm1, whose current successful policy helper emits nothing by source inspection.

## Preserved security invariants

- Actual fixed ADMIN SID remains mandatory; no synthetic identity in production or new tests.
- Exact pinned host, fixed WSL executable/source root, reparse checks, loaded cmdlet/module origin, pinned helper SHA/body and logging-policy inspection remain in the shared evaluator.
- Unknown/unreadable/malformed facts deny. Missing runspace is not replaced by a new default runspace. Current-runspace evaluation is synchronous; no async context inheritance is assumed.
- Run preserves explicit user/scenario/UID/GID, deadline/dummy bounds and fixed launch arguments. Launch authorization is private and separate from the public informational API.
- Both gates remain mandatory, including the second gate immediately before the sole Start with no preceding await.
- Preview remains its original early non-launching branch. Runner revision was updated to refuse incompatible loaded types.
- Existing bounded transport/environment sanitization/output classification remains unchanged after the launch boundary. Current signature uncertainty prevents reaching that boundary in production.

## Safety review before test execution

The entire new harness was reviewed before invocation. Its reachable operations are fixed local source reads, PowerShell parsing, installed in-process Add-Type, reflection, pure validation and negative calls against the isolated compiled type. There are no external tool invocations, services, registry writes or credentials/scopes.

Before any compilation, it requires one recognized namespace and exactly one `process.Start()` expression, changes the namespace, unconditionally replaces that expression with a private counter sink, and rejects remaining native Start expressions. There is no fallback to compiling untransformed source. The sink increments and returns false; it cannot start anything. All test calls use this copy, not the production transport type. No SID or assessment acquisition is substituted, no runner frame is fabricated, and no trusted callback is introduced into production.

Actual assessment/Run negative checks execute only if the current SID differs from the approved SID; they therefore refuse before environment evaluation. On an eligible ADMIN session the harness skips actual positive execution and records its exclusion. Fixed evaluator/authorization scripts are parsed but not executed by this phase's tests. The prior harness with synthetic SID/assessment/frame behavior was not run or edited.

## Fresh executed results

Fresh final command used the existing tool-managed PowerShell host, with no child tool launched by the harness:

```powershell
$phase1Output = & 'D:\CVFlow\scratch\task023f3-credential-handoff\test-b5-a02-phase1-offline.ps1'
$phase1Exit = $LASTEXITCODE
$phase1Output | ConvertFrom-Json | Select-Object Kind,RealProcessLaunches,FakeSinkCalls,PASS,FAIL,BLOCKED
exit $phase1Exit
```

**Final results: 29 PASS / 0 FAIL / 3 BLOCKED. Observed exit code: 20. FakeSinkCalls: 0. No real verification process launch was issued.** This is Phase 1 offline evidence, not ADMIN/runtime acceptance.

The preceding run was 28/0/3. One additional AST assertion then checked that the current evaluator cannot silently emit ENV_READY while signature support is missing; the final rerun was 29/0/3. There were no failed assertions or compilation failures in these Phase 1 runs.

Executed coverage:

- In-memory compilation of the transformed isolated copy; environment, authorization, runner and new harness syntax.
- Public parameterless API, getter-only informational properties, Run's request-only argument types and no additional public launch entry.
- Assessment call graph separation, separate unchanged genuine authorization predicates, both launch-gate call sites and no await before the gate/sink.
- No signature cmdlet execution in the environment AST; explicit blocked signature result and absence of an emitted ready marker.
- Actual strict output decoder rejects null, empty, wrong type, multiple, unknown and errored results; recognizes only an allowed categorical BLOCKED result in its positive decoder control. This is decoder-unit evidence, not a positive trusted assessment.
- Actual non-ADMIN assessment refusal, then copied Run refusal with zero sink calls; public report cannot become an input permit.
- Existing pure username validation and valid explicit lexical input; helper hash pin and runner revision/Preview branch ordering.

Three BLOCKED entries: strictly offline signature verification/positive environment assessment; genuine ADMIN positive acceptance excluded from Phase 1; A03 and original B5 runtime transport.

Compilation and executed decoder/negative checks are runtime evidence for those narrow behaviors. Gate adjacency/call-graph checks are source analysis, not proof that every security control is immune to a hostile host. No valid complete gate reached the fake sink because actual identity and signature conditions were not fabricated.

Nine separate preservation comparisons matched prior source/evidence hashes, with zero mismatches: Handoff.psm1, B4ProtocolTransport.cs, RotationAdapter.psm1, SyntheticTransport.psm1, b5-static-results.json, b5-wsl-emulator.py, b3-synthetic-results.json, b4-synthetic-results.json and synthetic-results.json. These are preservation checks, not additional suite/transport passes. No historical result file was overwritten. Existing old source-shape tests may require future authorized maintenance; they were not rerun because their contract/evidence behavior differs.

## Limitations and hardening proposal

- Signature capability is deliberately fail-closed. A cached/offline trust implementation must preserve signer and revocation requirements and report missing evidence, not ignore network-related trust semantics. It requires separate review/implementation approval.
- The runner's **content is not cryptographically pinned**. Its fixed path/ExternalScriptInfo is supported invocation intent under trusted local source, not a strong defense against malicious ADMIN/source replacement. No runner hash or new custody requirement was silently introduced.
- Concrete future hardening proposal: review a manifest of approved runner/launcher/emulator source digests, verify loaded source content against it in a fresh host before treating a runner frame as approved, and inspect effective write custody. Decide update/rollback ownership explicitly. This needs separate approval and must not automatically alter ACLs or freeze source revisions as part of Phase 1.
- TOCTOU remains between file/path/owner checks and later native launch. Rechecking adjacent to Start reduces staleness but is not atomic binary pinning.
- The PowerShell executable is pinned to a cache-managed absolute path; host relocation/update can deny assessment. No PATH fallback is introduced. Stable installed-host policy needs separate approval.
- Helper-local versus caller-local diagnostic preference visibility and nested current-runspace compatibility need genuine-context testing. Policy keys/preferences do not exhaustively prove absence of host/security-agent tracing. Loaded command directory/body checks are not a sandbox against concurrent same-process tampering.
- Read-only API assessment is not a Linux account suitability check or a signed record of user approval. No credential, environment-secret, network, registry/HBA/database or service operation occurred.

## Later manual assessment — instructions, not executed

Only after separate explicit manual assessment approval, in a fresh real ADMIN host matching the fixed SID and pinned path:

1. Verify identity, version/bitness and source/helper provenance before loading. Stop on mismatch. Do not elevate or switch identity as a workaround.
2. Import the fixed inspected Handoff.psm1 and compile/load the current B5WslTransport.cs in-process, using a fresh host rather than an existing legacy type.
3. Call only `[CvFlowB5.WslTransport]::AssessPrerequisites()` and capture its immutable categorical result. Do not invoke Run or runner Preflight/Test, and do not invent a Linux confirmation to assess environment prerequisites.
4. With the present Phase 1 code, expect BLOCKED: either an earlier prerequisite refusal or SIGNATURE_OFFLINE_UNVERIFIED. This cannot yield genuine positive acceptance until the signature capability is separately implemented and validated. Operator-reported prior signature success is not a substitute.
5. Positive assessment must eventually show complete actual host/helper/policy/owner/signature evidence under the strictly offline plan while LaunchAuthorized remains false. Its success still does not authorize transport or bypass either gate.

No operator command has been executed by this task. Implementing the offline trust method and running actual ADMIN positive assessment are the next approval boundaries; source custody hardening is separate. A03 resolution and any bounded WSL test remain separately authorized future work.

**A03 remains BLOCKED. Original B5 runtime groups remain NOT VERIFIED, including actual Linux identity/streams/TTY, EOF, Unicode, timeout/cancel/flood and descendant cleanup. Group 16 has limited new offline split/negative evidence only; no complete ADMIN acceptance. Group 18 historical regressions were not rerun. No A02/B5 PASS claim.**

AGENT LEARNINGS APPLIED: LEARN-001/002/006 — preserve historical results, distinguish executed narrow checks from source analysis and disclose blocked positive acceptance; LEARN-004 — installed in-process tooling only. No learning/rule file changed.

**STOP — Phase 1 split implemented and safely tested; signature/ADMIN acceptance and runtime transport remain blocked.**

# Schema Gate Step 09D — targeted cleanup-failure correction

**STEP 09D SOURCE CORRECTED — UNBUILT / UNEXECUTED**

Scope: finding 09C-01 only. Evidence is source/control-flow review; no compilation, tests or runtime acceptance occurred.

## 1. Root cause

Reviewed the Step 09B correction and Step 09C verification reports and the relevant inspector call paths. In the pre-09D source, `QueryAsync` disposed its reader/command through `ObserveWorkAsync` at lines 284/286; `ControlAsync` used ordinary observation helpers for command disposal at 305–306. A completed disposal fault/cancellation was marked observed by `MarkFailedObservation` (387–399), without distinguishing disposal from ordinary execution. `EnsureNoPendingOperation` (402–419) consequently allowed final cleanup to retry the retained resource and, if that retry succeeded, continue to rollback and later disposal.

This was a failed-disposal policy gap, not proof of concurrent pending work or an executed PostgreSQL failure. Authentication remains closed and the session remains dormant through the supported entry point.

## 2. Minimal source changes

Only modified: `D:\CVFlow\tools\CVFlow.SchemaInspector\CatalogInspector.cs`.

| Change | Current location | Purpose |
|---|---|---|
| Added monotonic `terminalCleanupFailure` field | line 67 | Preserve terminal disposal failure across work and final cleanup; never reset it. |
| Routed work reader and command disposal through `DisposeObservedAsync` | `QueryAsync`, 286–288 | Classify disposal failures separately from execution/read failures. |
| Routed both control-command disposal branches through the same helper | `ControlAsync`, 307–308 | Cover transaction-setup commands and fallback rollback-control command disposal. |
| Extended existing disposal helper with internal work/cleanup selection and catch | 350–373 | Latch terminal failure and cleanup uncertainty for any thrown disposal-path outcome; rethrow the original failure. |
| Added terminal-state denial to common ownership guard | `EnsureNoPendingOperation`, 424–427 | Reject every subsequent provider start, including retries, rollback and connection disposal. |
| Added `TerminalCleanupFailure` to the existing result record/return | 13–14 and 240 | Report the persistent terminal state separately from work outcome, Task evidence and acknowledgements. |

No changes to SQL, parameter bindings, target settings, project references, authentication, Q1-I or application policy. No new framework, dependency, task scheduler or cleanup mechanism.

`duringWork` and `cleanupToken` are private helper arguments used only by fixed internal call sites. Work disposal retains its original work-token observation; final cleanup disposal retains its original up-to-five-second bound; fallback control-command disposal retains its supplied fresh rollback token. These are not caller-provided authorization or unlock inputs.

## 3. Before/after state transitions

| Event | Before | After |
|---|---|---|
| Completed ordinary execute/read fault or cancellation | Completed Task could permit final cleanup. | Unchanged: no disposal latch; cleanup is permitted only if ownership is resolved and the remaining guards/budget allow it. |
| Reader/command disposal completes successfully and observation succeeds | Continue normally. | Unchanged; clear the owned reference only after success. |
| Disposal Task faults or is canceled | Completed failure could permit disposal retry in final cleanup. | Latch `terminalCleanupFailure=true` and `cleanupUncertain=true`; prohibit every later provider operation. |
| Disposal observation ends with pending Task | Existing pending/abandoned ownership prevents unsafe cleanup. | Preserve that exact Task and ownership evidence; additionally latch terminal disposal failure. |
| Failed observation races with successful Task completion | Abandoned ownership remains conservative. | Preserve abandonment and terminal latch; late success cannot restore permission to clean up. |
| Disposal factory throws synchronously or returns no Task | Existing start-failure state. | Preserve start-failure state and additionally latch terminal disposal failure. |
| Disposal path is denied before invocation by cancellation, exhausted budget or unresolved ownership | Cleanup may not have a provider Task for that attempt. | Conservatively latch terminal failure; no retry. Last owned Task evidence still describes the actual previous Task, not a fabricated disposal Task. |
| Later helper call after terminal failure | Previously completed-fault cases could continue. | Common guard throws before invoking the deferred factory; the original operation name/Task is not replaced. |

The catch covers both observation and prerequisite failures inside the disposal helper. This deliberately fails closed even when a disposal attempt cannot safely start. Ordinary command execution is outside this catch and is not relabelled as a disposal failure.

## 4. Static verification of every relevant path

All seven asynchronous disposal call sites now use `DisposeObservedAsync`:

- Work reader and command: `QueryAsync` 286/288.
- Work or rollback-control command: `ControlAsync` 307–308.
- Final reader, command, transaction and connection: `RunAsync` 190/195/219/222.

The helper uses existing `ObserveWorkAsync`/`ObserveOwnedAsync`. Their provider starts still pass `StartOwnedOperation` → `EnsureNoPendingOperation` before the deferred factory. That same guard is used before final cleanup begins (187), before creating a control/query command, and before every provider start (378).

| Required question | Source-review finding |
|---|---|
| Can failed reader disposal be retried? | No supported call path invokes its provider factory after the terminal latch. Final cleanup stops at its initial guard. Runtime not tested. |
| Can failed command disposal be retried? | Same denial, including commands disposed during transaction setup. Runtime not tested. |
| Does pending disposal block later operations? | Yes by source: exact-task pending/abandoned guards remain, plus terminal failure. Late completion does not clear either latch. |
| Do ordinary query faults still permit safe cleanup? | Completed, observed faults retain the prior guarded cleanup path. Pending, abandoned or synchronous-start failures still deny cleanup; completed Task evidence is not a blanket safety guarantee. |
| Are rollback and connection disposal blocked after terminal failure? | Yes: final cleanup's entry guard and mandatory provider-start guard deny before invocation. No emergency-disposal bypass was added. |
| Does output retain uncertainty accurately? | Terminal failure sets cleanup uncertainty, making overall status `CLEANUP UNVERIFIED` (238). Work outcome/category remain separate. Rollback acknowledgement, if already obtained before a later disposal failure, remains acknowledged (239). |

`TerminalCleanupFailure=true` does not mean disposal or backend termination was verified. Rollback/disposal fields remain unverified when their operations were blocked. An earlier rollback acknowledgement is retained without being promoted to backend termination proof. Schema compatibility, application equivalence/authorization, inheritance coverage and backend termination remain conservative as before.

## 5. Budgets, ownership and remaining uncertainty

The work token remains 50 seconds (54); overall observation still uses the original Stopwatch's 60-second budget (476). Final disposal bounds remain `min(5 seconds, remaining overall budget)` (362). Fresh rollback token behavior is unchanged (201–204); control-command cleanup reuses that bounded token rather than extending the budget.

The exact provider Task, `WaitAsync` observation, conservative assignment-race handling and passive late-fault observer are unchanged. No overlapping cleanup, infinite wait, automatic resumed cleanup, process termination, backend-kill SQL or WSL shutdown was introduced. `work.Dispose()` still releases only the local cancellation timer; it is not a provider resource cleanup bypass.

Unresolved: C#/.NET/Npgsql compilation, actual fault/cancellation/race behavior, token timing, logging and resource release. Strict wall-clock return, verified disposal and backend termination cannot all be guaranteed by this observation design. Terminal denial can leave resources unresolved intentionally. The Step 09C build/assets/import preflight findings remain outside this correction; no environment repair occurred.

Future separately approved offline regression coverage should exercise disposal fault/cancellation/pending/racing success, synchronous factory failure and pre-start denial, checking zero subsequent provider starts; ordinary completed query faults should be contrasted with disposal faults. These checks were **not executed or created** here. No fresh PASS/FAIL test counts exist.

## 6. Files and restriction confirmation

- Modified only `D:\CVFlow\tools\CVFlow.SchemaInspector\CatalogInspector.cs`.
- Created only `D:\CVFlow\docs\agent\cvflow_creator_only_schema_gate_step09d_correction.md`.

Historical reports and all other source/project/configuration files remain unmodified. `AuthenticationGate.ApplyApprovedMechanism` remains unconditional denial before connection construction. Q0–Q5 bindings and disabled Q1-I remain unchanged.

No build, restore, test, inspector/assembly invocation, SQL, database connection, WSL/Linux command, external service execution, network/socket probe, credential access, configuration repair, EF/API/migration/database change, Step 10 or Phase 01B occurred. Local tools were used only for source/document reads and the authorized edits.

AGENT LEARNINGS APPLIED

- LEARN-001 — source correction is not compiler/runtime acceptance.
- LEARN-006 — static control-flow findings are not executable PostgreSQL/test evidence.

NEW LEARNING CANDIDATES: None added; the identified cleanup defect is documented without altering the learning registry.

**STOP. STEP 09D SOURCE CORRECTED — UNBUILT / UNEXECUTED.** Further source, build/test or runtime work requires explicit human approval.

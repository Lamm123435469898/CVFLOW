# Creator-only Authorization — Schema Gate Step 09B

Verdict: **STEP 09B SOURCE CORRECTED — UNBUILT / UNEXECUTED**.

This is source-correction evidence, not compilation, authentication, cleanup, schema, or security acceptance. No fresh executable PASS/FAIL counts exist; tests were not run.

## 1. Authority and file inventory

Applied the operator's Step 09B attachment, the Step 09 implementation report, the Q0–Q5 schema-gate plan, the Phase 00 Creator-only Policy v1.0 contract and applicable implementation rules. No standalone Step 09A audit report was located in the report inventory; the explicit BLOCKER/MAJOR findings reproduced in the Step 09B attachment were the correction specification. This report does not reconstruct missing audit findings.

Modified existing files:

- `D:\CVFlow\tools\CVFlow.SchemaInspector\CatalogInspector.cs`
- `D:\CVFlow\tools\CVFlow.SchemaInspector\Program.cs`

Created only this report: `D:\CVFlow\docs\agent\cvflow_creator_only_schema_gate_step09b_corrections.md`.

Reviewed but did not modify `CatalogSql.cs`, `TargetSettings.cs`, `AuthenticationGate.cs`, or `CVFlow.SchemaInspector.csproj`. Existing reports, application/Infrastructure/EF/test source and the solution were not modified.

## 2. Concise source diff summary

| Area | Before | After |
|---|---|---|
| Provider invocation | A provider call could start before the observation helper checked ownership; later cleanup could overlap pending work. | Helpers take deferred task factories. The ownership, deadline and token checks run before invoking each provider operation, including disposal. |
| Task tracking | Observation completion did not adequately protect subsequent disposal. | Retains the exact provider Task, operation name and completion/observation state, separately from `WaitAsync`. |
| Cleanup | Subsequent disposal could be attempted after an earlier wait failed. | One ordered cleanup chain stops on any failed or uncertain step; no later provider operation is started. |
| Late failures | Timeout did not establish task termination or safe exception observation. | Passive fault-observing continuation on the exact Task; no infinite wait, automatic cleanup, backend kill or process action. |
| Result evidence | Work, cleanup and resolution facts were insufficiently separated. | Separate work outcome/deadline, last owned operation, rollback, connection/resource disposal, relation identity, session visibility and application equivalence fields. |
| Schema conclusion | Explicit-schema lookup and inspection visibility could be conflated with application resolution. | `Resolution.ApplicationEfCoreEquivalence` and overall `SchemaCompatibility` remain `UNVERIFIED`. Visibility is a nullable observation, not an application-equivalence verdict. |
| Status handling | Per-check labels included explanatory suffixes; cleanup interpretation was less explicit. | Per-check matches use exact `EXPECTATION MATCHED`; uncertainty is reported separately. Cleanup uncertainty takes overall status precedence while preserving the work category/outcome. |
| CLI result handling | General failure evidence did not explicitly expose all application/schema gaps. | Adds conservative gap fields to pre-session/error output; maps mismatch/unverified/execution/cleanup to exit codes 2/3/4/5. No overall `EXPECTATION MATCHED` success exit is supported. |

## 3. Async ownership state transitions

The owned session is sequential. Every open, begin, execute, read, rollback and asynchronous disposal uses the same mandatory operation-start guard.

| State/event | Evidence and permitted next action |
|---|---|
| No prior task, or prior task completed with observation resolved | Check remaining budget and token before invoking the next factory. |
| Factory returns a Task | Retain that exact Task. Observe with a bounded `WaitAsync`; the observation proxy is not used as termination evidence. |
| Provider Task completes successfully and its result is obtained | Mark completion observed; assign returned reader/transaction before continuing. |
| Provider Task faults/cancels and that completion is observed | Record its actual state, observe any exception; cleanup may be attempted only through the guarded chain and remaining budget. |
| Observation ends while Task remains pending | Mark abandoned ownership and cleanup uncertainty. No new command, rollback or disposal is invoked. |
| Observation fails but the Task races to successful completion | Conservatively retain abandoned ownership: a returned reader/transaction may not have been assigned. Do not resume cleanup merely because the Task is now completed. |
| Factory throws synchronously or returns no Task | Mark `START_FAILED`; lifecycle cannot be established. Stop subsequent provider calls. |
| Cleanup step fails or remains pending | Stop all subsequent cleanup operations and report `CLEANUP UNVERIFIED`. Retain any previously observed rollback acknowledgement. |

`LastOwnedOperation` separates actual Task state (`NONE`, `COMPLETED`, `FAULTED`, `CANCELED`, `STILL_PENDING`, `START_FAILED`) from observation/ownership state. This is a report-time snapshot, not independent backend verification. A passive continuation reads a late fault without logging it and retains the owner/resources until the Task completes. It performs no provider cleanup and cannot guarantee resource release if the Task never completes.

## 4. Observation budget and cleanup uncertainty

Work remains bounded by the existing 50-second cancellation budget. Cleanup observations share the original Stopwatch's 60-second overall budget, rather than adding an unlimited phase. Each disposal obtains at most five seconds of remaining observation time **before** invocation. Safe rollback uses a fresh, independently bounded token, not the expired work token.

Cleanup order is reader → command → explicit rollback → transaction → connection. Transaction disposal is attempted only following acknowledged rollback. Connection/resource disposal is labelled `ACKNOWLEDGED` only after the corresponding observed completion chain. If there is no open connection and no owned transaction, rollback is labelled `NOT_REQUIRED_NO_OPEN_TRANSACTION_OBSERVED`, which is not an acknowledgement of a server rollback.

The work timer is disposed without a new synchronous `Cancel()` call during cleanup. No unbounded await, concurrent cleanup fallback, backend-kill SQL, process termination or WSL shutdown was added.

**The 60-second limit is an observation design, not a hard real-time or disposal guarantee.** Thread scheduling, timer delivery and a provider method's synchronous work before returning its Task can exceed a wall-clock deadline. An unresolved Task may continue after reporting. Refusing concurrent disposal can deliberately leave resources unresolved. Strict elapsed-time return and verified disposal cannot both be guaranteed by this code; neither is claimed as runtime-proven. `BackendTermination` remains `UNVERIFIED`, including after acknowledged rollback/disposal.

Output distinguishes `WORK_COMPLETED`, stopped mismatch/unverified work, cancellation/failure and `WORK_DEADLINE_REACHED`; `WorkDeadlineReached` concerns the work phase. Rollback and both disposal acknowledgements are separate. Overall cleanup uncertainty does not erase the original work failure category or outcome.

## 5. Schema and privilege evidence boundaries

| Facet | Meaning |
|---|---|
| `Resolution.ExactCatalogRelation` | An individual match only after Q1 returns exactly the requested schema and `jobs` name. Missing/ambiguous results do not become a match. |
| `Resolution.VisibleInInspectionSession` | Q1's `pg_table_is_visible` boolean, or null before evidence. Neither true nor false proves the application's resolution. |
| `Resolution.ApplicationEfCoreEquivalence` | Always `UNVERIFIED`; no application runtime/search_path evidence was obtained. |
| `SchemaCompatibility` | Always `UNVERIFIED`; matching identity/columns alone is insufficient. |
| `InheritanceCoverage` | `UNVERIFIED` under the unchanged disabled Q1-I contract. |
| `ApplicationAuthorization` | Always `UNVERIFIED`; Q5 privilege predicates do not establish Creator-only enforcement. |

Q0 still records the inspection session's search_path/current_schema. No SET search_path, alternate-schema discovery or Development configuration/credential access was added. Default-expression behavior, inheritance, application SQL translation/persistence and Creator-only/Admin/legacy-null enforcement remain separate evidence gaps. The approved ownership policy is unchanged.

## 6. Closed authentication and unchanged SQL inventory

`AuthenticationGate.ApplyApprovedMechanism` is unchanged: unconditional `UnverifiedException("AUTHENTICATION_MECHANISM_NOT_APPROVED")` before `new NpgsqlConnection` and before opening. No unlock input, environment read, credential source, trust fallback or password implementation was added. Consequently the corrected session remains unreachable through the supported entry point under the current gate.

SQL literals and native parameter mappings are unchanged:

| Statement | Parameters |
|---|---|
| Q0 | None |
| Q1–Q4 | `$1`: explicitly supplied schema, Text |
| Q1-I, disabled | `$1`: schema, Text; `$2`: Q1 relation OID, Oid |
| Q5 role-only | `$1`: evaluated role, Text |
| Q5 privileges | `$1`: schema, Text; `$2`: evaluated role, Text |

REPEATABLE READ begin, READ ONLY, local 5s statement/1s lock/30s idle timeouts and explicit ROLLBACK are preserved. Fixed Unix socket directory `/var/run/postgresql` and port 55432 are unchanged; no TCP/5432 fallback. Q1-I remains unconditional false with an additional query-side guard and no enabling switch. No application rows, expressions/bodies, password verifiers or alternate inventory were added.

## 7. Static API and source review

Reviewed the six allowed source/project files as text and the existing cached Npgsql 8.0.3 XML documentation. The XML documents the isolation-level `BeginTransactionAsync` ValueTask result and the used reader, rollback and disposal APIs. Source review checked Task/ValueTask conversion, generic and non-generic observation helpers, `WaitAsync` cancellation, typed positional `NpgsqlParameter` use, nullable flow and .NET 8/C# 12 syntax. No clear additional defect requiring changes to the other four files was established. This is **not** compiler or assembly-signature validation.

Project references remain existing-cache HintPaths for Npgsql 8.0.3 and its existing Microsoft abstraction assemblies; no package/project reference or dependency was added. SDK props/targets and disabled Directory.Build imports remain unchanged. SDK/reference-pack availability, generated asset requirements, reference resolution, the existing MSBuild missing-file guard's behavior for SDK-added reference items, and Linux cache-mount accessibility remain unverified because MSBuild and assembly loading were prohibited.

## 8. Remaining findings

| Severity | Unresolved finding / approval boundary |
|---|---|
| BLOCKER | Authentication mechanism and database session authorization remain absent; gate deliberately closed. Separate design/source and operational authorization are needed, not gate removal for testing. |
| BLOCKER | Compilation and executable lifecycle/regression evidence absent. A separately approved offline build/test scope must use existing tooling and stop if prohibited restoration/installation is required. |
| BLOCKER | Exact application EF/search_path equivalence, physical compatibility and intended target/principal are not established. No Step 10, Q0–Q5 session or Phase 01B is authorized by this correction. |
| MAJOR | Pending operations, synchronous provider initiation, timer/scheduling delays and provider/backend cancellation behavior are not runtime-proven. Safe concurrent disposal is deliberately refused; cleanup may remain unresolved. |
| MAJOR | Default/trigger/runtime write behavior, disabled inheritance coverage and Creator-only application enforcement cannot be proven by these catalog checks. |
| MAJOR | Sanitized source output does not independently prove absence of host/provider/server logging or credential leakage under a future approved authentication implementation. |
| MINOR | Cached dependency portability, SDK asset/reference bookkeeping and exact compiler/API compatibility remain unbuilt uncertainties. No new dependency or build recovery was attempted. |
| MINOR | No separate Step 09A report was available in the inspected inventory; only the supplied Step 09B findings are addressed here. |

## 9. Scope confirmation and stop

Only file/text inspection and the authorized source/report edits occurred. **No build, restore, compilation, executable test, inspector/assembly execution, database connection or SQL execution occurred.** No WSL/Linux invocation, psql/pg_isready, network/socket probe, environment-value/secret/HBA access, installation, service/configuration change, database change or Phase 01B work occurred. SQL shown above is inventory, not executed SQL.

AGENT LEARNINGS APPLIED

- LEARN-001: source correction is explicitly separated from compilation and executable acceptance; no PASS verdict.
- LEARN-006: catalog/provider source inspection is not PostgreSQL runtime verification, and no historical count is presented as fresh test evidence.

NEW LEARNING CANDIDATES: None proposed; existing learnings cover the supplied verification defects. No learning registry was changed.

**STOP. STEP 09B SOURCE CORRECTED — UNBUILT / UNEXECUTED.**

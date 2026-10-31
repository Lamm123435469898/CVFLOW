# Creator-only Authorization — Schema Gate Step 09C verification

**Step outcome: STEP 09C STATIC AUDIT FAILED.**

**Stage B: BUILD NOT ATTEMPTED — PREFLIGHT UNVERIFIED.**

Master Prompt classification: **FAIL** for the requested static source acceptance; compilation and all runtime/security/database conclusions remain **UNVERIFIED**, not failed runtime tests. No source correction was made. This report records a fresh review of the existing files, not an independent external reviewer certification.

## 1. Scope and inspected evidence

Only read-only file/source/document and local filesystem/tool-path metadata inspection was performed before creating this report. Stage A found a mandatory cleanup-control discrepancy. Stage B's effective build-import/no-network prerequisites were not established; no compilation command was executed.

Actual project files inspected, all under `D:\CVFlow\tools\CVFlow.SchemaInspector\`:

- `CatalogInspector.cs` — 472 lines.
- `CatalogSql.cs` — 156 lines.
- `Program.cs` — 51 lines.
- `TargetSettings.cs` — 46 lines.
- `AuthenticationGate.cs` — 15 lines.
- `CVFlow.SchemaInspector.csproj` — project imports, references and guard.

Relevant sections of these actual documents were inspected:

- `D:\CVFlow\docs\source-of-truth\PRD.md` — recruiter identity/roles and product boundaries.
- `D:\CVFlow\docs\source-of-truth\ARCHITECTURE.md` — .NET 8/PostgreSQL stack and section 33 authorization.
- `D:\CVFlow\docs\source-of-truth\DDL.sql` — jobs definition and nullable creator column, lines 99–123; not executed.
- `D:\CVFlow\docs\agent\FEATURE_MAP.md` — product scope and human decision boundary.
- `D:\CVFlow\docs\agent\IMPLEMENTATION_RULES.md` — learning check, hierarchy, scope and verification boundaries.
- `D:\CVFlow\docs\agent\VERIFICATION_RULES.md` — static/build evidence separation and status rules.
- `D:\CVFlow\docs\agent\AGENT_LEARNINGS.md` — LEARN-001 and LEARN-006.
- `D:\CVFlow\docs\agent\ANTIGRAVITY_MASTER_PROMPT.md` — source hierarchy and final classification.
- `D:\CVFlow\docs\agent\cvflow_creator_only_schema_gate_step09_offline_inspector.md`.
- `D:\CVFlow\docs\agent\cvflow_creator_only_schema_gate_step09b_corrections.md`.
- `D:\CVFlow\docs\agent\cvflow_creator_only_schema_gate_plan.md` — Q0–Q5 and execution safeguards.
- `D:\CVFlow\docs\agent\cvflow_creator_only_phase00_contract.md` — approved Creator-only Policy v1.0 and physical-schema gate.
- Operator Step 09B correction attachment and current Step 09C attachment.

No standalone Step 09A report was found in the inspected inventory. The explicit audit findings included in the Step 09B specification are available; a missing separate audit was not reconstructed. No essential business-policy conflict was found in the inspected sections.

Installed-tool source/document inspection included cached `C:\Users\ADMIN\.nuget\packages\npgsql\8.0.3\lib\net8.0\Npgsql.xml`, and these files under `C:\Program Files\dotnet\sdk\8.0.423\`:

- `Sdks\Microsoft.NET.Sdk\Sdk\Sdk.props` and `Sdk.targets`.
- Relevant sections of `targets\Microsoft.NET.Sdk.props`, `Microsoft.NET.Sdk.targets` and `Microsoft.PackageDependencyResolution.targets` under that SDK's `Sdks\Microsoft.NET.Sdk\` directory.
- `Current\Microsoft.Common.props`, `Microsoft.Common.CurrentVersion.targets`, `Microsoft.CSharp.targets`.
- `Current\Microsoft.Common.targets\ImportAfter\Microsoft.NET.Build.Extensions.targets` and `Microsoft.TestPlatform.ImportAfter.targets`.

These are text reads; no trust API, assembly loading, SDK evaluation or compiler execution occurred.

## 2. Findings table

Locations below are exact current-source lines; ranges describe related evidence, not runtime traces.

| ID | Severity | File/location | Evidence and failure scenario | Required correction/clarification | Blocks Stage B? |
|---|---|---|---|---|---|
| 09C-01 | MAJOR | `D:\CVFlow\tools\CVFlow.SchemaInspector\CatalogInspector.cs`:284–287, 306–307, 387–419, 185–220 | Reader/command disposal performed during work can return a faulted or canceled Task. `MarkFailedObservation` treats completed fault/cancellation as observed, without latching cleanup failure. The retained reader/command can then be disposed again by final cleanup; if the retry succeeds, rollback and later disposal proceed. Thus the rule that a failed cleanup step prevents later cleanup is not enforced across the work/final-cleanup boundary. | Separately approved source change should make resource-disposal failures terminal across both phases, retain their evidence, and prohibit retry/later provider cleanup. Do not classify every ordinary completed query failure as a disposal failure. Add isolated future fault/cancellation coverage before runtime authorization. | Blocks static acceptance/future runtime. It does **not**, by itself, make compilation execute the inspector. |
| 09C-02 | BLOCKER | Project:3–6,34; installed `Current\Microsoft.Common.props`:32–36,84–92,115–116; `Microsoft.Common.CurrentVersion.targets`:27–30,6906 onward | Disabling Directory.Build imports does not close all custom/wildcard imports, project `.user`, alternate SDK/common paths or inherited MSBuild hooks. Default SDK ImportAfter files were found. Their effective recursive imports and process-wide overrides/no-network boundary were not fully established. This is an unresolved preflight boundary, **not evidence that a malicious hook or network request exists**. | Establish an auditable invocation/import boundary and non-network SDK/CLI behavior before execution, preserving approved configuration. Any isolation overrides or configuration/source changes need separate authorization if they change that contract. | **Yes: mandatory build preflight remains unverified.** |
| 09C-03 | MAJOR | `D:\CVFlow\tools\CVFlow.SchemaInspector\obj\project.assets.json` absent; installed `Microsoft.PackageDependencyResolution.targets`:23–24,230–232,266–268 | Default SDK build reads the assets file even for this direct-reference project. No inspector `obj` directory/assets exist. No approved existing asset source or configuration bypass was established. A default no-restore build is expected to stop in asset resolution; this is a static expectation, **not an observed NETSDK diagnostic**. | Review how the approved unchanged project obtains required build bookkeeping without restore. Do not restore, fabricate/copy another project's assets, disable resolution or use an alternate compiler workflow under this task. | Readiness gap; contributes to preflight failure. Missing assets alone are not proof that attempting a failing no-restore build is unsafe. |
| 09C-04 | MINOR | Project:31–32 | Missing-assembly guard applies to `Reference.HintPath` metadata. If SDK/import-added Reference items lack a HintPath, the guard may reject valid implicit references. No MSBuild evaluation occurred, so this remains a configuration hypothesis. | Inspect effective Reference items in a separately approved safe build/evaluation; restrict the guard only if a defect is established and a patch is approved. | Not independently; unverified hypothesis. |
| 09C-05 | MINOR | Step 09/09B reports; repository baseline | Read-only `git ls-files --` for the six inspector files returned `fatal: not a git repository (or any of the parent directories): .git`. No independently retrievable pre-09B Git snapshot was established. Current SQL/bindings agree with reviewed plan/report evidence, but byte-for-byte historical immutability cannot be independently certified. | Retain this evidence limitation; use an operator-provided authoritative previous snapshot if exact historical comparison is required. No Git recovery attempted. | No; current-source audit remains possible. |
| 09C-06 | INFO | `AuthenticationGate.cs`:7–13; `CatalogInspector.cs`:31–46 | Unconditional denial precedes connection construction; unsupported Windows context also stops earlier. No supported path reaches connection creation/open while the gate remains closed. | Preserve. Future mechanism/source and session approval remain separate. | No; compilation is not execution. |
| 09C-07 | MAJOR, disclosed limitation | `CatalogInspector.cs`:52–53,199–202,348–360,422–453; 09B report section 4 | Observation timers are not hard real-time limits. Synchronous provider initiation, scheduling/cancellation callbacks and unresolved Tasks can outlive the budget. Retained resources may remain undisposed. The report explicitly acknowledges this. | Future offline lifecycle tests and separately approved provider/runtime evidence; never relabel timer expiry as termination or disposal. No kill fallback. | No for compilation; blocks runtime guarantees. |
| 09C-08 | INFO | `CatalogInspector.cs`:98,236–241; `CatalogSql.cs`:7 | Schema/application/inheritance/authorization/backend evidence remains conservative and separate; no compatibility or enforcement success is emitted. | Preserve. | No. |

09C-01 is a source/control-flow finding for a reachable path **only if a future approved authentication implementation enables the currently dormant session**. No fault scenario was executed and no current database exposure is claimed.

## 3. Async ownership and race analysis

Source-supported strengths:

- Work and cleanup use deferred factories; `StartOwnedOperation` checks ownership, remaining budget and cancellation before `start()` (lines 356–366).
- `activeOperation` retains the exact underlying provider Task, not the `WaitAsync` proxy. Transaction/disposal ValueTasks are converted inside their factories.
- Synchronous throws and null Task returns latch `operationStartFailed` and cleanup uncertainty (366–373), blocking later starts.
- Pending operations block subsequent commands, rollback and disposal (409–412).
- Failed observation while pending, or racing successful completion without a claimed result, latches abandoned ownership (392–395). It is never reset by late completion.
- Reader/transaction assignment follows the awaited result on the sequential session path. If observation fails before assignment, final cleanup cannot proceed after abandonment.
- The continuation at 379–383 observes late faults and retains the owner; it does not dispose resources, issue SQL, wait indefinitely or silently authorize later operations.

Completed ordinary query faults/cancellation are distinguished from pending Tasks and may permit guarded cleanup. That is different from a **resource-disposal failure**, which currently receives the same treatment and causes finding 09C-01.

Exact 09C-01 example: reader disposal at line 284 faults; line 285 is not reached, so `reader` remains assigned. The helper catches and records a completed fault without abandonment. Work reports failure. Final `EnsureNoPendingOperation` observes the fault but does not deny it; line 188 retries disposal. If it succeeds, command disposal/rollback/transaction/connection disposal can follow. The command-disposal paths at 286 and 306 have the analogous issue. No simultaneous pending operation is required for this failure; it is a missing terminal cleanup-failure policy.

## 4. Ordered cleanup and deadlines

Within the final cleanup try block, the order is reader → command → rollback → transaction → connection. Any exception in that block stops later steps (181–229). Each provider factory is guarded before invocation. Rollback uses a fresh token capped at five seconds within the original remaining budget, independent of the work token. Transaction disposal follows explicit rollback acknowledgement rather than serving as rollback evidence.

Rollback acknowledgement is retained even when later disposal fails (237). Connection/resource disposal acknowledgements are emitted only after their awaited chain (220–222). `BackendTermination` remains `UNVERIFIED` (241). `cleanupUncertain` overrides overall status without overwriting work outcome/category (236–239). The exception is the cross-phase failed-disposal retry in 09C-01: the report's broad terminal-failure claim is stronger than that source behavior.

The work token is scheduled for 50 seconds; the Stopwatch starts immediately before it. Cleanup token durations are `min(5s, 60s − elapsed)`; operation starts also reject an exhausted overall budget. No synchronous Wait/Result, blocking infinite await or explicit cancellation/kill fallback was found. The small timer-creation interval and scheduling delays prevent a literal hard real-time guarantee. Disposing the work CTS releases its timer without a new synchronous Cancel call; it is not provider termination.

Runtime cancellation, assignment races, broken connections, rollback, repeated/faulted disposal and resource release were **not exercised**. No runtime acceptance follows from this inspection.

## 5. Authentication, SQL and schema boundaries

The gate's unconditional throw is supported by current source. There is no password/passfile input, environment unlock, credential callback, trust fallback, alternate endpoint or new connection mechanism. Fixed socket directory `/var/run/postgresql` and port 55432 remain in `TargetSettings.cs`:9–10. Explicit arguments remain restricted to six target settings, major 16 and non-postgres role names.

Current Q0–Q5 literals were compared by source inspection with the plan. Bindings remain Q0 none; Q1–Q4 schema/Text; Q5Role evaluated-role/Text; Q5Privileges schema/Text then evaluated-role/Text. Disabled Q1-I uses schema/Text then relation OID/Oid. Query selection and binding are at `CatalogInspector.cs`:248–265; Q1-I is unconditional false at `CatalogSql.cs`:7. No SQL was executed. Exact pre-09B byte comparison remains limited by 09C-05.

No application-row query, schema/privilege mutation, SET ROLE, SET search_path, alternate-schema discovery, function-body/default-expression evaluation or COMMIT was introduced. REPEATABLE READ, READ ONLY and fixed local timeouts precede Q0.

Q1 requires one result and exact supplied schema/name before setting relation evidence (93–98). Its inspection visibility flag is separate from application EF/search_path equivalence. Overall compatibility, application equivalence/authorization, disabled inheritance coverage and backend termination remain `UNVERIFIED`. Q5 ACL predicates neither prove Creator-only policy enforcement nor authorize an application write. Canonical nullable creator/no-transfer/Admin rules remain unchanged; deployed physical support remains unverified.

## 6. API review and build preflight

Source uses .NET 8/C# 12 features consistently with the declared target: primary constructors, collection expressions, Task `WaitAsync`, bounded CTS, ValueTask `AsTask`, and typed native parameters. Cached Npgsql XML documents the isolation-level transaction ValueTask result and used reader/rollback/disposal members. This is documentation/source evidence, not signature loading or compiler acceptance. Nullable flow and generic/non-generic helper overload selection remain compiler-unverified; no definite additional compiler error was established by inspection.

Exact proposed project: `D:\CVFlow\tools\CVFlow.SchemaInspector\CVFlow.SchemaInspector.csproj`.

Filesystem/tool metadata verified:

- `Get-Command dotnet` resolves to `C:\Program Files\dotnet\dotnet.exe`.
- SDK directory `C:\Program Files\dotnet\sdk\8.0.423` exists; its `MSBuild.dll` and `Roslyn\bincore\csc.dll` exist. No `dotnet --version` or SDK process was run.
- `C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref\8.0.29\ref\net8.0\System.Runtime.dll` and shared-runtime directory `C:\Program Files\dotnet\shared\Microsoft.NETCore.App\8.0.29` exist. This does not certify every pack file or runtime load.
- All three direct assembly HintPaths exist: Npgsql 8.0.3, Logging.Abstractions 8.0.0 and DependencyInjection.Abstractions 8.0.0 beneath `C:\Users\ADMIN\.nuget\packages`.
- Inspector directory contains only the six source/project files: no `obj`, assets, generated NuGet props/targets or `.csproj.user`.
- No PackageReference/ProjectReference or explicit project Exec/pre/post-build script appears; Directory.Build imports are disabled. Full-solution compilation is unnecessary.
- Default SDK/common imports still support conditional custom/wildcard hooks. The inspected default user-extension directory and SDK `Current\Imports` were absent; two SDK `Current\Microsoft.Common.targets\ImportAfter` files were present and inspected. Those observations do not resolve all configurable/effective import paths.
- SDK Run is a separate Exec target (`Microsoft.NET.Sdk.targets`:1055–1056); it must never be selected. SDK assembly-info/global-using generation is ordinary build output, not inspector execution, but the complete authorized import/side-effect boundary still needs establishment.
- SDK asset resolution is enabled under the default build conditions and reads `project.assets.json`; it is missing. No restore, asset workaround, alternate compiler invocation, configuration override or dependency repair was attempted.

**Decision:** mandatory preflight is not fully satisfied. No claim that the SDK/dependency binaries are missing, that a malicious hook exists, or that a build actually contacted a network is made. Their presence is insufficient to establish the effective invocation/import/no-network contract. Stage B stopped before any SDK/MSBuild/compilation execution, as required for unresolved preflight.

Exact build command executed: **NONE**.

Build output/exit code: **NOT APPLICABLE — no build process started**. Expected asset/reference issues are not presented as verified compiler diagnostics. No generated build artifacts exist from this task.

## 7. Verification matrix

| Area | Status | Evidence boundary |
|---|---|---|
| Static source audit | **FAIL** | Mandatory A2 terminal-disposal-failure check not satisfied (09C-01); A6 compilation remains unverified. |
| Offline compilation | **NOT ATTEMPTED** | Mandatory effective-build preflight unverified; no build exit code. |
| Unit tests | **NOT RUN** | No synthetic/provider fault tests executed. |
| Integration tests | **NOT RUN** | No database or external execution. |
| Inspector runtime | **NOT RUN** | Assembly not loaded/executed. |
| PostgreSQL session | **NOT RUN** | No connection or SQL. |
| Authentication approval | **UNVERIFIED** | Closed source gate preserved; no approved mechanism. |
| EF Core/schema equivalence | **UNVERIFIED** | Inspection evidence cannot establish application resolution. |
| Creator-only enforcement | **UNVERIFIED** | Catalog inspection is not application authorization testing. |
| Backend termination | **UNVERIFIED** | No runtime/session evidence. |

No historical PASS count was reused as fresh evidence. Findings are control-flow/source observations, filesystem metadata or explicitly labelled hypotheses.

## 8. Files changed, next approval and stop

Only new file created: `D:\CVFlow\docs\agent\cvflow_creator_only_schema_gate_step09c_verification.md`.

All six source/project files and existing reports remain unmodified. No credentials, authentication environment values, connection strings, HBA or application data were accessed. No inspector/build/test execution, database connection/SQL, WSL/Linux command, network probe, service action, installation, backend/process termination, migration or Phase 01B occurred. Read-only Git baseline lookup failed; no Git state-changing action or repair followed.

Minimum next authorization boundaries:

1. Review 09C-01 and separately authorize a narrow source correction for terminal resource-disposal failures across work and final cleanup, plus separately scoped non-database regression verification. Do not implement it automatically.
2. Resolve a narrowly approved offline build/import/no-network contract and required SDK asset bookkeeping. Any restore, configuration/source override, installation or alternate compilation workflow is outside the present approval and needs its own explicit decision; no workaround is recommended as already authorized.
3. Authentication implementation, exact target/principal confirmation, live metadata inspection, Q1-I enablement and Phase 01B remain distinct future approvals. Neither source corrections nor compilation authorize them.

AGENT LEARNINGS APPLIED

- LEARN-001 — no compilation/runtime PASS from source or installed-tool metadata.
- LEARN-006 — no historical/no-op test-count evidence substituted for executable assertions.

NEW LEARNING CANDIDATES: the newly traced cross-phase disposal retry is an actual source-review finding; no new registry entry or speculative lesson was added without approval.

**STOP. STEP 09C STATIC AUDIT FAILED. BUILD NOT ATTEMPTED — PREFLIGHT UNVERIFIED.**

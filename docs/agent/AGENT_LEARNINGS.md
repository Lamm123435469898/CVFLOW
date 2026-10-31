# CVFlow Agent Learnings

## Purpose

This file records lessons learned from actual implementation failures, verification failures, or recurring mistakes made during CVFlow development.

This file is evidence-driven.

Do not add speculative lessons.

Do not add generic software-development advice unless it was derived from an actual CVFlow implementation experience.

---

## Learning Lifecycle

Actual Failure
→ Root Cause
→ Correct Behavior
→ Learning
→ Verification
→ Reusable Rule

When a lesson becomes a hard project-wide constraint, consider promoting it into:

IMPLEMENTATION_RULES.md

When a lesson requires a specific verification procedure, consider promoting it into:

VERIFICATION_RULES.md

---

## Rules for Adding Learnings

Add a learning only when at least one of the following is true:

- the agent made an actual implementation mistake
- verification revealed an actual defect
- an approved architecture rule was violated
- a database constraint or relationship was incorrectly implemented
- a business rule was incorrectly interpreted
- an external integration behaved differently from the agent's assumption
- the same type of mistake is likely to recur

Do not record hypothetical failures.

Do not use this file as a second copy of IMPLEMENTATION_RULES.md.

---

## Learning ID Format

Use:

LEARN-001
LEARN-002
LEARN-003

Continue incrementally.

Do not reuse an existing Learning ID.

---

## Learning Entry Template

### LEARN-XXX

Date:
Feature:
Severity:

Problem:
What actually went wrong?

Agent Behavior:
What did the agent do incorrectly?

Root Cause:
Why did the mistake happen?

Correct Behavior:
What should the agent have done instead?

Permanent Rule:
What reusable rule should be followed in the future?

Verification Added:
How can the mistake be detected or prevented?

Files / Components:
Which files or components were affected?

Status:
Open / Resolved / Promoted

---

## Promotion Rule

A learning may be promoted to IMPLEMENTATION_RULES.md when:

- it represents a project-wide invariant
- violating it can cause serious defects
- the same mistake is likely to occur repeatedly
- the rule can be expressed as a clear implementation constraint

A learning may be promoted to VERIFICATION_RULES.md when:

- the main lesson is about how behavior must be tested
- static inspection is insufficient
- a repeatable verification procedure can detect the failure

After promotion, keep the original learning entry as historical evidence.

---

## Current Learnings

### LEARN-001

Date:
2026-09-16

Feature:
Task 009 — CV Upload & Validation Foundation

Severity:
High

Problem:
Task 009 was initially reported as PASS WITH LIMITATIONS even though the solution build had failed and the test suite had not executed.

Agent Behavior:
The agent treated "implementation completed" as equivalent to "implementation verified" and assigned a passing status while compilation and runtime verification were still blocked.

Root Cause:
Implementation completion and verification completion were not clearly separated in the final task status.

Correct Behavior:
A task must remain BLOCKED when compilation cannot be verified or required executable tests cannot run.

PASS WITH LIMITATIONS is allowed only when:
- the solution successfully builds;
- executable non-external tests pass;
- only an explicitly identified external/runtime verification remains unavailable.

Permanent Rule:
Never report PASS or PASS WITH LIMITATIONS when compilation has not been successfully verified.

Verification Added:
Final task reports must explicitly separate:
- Build result
- Tests executed
- Passed
- Failed
- Skipped
- Unverified runtime invariants

Files / Components:
Task verification workflow
Task completion reports

Status:
Resolved

---

### LEARN-002

Date:
2026-09-16

Feature:
Task 009 — LocalFileStorage

Severity:
High

Problem:
Static source inspection initially considered LocalFileStorage path traversal protection correct, but later executable verification revealed a real defect in DeleteFileAsync.

The implementation sanitized/transformed the path before the intended traversal validation, causing the guard to fail to detect the unsafe input as designed.

Agent Behavior:
The agent described the path containment behavior as verified before the relevant adversarial tests had actually executed.

Root Cause:
Static source review and test creation were treated as sufficient evidence of runtime correctness.

Correct Behavior:
Security-sensitive behavior must be validated using executable adversarial tests before being described as verified.

Correct sequence:
source inspection
→ adversarial test creation
→ test execution
→ verified result

Permanent Rule:
A written test or static inspection is not runtime verification.

Do not use terms such as:
- verified
- proven
- works correctly
- no regression

unless the appropriate verification actually executed successfully.

Verification Added:
Path traversal test for LocalFileStorage.DeleteFileAsync.

The storage test verifies that unsafe traversal attempts are rejected.

Files / Components:
src/CVFlow.Infrastructure/Storage/LocalFileStorage.cs
tests/CVFlow.Infrastructure.Tests/Storage/LocalFileStorageTests.cs

Status:
Resolved

---

### LEARN-003

Date:
2026-09-16

Feature:
Task 009 — Build & Test Verification Environment

Severity:
Medium

Problem:
The .NET verification process failed because the sandbox could not access required user-level MSBuild/NuGet temporary resources.

Observed failures included:
- MSB1025 / NamedPipeServerStream permission failure
- NuGetScratch lock access failure
- Access denied when attempting to remove the protected user-level NuGet lock

Agent Behavior:
The initial recovery attempt interacted with protected user-level temporary state instead of first isolating toolchain state inside the writable workspace.

Root Cause:
The build process still depended on user-level TEMP, NuGet cache, and .NET CLI state that were not writable from the sandbox environment.

Correct Behavior:
When the sandbox blocks user-level .NET/NuGet resources, isolate build state inside the writable project workspace before modifying protected system/user resources.

The successful Task 009 recovery used workspace-local:
- DOTNET_CLI_HOME
- TEMP
- TMP
- NUGET_PACKAGES

and restricted build settings where required:
- /nodeReuse:false
- /p:UseSharedCompilation=false
- /m:1

Permanent Rule:
For CVFlow sandbox verification failures caused by inaccessible .NET/NuGet user resources, first redirect toolchain state into the writable workspace.

Do not delete or modify protected system/user lock files merely to force verification.

Environment recovery does not verify application correctness; build and tests must still run afterward.

Verification Added:
Workspace-local verification configuration successfully restored executable build/test verification for Task 009.

Files / Components:
CVFlow build/test environment
verify.ps1
workspace-local .dotnet/.tmp/.nuget directories

Status:
Resolved

---

### LEARN-004

Date:
2026-09-16

Feature:
Task 009 — Test Suite

Severity:
Medium

Problem:
New Task 009 tests used FluentAssertions even though the required dependency was not available/configured for the affected test projects.

This contributed to compilation/verification failure in the sandbox environment.

Agent Behavior:
The agent used a convenience testing library without first checking whether it was part of the established project dependency set or needed for the task.

Root Cause:
Dependency availability and existing test conventions were not inspected before selecting the assertion library.

Correct Behavior:
Before introducing or using an additional package:
1. inspect existing project dependencies;
2. check whether built-in or already-installed tooling is sufficient;
3. introduce a new dependency only when it provides justified project value.

For the affected Task 009 tests, standard xUnit assertions were sufficient.

Permanent Rule:
Prefer existing project dependencies and standard .NET/testing capabilities when they are sufficient.

Do not add a dependency solely for convenience.

This rule does not prohibit justified dependencies.

Verification Added:
The affected tests were converted to standard xUnit assertions and then executed successfully.

Files / Components:
tests/CVFlow.Application.Tests/Resumes/UploadResumeServiceTests.cs
tests/CVFlow.Infrastructure.Tests/Storage/LocalFileStorageTests.cs

Status:
Resolved

---

### LEARN-005

Date:
2026-09-16

Feature:
Task 007 → Task 009 — AI Processing Queue

Severity:
High

Problem:
Task 007 originally had only one AI job type, so the worker claimed the next generic Pending AIProcessingJob.

When Task 009 introduced ProcessResume jobs into the same persistent table, the JD worker could claim a Resume job that it did not support.

The unsupported job would then fail after ownership had already been acquired.

Agent Behavior:
The original claim design assumed all Pending jobs belonged to the same worker and deferred job-type validation until after the claim.

Root Cause:
The queue implementation was designed around the current single job type instead of routing ownership by worker capability.

Correct Behavior:
A worker must filter the exact job types/entity types it supports before acquiring ownership.

Correct sequence:
filter supported job_type/entity_type
→ FOR UPDATE SKIP LOCKED
→ claim ownership
→ process

Permanent Rule:
A worker must never claim persistent work that it cannot process.

Shared AIProcessingJob workers must filter supported job_type and entity_type before atomic claim.

Verification Added:
Task 009 added routing verification ensuring the JD worker requests only:
- AnalyzeJobDescription
- Job

while ProcessResume + Resume jobs remain unclaimed by that worker.

Real PostgreSQL SKIP LOCKED behavior remains subject to PostgreSQL integration verification when available.

Files / Components:
src/CVFlow.Application/Interfaces/IAIProcessingJobRepository.cs
src/CVFlow.Infrastructure/Persistence/Repositories/AIProcessingJobRepository.cs
src/CVFlow.Api/Workers/AIProcessingWorker.cs
tests/CVFlow.Infrastructure.Tests/Persistence/PostgreSQLIntegrationTests.cs

Status:
Resolved

---

### LEARN-006

Date:
2026-09-17

Feature:
Task 010P — PostgreSQL Verification

Severity:
High

Problem:
A PostgreSQL test can exist in the suite while containing placeholder/no-op logic and therefore provide false confidence.

Agent Behavior:
Test count alone was treated as implementation evidence.

Root Cause:
Placeholder tests were not audited for real Arrange/Act/Assert behavior before claiming verification.

Correct Behavior:
Audit significant tests for real Arrange/Act/Assert behavior and execute them against the required runtime.

Permanent Rule:
For runtime-sensitive features, report PASS only after the required tests contain real assertions and execute successfully on the target runtime.

Verification Added:
23 real PostgreSQL tests were audited and ultimately executed successfully on PostgreSQL 16.

Files / Components:
tests/CVFlow.Infrastructure.Tests/Persistence/PostgreSQLIntegrationTests.cs

Status:
Resolved

---

### LEARN-007

Date:
2026-09-17

Feature:
Task 010P — Database Isolation

Severity:
High

Problem:
Queue/claim tests claimed rows created by earlier tests/runs.

Agent Behavior:
[Collection(DisableParallelization=true)] prevented concurrency between tests but persistent PostgreSQL rows were not reset.

Root Cause:
Serial execution does not guarantee a clean database state for persistent queue operations.

Correct Behavior:
Reset application data to a known state before every PostgreSQL integration test while preserving schema/extensions.

Permanent Rule:
Tests involving queues, claims, ordering, retries, or ownership against a persistent database must start from deterministic database state.

Verification Added:
After FK-safe per-test reset was introduced, wrong-job claim failures disappeared and the full PostgreSQL suite passed.

Files / Components:
tests/CVFlow.Infrastructure.Tests/Persistence/PostgreSQLIntegrationTests.cs

Status:
Resolved

---

### LEARN-008

Date:
2026-09-17

Feature:
Task 010P — EF Core Tracker Stale State

Severity:
High

Problem:
Assertions observed Processing/Pending values that differed from the committed database state after raw SQL / ExecuteUpdateAsync / transaction rollback.

Agent Behavior:
Assertions were made using the same DbContext that had just executed raw SQL or rollbacks.

Root Cause:
EF Core ChangeTracker retained stale in-memory entity snapshots while direct database operations bypassed tracked entity synchronization.

Correct Behavior:
Use a fresh DbContext when asserting durable database state after raw SQL, ExecuteUpdateAsync, rollback, or external/concurrent database modifications.

Permanent Rule:
For persistence/concurrency integration tests, final state assertions should prefer a fresh DbContext whenever the Act can bypass or invalidate the current ChangeTracker.

Verification Added:
Fresh-context assertions correctly observed Pending, Completed, and DLQ transitions; the PostgreSQL suite reached 23/23.

Files / Components:
tests/CVFlow.Infrastructure.Tests/Persistence/PostgreSQLIntegrationTests.cs

Status:
Resolved

---

### LEARN-009

Date:
2026-09-17

Feature:
Task 010P — Concurrent Database Contexts

Severity:
High

Problem:
Concurrent finalization raised: "connection is already in a transaction and cannot participate in another transaction."

Agent Behavior:
Concurrency tests used a single shared DbContext across multiple background Task executions.

Root Cause:
Two concurrent operations shared one DbContext/connection while each repository operation owned its own transaction.

Correct Behavior:
Each concurrent actor uses an independent DbContext/repository instance.

Permanent Rule:
One logical concurrent worker/request -> one DbContext scope. Concurrency tests must model independent workers, not concurrent operations on one EF context.

Verification Added:
Concurrent finalization and two-worker ownership tests passed against real PostgreSQL after using separate contexts.

Files / Components:
tests/CVFlow.Infrastructure.Tests/Persistence/PostgreSQLIntegrationTests.cs

Status:
Resolved

---

### LEARN-010

Date:
2026-09-17

Feature:
Task 010P — Transaction Rollback

Severity:
High

Problem:
Npgsql threw: "This NpgsqlTransaction has completed; it is no longer usable."

Agent Behavior:
Code explicitly rolled back before throwing, then the outer catch rolled the same transaction back again.

Root Cause:
Multiple owners attempted to rollback the same transaction upon failure.

Correct Behavior:
Use one transaction error path: Begin -> Commit on success, or -> catch -> Rollback once -> rethrow.

Permanent Rule:
Do not call RollbackAsync before throwing into a catch block that already owns rollback. A failure path must have one rollback owner.

Verification Added:
Concurrency/conflict PostgreSQL tests passed after eliminating double rollback.

Files / Components:
src/CVFlow.Infrastructure/Persistence/Repositories/JobRequirementPersistence.cs

Status:
Resolved

---

### LEARN-011

Date:
2026-09-17

Feature:
Task 010P — EF Core Provider Warnings

Severity:
Medium

Problem:
EF Core raised ManyServiceProvidersCreatedWarning after many integration contexts were created.

Agent Behavior:
A new NpgsqlDataSource with EnableDynamicJson() was built per DbContext.

Root Cause:
Each CreateContext() built a new NpgsqlDataSource, causing repeated EF internal service-provider creation.

Correct Behavior:
Create one shared/lazy NpgsqlDataSource configured with EnableDynamicJson() and create distinct DbContexts from it.

Permanent Rule:
Reuse provider-level infrastructure such as NpgsqlDataSource across test contexts while keeping DbContext scopes independent.

Verification Added:
ManyServiceProvidersCreatedWarning disappeared and the complete Infrastructure suite passed.

Files / Components:
tests/CVFlow.Infrastructure.Tests/Persistence/TestConnectionHelper.cs
tests/CVFlow.Infrastructure.Tests/Persistence/PostgreSQLIntegrationTests.cs

Status:
Resolved

---

### LEARN-012

Date:
2026-09-30

Feature:
TASK022D — Recruiter Copilot HTTP API JWT Expiration Testing

Severity:
Medium

Problem:
CopilotApiTests.AskCopilot_ExpiredToken_Returns401Unauthorized initially failed with 200 OK because the token created by JwtTestHelper.GenerateExpiredToken was still considered valid by ASP.NET Core JWT bearer authentication.

Agent Behavior:
Relied on DateTime.UtcNow.AddSeconds(-10) to create an expired JWT token without accounting for ASP.NET Core's JWT bearer ClockSkew.

Root Cause:
In CVFlow.Api/Program.cs, TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30) was configured. Thus, a token expiring 10 seconds in the past is within the 30-second leeway window and treated as valid.

Correct Behavior:
Set expired test tokens to expire at least DateTime.UtcNow.AddMinutes(-5) (or beyond the configured clock skew window) so that clock skew does not mask token expiration during authentication tests.

Permanent Rule:
When generating expired JWT tokens for test assertions, set expiration beyond the configured ClockSkew window (e.g. DateTime.UtcNow.AddMinutes(-5)).

Verification Added:
AskCopilot_ExpiredToken_Returns401Unauthorized passed cleanly returning 401 Unauthorized across all test executions.

Files / Components:
tests/CVFlow.Api.Tests/TestHelpers/JwtTestHelper.cs
tests/CVFlow.Api.Tests/Controllers/CopilotApiTests.cs

Status:
Resolved

---

### LEARN-013

Date:
2026-09-30

Feature:
TASK022D — Direct DLL Test Execution via vstest / dotnet test

Severity:
Low

Problem:
Passing MSBuild flags (-m:1 /nodeReuse:false /p:UseSharedCompilation=false) directly to dotnet test <path-to.dll> resulted in MSB1008: Only one project can be specified or vstest argument parsing errors.

Agent Behavior:
Reused MSBuild-specific command-line arguments when executing dotnet test directly against a pre-compiled .dll output.

Root Cause:
When dotnet test is pointed at a .dll instead of a .csproj/.sln, it delegates directly to VSTest (vstest.console), which expects vstest runner arguments and rejects MSBuild CLI flags.

Correct Behavior:
For direct compiled assembly tests, execute dotnet test <path-to.dll> --logger "console;verbosity=normal" without MSBuild parameters, and set MSBuild environment variables ($env:MSBUILDDISABLENODEREUSE="1") beforehand if needed.

Permanent Rule:
Do not supply MSBuild flags (/nodeReuse:false, /p:...) to dotnet test when targeting .dll binaries directly.

Verification Added:
scratch/run_all_suites_sequential.ps1 and targeted test scripts ran smoothly without argument errors.

Files / Components:
scratch/run_all_suites_sequential.ps1
scratch/run_targeted_copilot_tests.ps1

Status:
Resolved
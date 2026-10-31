# TASK023F.3 — credential wrapper standardization

Date: 2026-10-02. Scope: source-only changes to the two approved wrappers and isolated verification artifacts.

**Result: wrapper standardization verified with 21/21 synthetic cases. PostgreSQL authentication remains unresolved.** No CVFlow build/test suite, database connection, SQL, HBA edit/reload, password rotation, provisioning, network change, service restart, or n8n workflow action ran.

## Changed files

- `scratch/run_all_suites_sequential.ps1` — removed both embedded password assignments; added a credential gate before any build/test invocation.
- `scratch/run_task023e_verification.ps1` — removed cross-script fixture extraction; added the same credential gate before runner inspection or results-directory creation.
- `scratch/test_credential_wrappers.ps1` — isolated child-process tests using ephemeral synthetic credentials and stubbed dotnet/process/directory commands.
- `docs/agent/task023f3_credential_wrapper_standardization_report.md` — this report and safe verification instructions.

The shared TestConnectionHelper was not changed. Other legacy wrappers and the previous remediation probe launcher were outside scope and were not changed.

## Credential-source behavior

1. A nonempty CVFLOW_TEST_PASSWORD is preferred and retained exactly, even when PGPASSWORD is also present.
2. Otherwise a nonempty PGPASSWORD is used without copying it to the primary variable or changing its value.
3. If the primary variable is empty while fallback is available, the empty primary is removed. This allows TestConnectionHelper's null-coalescing lookup to reach PGPASSWORD.
4. If both variables are missing or empty, a generic error names the accepted variables and stops the wrapper before work begins. It contains no credential value.

No credential values are embedded, echoed, logged, hashed, copied into another credential variable, or persisted by the updated wrappers. Environment variables are the credential input mechanism. Nonempty supplied values are never overridden. Whitespace values are retained as explicitly supplied values, consistent with the helper's nonempty-string behavior; correctness is not inferred.

The sequential wrapper retains build → Domain → Application → Infrastructure → API ordering, invocation arguments, continue-through-suite-failures behavior, and aggregate exit status. The TASK023E wrapper retains its default Targeted stage, all six explicit stages, active-runner guard, results-directory behavior, invocation arguments, and exit propagation.

Both wrappers still explicitly select host 127.0.0.1, port 55432, database cvflow_test, and username cvflow_test_user. Tests seed an unrelated endpoint including port 5432 and verify replacement with the established explicit endpoint. No silent 5432 fallback was introduced.

## Executed verification

Safe rerun command:

```powershell
pwsh -NoProfile -File D:\CVFlow\scratch\test_credential_wrappers.ps1
```

The runner creates ephemeral synthetic values in memory, passes them privately through stdin, and never loads an existing fixture secret. Each scenario runs in a fresh PowerShell child process. Global stub functions shadow dotnet, Get-Process, and New-Item, so no native dotnet executable, database-mutating fixture, process inspection, or results-directory creation occurs. The parent environment is not changed.

Executed cases:

- Six credential cases for each wrapper: primary plus fallback, primary only, fallback only, empty primary with fallback, both missing, and both empty — 12 cases.
- TASK023E default stage and Build/Domain/Application/Infrastructure/Api stages — 6 additional cases; explicit Targeted was covered by the credential cases.
- Active-runner rejection, TASK023E nonzero dotnet exit propagation, and sequential-suite failure with continued ordering and aggregate failure — 3 cases.

**21 passed, 0 failed in the final complete run.** All relevant child logs and arguments were checked for synthetic-value leakage. Credential choice, preservation, exact suite arguments/order, endpoint selection, and exit behavior were asserted. All three PowerShell files parsed without errors; source guards found no password-variable assignments or fixture-reading/extraction code in either wrapper. Native dotnet/database work: **0**.

During harness development, scoped stub-state access, native-versus-function colon-argument handling, and expected-array nesting required corrections. The final complete run above followed those corrections. These were harness failures, not PostgreSQL authentication results or application-suite failures. No real credential values were printed or exported.

## Remaining authentication blockers

The last authentication execution report records exact-file rollback to the original trust policy after the fixture-derived credential failed SCRAM over both TCP and sockets. This source-only task did not inspect or change the running policy and cannot establish credential/verifier correspondence.

An operator still needs a privately supplied credential corresponding to cvflow_test_user. If it is unavailable, dedicated-role password rotation requires separate approval. Any renewed HBA change/reload and the full independent authentication matrix also require authorization. Synthetic wrapper passes and historical trust-backed 461/461 results do not prove SCRAM compatibility or credential correctness.

The previous remediation probe launcher's fixture-extraction fallback no longer has an embedded assignment to read from the standardized sequential wrapper. It must receive an explicit approved credential through its existing environment inputs before any separately authorized use; it was not run or changed here. Other legacy test runners may still override credentials and were not standardized by this bounded task.

AGENT LEARNINGS APPLIED: LEARN-001/002/006 distinguish synthetic control-flow evidence from authentication/database verification; LEARN-004 reuses installed PowerShell without new dependencies; LEARN-013 preserves native dotnet arguments for assembly execution. New learning candidate: PowerShell function stubs differ from native executables in scope and colon-token handling; the isolated harness accounts for both. AGENT_LEARNINGS.md was not changed.

Source-only work completed. Stop after reporting; no authentication remediation or TASK023F.3 provisioning is claimed.

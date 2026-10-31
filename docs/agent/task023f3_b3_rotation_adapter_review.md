# TASK023F.3 B3 PostgreSQL rotation adapter review

Date: 2026-10-02, Asia/Bangkok. **Verdict: B3 PARTIALLY PREPARED.** The mock adapter and adversarial harness are implemented. The live PostgreSQL adapter remains **BLOCKED and deliberately unimplemented**. No real PostgreSQL, psql, WSL, password rotation, SCRAM probe, HBA action, database provisioning or n8n action occurred.

## Scope and inventory

Relevant authentication plan/execution report, B2 implementation/review, implementation rules, verification rules and learnings were inspected. Expected PostgreSQL identity and rolled-back peer/trust/trust policy are historical, not fresh observations. TASK023E 461/461 and event-ledger provisioning status were not reverified or changed.

Files created under `D:\CVFlow\scratch\task023f3-credential-handoff\`:

| File | Purpose |
|---|---|
| `RotationAdapter.psm1` | Preview, impossible real-action gate, private state transitions and fixed native FAKE-session launcher/parser |
| `rotation-fake-child.ps1` | Harmless persistent child with adversarial identity/logging/prompt/submission/ACK responses |
| `rotation-adapter.ps1` | Default inert preview; Rotate always refuses |
| `test-rotation-adapter.ps1` | B3 test groups, native probes and B2 regression invocation |
| `b3-synthetic-results.json` | Sanitized final B3 results and session classifications |
| `b3-b2-regression-results.json` | Fresh B2 regression evidence, kept separate from ADMIN baseline |

Modified `test-handoff.ps1` only to accept a two-value validated ResultFile option. Its default remains `synthetic-results.json`; the new B3 runner selects the separate regression filename. The original nineteen B2 scenarios are unchanged. Existing `synthetic-results.json` retains the operator ADMIN 19 PASS / 0 FAIL / 0 BLOCKED evidence. `Handoff.psm1`, other B2 implementation files, existing CVFlow wrappers, TestConnectionHelper, B1, HBA scripts, production source, n8n exports and canonical documents were not edited. This is the only new report outside the allowed source directory.

## Implemented adapter behavior

The only executable transport starts `[Environment]::ProcessPath`, verifies its basename is pwsh.exe and passes the fixed local `rotation-fake-child.ps1` path and an enumerated scenario. There is no configurable executable, shell evaluation, psql/WSL call, SQL text or password-changing command. No real vault API exists in B3. Fake values are generated with the B2 helper after checking the current SID, logging policy and disposable private scope ACL. A base64 length check establishes framing only; it cannot prove that caller-supplied material is synthetic. Tests use newly generated dummy material exclusively.

One native process stays open for identity, logging and the FAKE exchange. Input/output frames are newline-delimited JSON, with a version marker and an unpredictable per-launch nonce sent initially through private stdin. Identity frames must match expected fields and types, with no extra fields: cluster 7686188509103464071, PostgreSQL 16 / 16.15, port 55432, postgres maintenance database, session/current/OS admin postgres, Ubuntu-24.04, socket /var/run/postgresql, peer, dedicated role cvflow_test_user with LOGIN and no SUPERUSER/CREATEDB/CREATEROLE/BYPASSRLS. These values are simulated assertions, not authenticated measurements.

Logging frames must match a conservative fixture policy; enabled statement/duration logging fails the fixture gate. Incoming frames and outgoing writes are limited to 4096 characters once framed, with bounded asynchronous reads/writes and a single overall deadline. Standard error drains independently while standard output is consumed one line at a time. Remaining streams are captured privately during cleanup. Raw output and exceptions are never returned. This prevents tested pipe deadlocks, but ReadLineAsync/ReadToEndAsync can buffer an oversized unframed stream before its eventual rejection or deadline; production memory quotas and streaming byte limits remain work, not a guarantee.

Secret absence is checked across native arguments and captured output. A deliberately echoing FAKE child demonstrates rejection with a sanitized result. Inherited PGPASSWORD/CVFLOW_TEST_PASSWORD and service/password-file selector variables are removed from child configuration without inspecting their values. Parent environment remains untouched. No plaintext is placed in SQL or command arguments. Dummy plaintext exists transiently in memory and the intended redirected input pipe; no zero-exposure guarantee is made.

The nonce detects mismatched/replayed framing within the mock protocol. It is not cryptographic authentication: the child sees it and can fabricate every assertion. Strict field matching is useful against malformed responses, not proof against a compromised child or server. The fixed scripts, executable and OS environment must be trusted before a live adapter can handle a real credential.

## State machine and approval boundary

Required future state specification:

```text
INITIAL -> SESSION_STARTED -> IDENTITY_VERIFIED -> LOGGING_VERIFIED
        -> APPROVED_FOR_ROTATION -> ROTATION_SENT -> RESULT_CLASSIFIED
Any failed gate -> STOP
```

Implemented B3 real-state path:

```text
INITIAL -> SESSION_STARTED -> IDENTITY_VERIFIED -> LOGGING_VERIFIED -> STOP
```

Identity/logging transitions require their respective validated evidence flags. Invalid ordering is rejected. APPROVED_FOR_ROTATION always throws RealOperationNotImplemented, including from an otherwise valid LOGGING_VERIFIED context. ROTATION_SENT and RESULT_CLASSIFIED are future specification only; there is no reachable implemented path to them. Request-PostgresRotation always throws the same refusal. No CLI flag, environment variable, approval file or test result enables a real operation.

After successful mock gates, adversarial transport tests may use a separate FAKE history: FAKE_PROMPT_VALIDATED, FAKE_SUBMISSION_ATTEMPTED, FAKE_ACK_VALIDATED. This history is not a production approval state. It transmits a `fake-submit` JSON frame only to the fixed harmless local child, never `\password`, SQL or a verifier. Preview does not submit password bytes. The native child is neither PostgreSQL nor a psql substitute.

The possible-submission flag is set before a write starts, because a throwing or timed-out write may have partially transferred bytes. There is exactly one launch per mock session and no retry/reconnect loop. Unknown outcomes stop without promoting pending credentials, substituting passwords or selecting another server.

## Result classification

| Mock condition | Sanitized classification |
|---|---|
| Exact ACK, expected frames, zero exit, clean streams | SIMULATED_COMPLETION; never actual rotation success |
| Explicit fake auth/authorization rejection | AUTHORIZATION_ERROR, nonzero native exit |
| Connection loss before possible submission | CONNECTION_LOSS_BEFORE_SUBMIT |
| Connection loss after possible submission | UNKNOWN_COMMIT_OUTCOME; exit retained |
| Missing ACK despite zero native exit | UNKNOWN_COMMIT_OUTCOME |
| Wrong identity / logging policy | INCORRECT_IDENTITY / LOGGING_GATE_FAILURE; no submission |
| Unexpected prompt | UNEXPECTED_PROMPT; no submission |
| Invalid/truncated fake input | INVALID_INPUT; no valid submission |
| Deadline before/after possible submission | TIMEOUT_BEFORE_SUBMIT / TIMEOUT_AFTER_SUBMIT_UNKNOWN |
| Malformed or unexpected output | UNEXPECTED_OUTPUT or UNEXPECTED_OUTPUT_AFTER_SUBMIT_UNKNOWN |
| Secret observed privately in output | SECRET_OUTPUT_REJECTED; no raw output returned |

Unexpected cleanup output cannot erase an earlier gate refusal. It sets an extra_output_rejected flag; if the preceding classification would otherwise indicate completion/preview, it changes that classification to rejection. Secret detection overrides other statuses. A development test caught the earlier cleanup-output overwrite; the final implementation was corrected and rerun. Native exit zero alone is explicitly tested as insufficient.

All sessions finish at real STOP and return process-disposed/stdin-closed metadata. Timeout termination addresses only the created harmless child. There is no descendant-tree, arbitrary-executable or full host-compromise security claim.

## Executed synthetic matrix

Final fresh B3: **22 PASS, 0 FAIL, 1 BLOCKED**, 23 groups. Native CLI checks also verified PreviewOnly and Rotate refusal exit 20. Final test process exit: 0. Counts are test groups, not assertions, SQL operations or deployments.

| Group | Executed behavior | Result |
|---|---|---|
| 01 | Exact persistent mock identity, FAKE ACK completion, preview with no submission | PASS |
| 02 | Wrong system identifier | PASS |
| 03 | Wrong port | PASS |
| 04 | Wrong admin | PASS |
| 05 | Missing dedicated role | PASS |
| 06 | Unsafe role attributes | PASS |
| 07 | Logging gate fails before submission | PASS |
| 08 | Submission before approval rejected; approval transition impossible | PASS |
| 09 | Unexpected prompt rejected before submission | PASS |
| 10 | Invalid and truncated fake input | PASS |
| 11 | Native timeout before fake submit | PASS |
| 12 | Native timeout after fake submit classified unknown | PASS |
| 13 | Native loss before fake submit | PASS |
| 14 | Native loss after fake submit | PASS |
| 15 | Lost ACK and zero-exit-without-ACK | PASS |
| 16 | One launch / zero retries across sessions | PASS |
| 17 | Generated dummy absent from native arguments | PASS |
| 18 | Independent captured streams safe; deliberate dummy echo rejected | PASS |
| 19 | Native stdin closed and process disposed | PASS |
| 20 | All PowerShell sources parse; prohibited command call sites absent | PASS |
| 21 | Fresh full B2 regression including operator-bound checks | BLOCKED |
| 22 | Wrong version/database/socket/distribution/peer, nonce mismatch, malformed frame, auth rejection and unexpected output | PASS |
| 23 | Disposable scope cleanup | PASS |

Fresh B2 regression, same sandbox runtime: **17 PASS, 0 FAIL, 2 BLOCKED**, nineteen retained groups. DPAPI round-trip/tamper checks remain blocked by sandbox SID ending 1008 versus configured ADMIN SID ending 1002. ACL group 05 passes. Original ADMIN artifact remains **19 PASS, 0 FAIL, 0 BLOCKED**; it predates B3 and is not a substitute for a fresh ADMIN B3 run. Group 21 is BLOCKED rather than PASS because two requested regression checks cannot run under this identity.

Runtime: PowerShell 7.6.5, `C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe`. No elevation or impersonation was used. No disposable synthetic directories remain. Tests exercise real local child processes, not PostgreSQL. Source call-site inspection is not packet tracing or proof against malicious arbitrary code executing as the same user.

Safe operator-context synthetic rerun, with logging controls reviewed first:

```powershell
& 'C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe' -NoProfile -NonInteractive -File 'D:\CVFlow\scratch\task023f3-credential-handoff\test-rotation-adapter.ps1' -ExpectedOperatorSid 'S-1-5-21-1092538559-2466953273-3291896789-1002'
```

This command uses generated dummy values and does not connect to PostgreSQL or load the real vault. A future result must be observed, not inferred from the command.

## Redirected psql prompt feasibility: live transport BLOCKED

Static PostgreSQL 16 source inspection shows that `\password` asks twice through simple_prompt_extended and encrypts client-side. The prompt helper tries `/dev/tty` first on Unix, falling back to stdin/stderr when terminal opening fails. Prompts are flushed text without newline framing. [PostgreSQL prompt source](https://raw.githubusercontent.com/postgres/postgres/REL_16_STABLE/src/common/sprompt.c)

Consequently, Windows redirected stdin does not by itself establish where WSL psql reads password replies or emits prompts. `-w` suppresses connection-password prompting; it is not a validated transport solution for the password-changing meta-command. Localized prompts, terminal availability, buffering, EOF/truncation and WSL stream forwarding remain untested. A newline JSON mock cannot prove compatibility with those non-newline interactive prompts.

B3 deliberately implements no psql transport or fallback. Real prompt framing must be demonstrated in a separately reviewed non-production protocol-verification task before any real secret is sent. Do not assume bulk-piping two password lines is safe: misframed input can be consumed by the wrong parser, unexpectedly echo or hang. The current mock parser would reject actual psql output and must not be reused unchanged as a live parser.

## Logging findings and read-only checklist

Client-side encryption protects plaintext from SQL text; it does **not** remove the verifier from SQL. PostgreSQL source constructs an ALTER USER password statement containing the encrypted password before sending it. A statement logger or audit extension may therefore record a SCRAM verifier. This is an inference from the command construction and logging behavior, not an observation of this cluster. [PostgreSQL password command implementation](https://raw.githubusercontent.com/postgres/postgres/REL_16_STABLE/src/bin/psql/command.c)

Before a separately authorized live operation, inspect effective same-session settings and approved controls for log_statement, log_duration, log_min_duration_statement, sampled duration/transaction logging, log_min_error_statement, error/context paths, pgaudit or other audit/extensions/hooks, client query echo/tracing, PowerShell transcription/module/script-block logging, debug/verbose capture and privileged instrumentation. Failed SQL and duration/statement logging can expose statement text; verifier confidentiality must be assessed even when plaintext is absent. [PostgreSQL logging documentation](https://www.postgresql.org/docs/16/runtime-config-logging.html)

The mock's conservative logging frame is a gate test, not a complete production checklist or a recommendation to change those settings. No database logging setting or extension was queried. No auditing or security control was disabled. If reviewers cannot establish acceptable handling of verifiers under required controls, live rotation stays BLOCKED; do not suppress mandatory logs as an automatic workaround.

## Trust boundary, reconciliation and approvals

Windows ADMIN SID and WSL OS postgres are different trust domains. A future trusted launcher must verify the Windows SID/platform/logging environment, approved executable provenance, WSL distribution, Linux process identity and exact socket/port. Within one still-open administrative connection, verified server results must establish the cluster, version, database, session/current user and dedicated role attributes before any sensitive write. Peer authentication and effective approved HBA need independent trustworthy evidence; a child printing `auth=peer` or a prior on-disk HBA snapshot is insufficient. Never reconnect between these gates and the write. Host administrators and same-user malicious code are outside the DPAPI/ACL isolation guarantee.

After an uncertain submission, do not retry automatically. The server may already have committed. Retain encrypted pending/previous state privately and reconcile through the separately approved peer-admin recovery procedure. A pending or active file does not establish server correspondence. Trust-backed authentication cannot prove password correctness. If active differs from the server, independent approved password-authentication verification or a new approved dedicated-role rotation may be needed. Restoring an encrypted file does not roll back a PostgreSQL password; old plaintext may be unavailable. No reset, verifier read or authentication probe occurred here.

Before any live implementation, obtain new scoped source approval for the actual trusted Windows/WSL adapter, prompt framing, bounded streaming/disposal, same-session evidence acquisition, logging review and an approval provider. Operational authorization must bind operator, cluster, role and one credential transaction; flags/files/environment alone are insufficient. Then obtain separate approvals for real vault/password rotation, HBA remediation plus negative auth checks, and database-writing regression/provisioning. None is granted by B3.

Stop on SID/profile, ACL, logging, policy, cluster, role, socket/distribution, framing, prompt, timeout, unexpected output or acknowledgment uncertainty. Real operations remain impossible in this release, and event-ledger provisioning remains blocked.

## Agent learnings applied

- LEARN-001/002/006: compilation/parsing, direct executed evidence, mock success, historical ADMIN results and blocked operator checks are distinguished.
- LEARN-004: installed PowerShell/.NET and existing B2 mechanisms reused; no dependency installation.

New learning candidate from an actual development failure: cleanup output initially overwrote an unexpected-prompt rejection. The corrected code preserves the first gate failure and separately rejects extra output. No changes were made to AGENT_LEARNINGS.md.

**STOP.** No password rotation, HBA modification, SCRAM probe, provisioning or workflow activation follows this report.

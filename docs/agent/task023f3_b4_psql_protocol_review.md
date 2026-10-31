# TASK023F.3 B4 psql password protocol review

Date: 2026-10-02, Asia/Bangkok. **Verdict: B4 PARTIALLY VERIFIED.** Incremental non-newline prompt handling and bounded FAKE transport are verified. Actual Windows-to-WSL forwarding, terminal routing, installed psql behavior and live success/commit evidence remain UNVERIFIED. Real operations remain disabled.

No actual psql, WSL, PostgreSQL connection, SQL, cluster creation, role mutation, real credential generation/store access, HBA action, application suite, service restart or n8n/provider operation was performed. Expected PostgreSQL identifiers and rolled-back peer/trust/trust remain historical. No live adapter was implemented.

## Files added and preserved

All source/artifacts below are under `D:\CVFlow\scratch\task023f3-credential-handoff\`:

| File | B4 purpose |
|---|---|
| `B4ProtocolTransport.cs` | Fixed harmless-child launcher, bounded byte pumps, incremental parser, deadlines/cancellation, sanitized result and disposal |
| `PsqlProtocolSynthetic.psm1` | Existing SID/logging preflight and in-memory compilation using installed PowerShell/.NET; explicit real-operation refusal |
| `psql-protocol-fake.ps1` | Harmless emulator of prompt/input behavior and failure scenarios |
| `test-psql-protocol.ps1` | B4 assertions plus fresh B3/B2 synthetic regression |
| `b4-environment-probe.ps1` | Disposable native parent environment/no-fallback probe |
| `b4-synthetic-results.json` | Sanitized executed B4 results, byte counts, classifications and regression metadata |

Regression regenerated `b3-synthetic-results.json` and `b3-b2-regression-results.json`. No B2/B3 implementation or test source was changed by B4. The original `synthetic-results.json` ADMIN 19/0/0 evidence remains intact. Existing wrappers, TestConnectionHelper, PostgreSQL scripts/configuration, canonical documents, production source and n8n workflows were not edited. This report is the only new file outside the authorized source directory.

## PostgreSQL 16.15 source-backed findings

Inspection used the pinned REL_16_15 source tag, matching the historically reported version. It does not establish the installed executable's patch provenance or current behavior.

| Question | Source-backed finding |
|---|---|
| Password command | `\password` requests a new value and confirmation; mismatches/cancellation fail, matching inputs proceed to encryption and submission |
| Unix terminal preference | The helper separately opens /dev/tty for reading and writing before considering redirected input |
| Exact fallback | If either open fails, any successful handle is closed and both streams fall back to stdin/stderr |
| No controlling terminal | If those opens fail, fallback applies; B4 did not observe the actual WSL launch environment |
| Prompt framing | Prompt text is flushed without a terminating newline; password input subsequently causes a newline to be flushed after echo restoration |
| EOF | The prompt helper converts absent input to an empty string; EOF is not an unconditional abort |

[Password command source](https://raw.githubusercontent.com/postgres/postgres/REL_16_15/src/bin/psql/command.c), [prompt helper source](https://raw.githubusercontent.com/postgres/postgres/REL_16_15/src/common/sprompt.c).

The line reader accepts an unterminated final line at EOF; it returns NULL only for an error or EOF with no characters. Thus a truncated line can still become password input. Combined with conversion of NULL to an empty string and the password command's equality check, two empty EOF responses can reach later processing; closing stdin cannot be treated as proof that no command was attempted. The emulator deliberately applies a stricter nonempty fixed-length dummy-input policy and does not claim to reproduce empty-password database effects. [Line reader source](https://raw.githubusercontent.com/postgres/postgres/REL_16_15/src/common/pg_get_line.c)

Client-side verifier construction follows the confirmation comparison. PQencryptPasswordConn with a NULL algorithm queries password_encryption on the same connection; its SCRAM branch builds the verifier locally. Merely running PostgreSQL 16 does not prove SCRAM was selected. B4 constructs no verifier. [libpq source](https://raw.githubusercontent.com/postgres/postgres/REL_16_15/src/interfaces/libpq/fe-auth.c)

The command builds an ALTER USER password statement containing the encrypted value and submits it through PSQLexec/PQexec. Successful returned results are cleared rather than printed as a dedicated completion ACK. PSQLexec can echo hidden queries to stdout and a logfile when enabled. The result-variable helper is documented as excluding slash-generated queries, so ordinary SQLSTATE/ERROR variables must not be assumed to describe this operation. Interactive connection-loss handling can attempt reset; noninteractive handling differs. [psql common source](https://raw.githubusercontent.com/postgres/postgres/REL_16_15/src/bin/psql/common.c)

A returned successful command result is not evidence of a committed transaction if a surrounding transaction is still open. Exit status and error-stop behavior depend on invocation/interactive state. Actual transaction state, prompt routing, connection-reset behavior and success evidence require separate operational verification; B4 supplies no accepted live commit acknowledgment. [Main loop source](https://raw.githubusercontent.com/postgres/postgres/REL_16_15/src/bin/psql/mainloop.c)

## Emulator assumptions and exclusions

The emulator is a Windows PowerShell child. It never opens /dev/tty, CONIN/CONOUT, WSL, a socket or database library. Tty-first is modeled by withholding redirected prompts/responses. Read-only/write-only tty-open cases model source-backed all-or-nothing fallback; they do not test actual Unix open failures. No echo-control terminal ioctl is exercised.

It uses the pinned English role/confirmation prompt forms, with stderr and LF separators following input. Byte-by-byte writes and explicitly buffered delayed flushes are exercised. It requires two matching 44-character dummy inputs and privately rejects absent/truncated/mismatched material. This fixed-length validation is a synthetic safety contract, not PostgreSQL password policy. Localized/UTF-8 prompts, CRLF transforms and live binary variations would be rejected by the current strict ASCII parser rather than guessed.

The initial B4_FAKE_START/READY/READY_ACK handshake and final B4_FAKE_DONE marker are invented synthetic control messages. None is a native psql message. They establish that a harmless child reached the test protocol and separate startup timing from scenario timing; they cannot authorize an operation or attest to a server. A nonce binds these messages to one child exchange but is not cryptographic authentication against that child.

The SilentPsql case deliberately provides no invented completion marker after two inputs and exits zero. It is classified UNKNOWN, demonstrating why the successful mock marker must not be mistaken for real psql confirmation.

## Incremental parser and bounded streams

The launcher can start only the current pwsh process with the fixed local emulator path and enumerated scenario. No executable/path override, shell-evaluated command, psql command, SQL or live flag exists. Both streams are read concurrently as byte chunks of at most 128 bytes; prompts are never read with ReadLineAsync.

The parser consumes only exact prefixes of the first prompt, then its input-completion newline plus the confirmation prompt, then the final input-completion newline. It rejects duplicates, wrong order, wrong role/extra requests and unrelated text. Each dummy response is sent only after its expected prompt has been fully received. It does not assume ordering between different streams: the synthetic READY acknowledgment prevents the emulator's first stderr prompt from racing ahead of bootstrap stdout processing; completion is accepted only with valid final stderr, marker and exit evidence.

Each stream has a hard 4096-byte quota, including synthetic control messages. Reading stops and fails closed at the quota, even for an exact-limit stream; it does not allocate an unbounded line. Capture text, queued chunks and prefix accumulators are bounded by these quotas. A direct in-memory drain probe proves the cap regardless of whether native malformed-output rejection stops a flood earlier. Native oversized/flood cases must be rejected and stay within limits; their first observed cause can be output-limit or prefix rejection depending on scheduling. No raw captured bytes are returned or persisted.

These are bounds on this transport's application buffers/output acceptance, not on the child's full heap, kernel pipe buffers, PowerShell runtime/JIT or privileged instrumentation. The harmless emulator allocates a fixed flood block. No generic hostile-process memory sandbox is claimed.

Startup has a 10-second deadline. Protocol/cancellation timers begin only after verified synthetic readiness; tests require ChildReady=true. A protocol deadline is shared by incremental reads, writes and waits. Input writes are fixed bounded responses, use cancellation and are cleared as byte arrays afterward. Cancellation tests execute both before any password response and after the second response. Cleanup has separate bounded exit/kill and pump-drain grace periods, totaling up to seven seconds; OS process creation/scheduling is not a hard real-time guarantee. All executed results confirm stdin closed, child exited and process disposed.

An initial full development run had two failures: short overall deadlines expired while pwsh was still starting, with zero output and zero responses. They were not counted as executed timeout-after-response/flood scenarios. The readiness handshake corrected that fixture weakness; final tests verify the scenario actually started. No privilege elevation or security-check bypass was used.

## Failure and uncertainty model

The possible-submission flag is set before starting the second response write. Partial writes may already enable the password operation. Every non-success after that point is prefixed UNKNOWN, including timeout, cancellation, connection/child loss, missing evidence, output rejection, leak detection and cleanup failure. Response one alone is insufficient to execute the modeled change, but its confidentiality remains relevant.

No retry/reconnect loop exists. Each test session starts one child and attempts at most two responses. Closed stdin is not reopened. Truncated first input is rejected without another response to a closed pipe; truncated second input is UNKNOWN. Even a fake success marker with nonzero exit is UNKNOWN. Missing marker with zero exit is also UNKNOWN. These classifications are conservative simulated outcomes, not database observations.

## Final executed matrix

Fresh B4: **31 PASS, 0 FAIL, 1 BLOCKED**, 32 groups. Process exit 0. Counts are groups, not individual assertions or actual PostgreSQL operations.

| Group | Evidence | Result |
|---|---|---|
| 01 | Correct two non-newline stderr prompts, two responses, marker and zero exit | PASS |
| 02 | Prompts split byte by byte | PASS |
| 03 | Buffered delayed flush | PASS |
| 04 | Modeled tty-first: no redirected prompt or response | PASS |
| 05 | Either tty-open failure models stdin/stderr fallback | PASS |
| 06 | Unexpected stdout before a response | PASS |
| 07 | Duplicate first prompt rejected | PASS |
| 08 | Wrong prompt order rejected | PASS |
| 09 | Missing first prompt deadline | PASS |
| 10 | Missing second prompt deadline after one response | PASS |
| 11 | EOF before first prompt | PASS |
| 12 | EOF between prompts | PASS |
| 13 | Timeout before submission | PASS |
| 14 | Timeout after first response | PASS |
| 15 | Timeout after second response UNKNOWN | PASS |
| 16 | Child exit before modeled change | PASS |
| 17 | Child exit after modeled change UNKNOWN | PASS |
| 18 | Lost completion marker UNKNOWN | PASS |
| 19 | Nonzero exit despite marker UNKNOWN | PASS |
| 20 | Unexpected zero exit without evidence | PASS |
| 21 | Both oversized streams rejected; direct byte-cap probe | PASS |
| 22 | Continuous output bounded and child cleaned up | PASS |
| 23 | Cancellation before/after possible submission | PASS |
| 24 | Extra input request after two responses UNKNOWN | PASS |
| 25 | Unterminated/truncated stdin, EOF and mismatch | PASS |
| 26 | Silent psql-like zero exit supplies no success proof | PASS |
| 27 | Intentional dummy leakage on each stream privately rejected | PASS |
| 28 | Argument/report absence of dummy value; categorical exception | PASS |
| 29 | Controlled native parent's environment unchanged; no password fallback | PASS |
| 30 | PowerShell syntax and prohibited command call-site inspection | PASS |
| 31 | Disposable scope cleanup | PASS |
| 32 | Complete identity-bound B2/B3 regression | BLOCKED |

Fresh regression: B3 **22 PASS / 0 FAIL / 1 BLOCKED**; B2 **17 PASS / 0 FAIL / 2 BLOCKED**. Required ADMIN SID ends in 1002; executing sandbox SID ends in 1008. B2 CurrentUser DPAPI round-trip/tamper checks are blocked, and the dependent full-regression groups reflect that. No ADMIN-only result is counted as a fresh sandbox PASS. Original B2 ADMIN 19/0/0 evidence is preserved.

Runtime: installed Codex-managed pwsh 7.6.5 at `C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe`. C# source compiled in memory through Add-Type with that runtime; no external compiler, new dependency or assembly output file was installed/created. No disposable synthetic directories remain.

One safe operator-context command for the complete FAKE suite plus B2/B3 regression, with recording controls reviewed first:

```powershell
& 'C:\Users\ADMIN\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe' -NoProfile -NonInteractive -File 'D:\CVFlow\scratch\task023f3-credential-handoff\test-psql-protocol.ps1' -ExpectedOperatorSid 'S-1-5-21-1092538559-2466953273-3291896789-1002'
```

This command does not run psql/WSL or load the real vault. The optional SkipRegression switch is for explicit development runs and records regression BLOCKED; it cannot enable a real operation. Final evidence above comes from a run without that switch.

## Secret handling and security limits

Dummy values are generated only after B2 SID/logging/ACL preflight. No existing password or verifier is read, copied, hashed, fingerprinted or persisted. Arguments carry only fixed executable/script/scenario metadata. Dummy values enter only the intended child's redirected stdin. Parent environment is not modified; known inherited password/service selectors are removed without reading their contents. A separate disposable native parent proves its own newly assigned dummy variables remain unchanged and empty explicit input cannot select environment fallback.

The intentional leak scenarios capture privately within quotas and return only rejection flags/status. Results contain counters and classifications, never prompt/raw response buffers, dummy value, verifier or secret fingerprint. Exception handling is categorical. No clipboard or plaintext file is used; all disposable scopes are removed. Clearing buffers/references does not guarantee erasure of immutable strings, crash dumps or OS copies.

Windows SID preflight cannot authenticate WSL OS postgres or a database backend. A compromised child can print plausible prompts and markers. Same-user/privileged code and executable/source substitution remain outside this synthetic proof. Process termination is for the fixed single child; a future WSL launcher needs separately reviewed descendant/session cleanup. Existing B2/B3 unbounded-read limitations remain unchanged; the new bounded transport is not wired into those components or a live adapter.

## Logging/verifier assessment

Encryption prevents plaintext from becoming the generated SQL literal, but the verifier remains inside that statement. Hidden-query echo can expose it on client stdout/logfile; server logging or audit hooks may also record it. This conclusion combines static command construction with logging policy; no current cluster log was inspected. A successful prompt exchange would not establish safe verifier handling.

Later read-only verification must inspect effective same-session password_encryption, log_statement, log_duration, log_min_duration_statement, duration sampling/transaction sampling, log_min_error_statement, query/error context and installed audit/extensions/hooks. Statement/duration/error logging can expose query text. Duration-only logging is not equivalent to logging full statements, but every associated control needs review. [PostgreSQL 16 logging documentation](https://www.postgresql.org/docs/16/runtime-config-logging.html)

Client review must cover psql hidden-query echo, startup files, logfile/tracing choices, locale/encoding, PowerShell transcription/module/script-block logging, verbose/debug settings, runtime configuration-file logging, ETW/EDR/debugger/crash-dump capture and privileged instrumentation. B2's policy checks are reused without disabling controls; they do not prove absence of all recording. Current pgaudit configuration, extension redaction behavior, statement/error/duration paths and host instrumentation remain UNVERIFIED. If mandatory logging cannot safely handle the verifier, live operation remains blocked; no automatic audit/log suppression is permitted.

## Remaining assumptions and exact next approvals

UNVERIFIED: installed psql binary/source correspondence; actual controlling terminal and both tty opens; Windows-to-WSL bytes/flush/EOF/cancellation/descendant cleanup; locale/encoding; actual stdin buffering; server algorithm and logging policy; effective HBA/peer identity; error-stop/noninteractive reconnect behavior; transaction/commit acknowledgment and password correspondence. Mock PASS proves none of these.

Minimum next steps require explicit, separate scopes:

1. **WSL transport-only approval:** execute a harmless non-database emulator in Ubuntu-24.04 through the intended Windows launch configuration, inspect safe process/terminal metadata and test byte/flush/EOF/cancellation behavior. No psql, database connection, role change, real secret, vault or service/config change in that scope. This can resolve forwarding and terminal assumptions without credential mutation.
2. **Real psql protocol approval:** name a separately isolated non-production endpoint and disposable dummy role, permitted connection/query/password-test actions, logging constraints and cleanup. Running `\password` requires a connected session and can mutate its role; any test role/cluster creation or dummy-role password modification must be explicitly authorized. It must not implicitly target the current CVFlow cluster/role, and must not reuse a real credential. No such environment was created in B4.
3. **Existing-cluster read-only approval:** separately inspect expected identity, role attributes and effective authentication/logging metadata through peer admin, without application records, password/verifier retrieval, mutation or secret submission. Historical HBA evidence alone is insufficient.

After those results, a new reviewed source change would be required to implement the actual psql/WSL transport, same-session cluster/role/logging evidence, trustworthy success/commit handling and operational approval provider. Real dedicated-role rotation, real vault access, HBA remediation and database-writing regression remain separate later approvals. A flag, environment variable, marker or passed test cannot grant them.

If future outcomes are uncertain after submission, stop and reconcile through separately approved peer-admin recovery; do not retry automatically or promote a pending credential. File restoration cannot reverse a PostgreSQL password change. Trust-authenticated success cannot establish password correspondence.

## Applied learnings and stop conditions

LEARN-001/002/006: direct executed counts, source-backed findings, simulated behavior, historical ADMIN evidence and blocked runtime checks remain distinct. LEARN-004: existing PowerShell/.NET and B2 helpers reused, no installation. Actual verification failure recorded: startup-only timeouts initially masqueraded as the targeted protocol stage; the handshake now requires proof of child readiness before stage assertions. No agent learning/rule document was modified.

Stop on identity/ACL/logging uncertainty, bootstrap failure, wrong prompt/order/stream/locale, output quota, EOF/truncation, cancellation/deadline, failed disposal, missing completion or any possible-submission uncertainty. B4 stops after this report. No actual psql/WSL operation, live implementation, password rotation, HBA action, SCRAM probe, provisioning or workflow activation follows automatically.

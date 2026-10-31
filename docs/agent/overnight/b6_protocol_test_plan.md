# B6 isolated psql protocol experiment — planning only

Verdict: **COMPLETE PREPARATION; execution BLOCKED pending B5, isolation and explicit approval.** No psql/cluster connection occurred. Existing B4 source findings are historical source-derived evidence, not installed-binary verification.

## Isolation and approvals

Use a new disposable PostgreSQL 16 cluster, NOT a database inside the existing CVFlow cluster for this experiment. Proposed private data root `/var/tmp/cvflow-b6-<operator-reviewed-id>` and private Unix socket root alongside it, owned by an independently verified ordinary test OS account; never infer nobody/default user. Cluster system identifier must differ from historical 7686188509103464071. Existing CVFlow port 55432/data root `/var/lib/postgresql/16/main` are denylisted. Proposed socket-only port 55433; no TCP listener, relay, firewall or network changes. Availability/permissions/binaries must be verified later, not assumed. No package install. No shared data-directory files, configs, role credentials or CVFlow connections.

Separate named approvals: B6 read-only executable/identity inspection; disposable cluster setup/start/role creation and synthetic password changes; isolated protocol sessions and failure injection; orderly stop/verified-directory teardown. Approval identifies operator SID, distro/user, exact paths/binaries/new system identifier, dummy role `cvflow_b6_dummy`, permitted SQL and time/resource budget. No approval here. If owned-path proof or restrictions require prohibited privilege changes, STOP.

Proposed constraints: one connection per actor, max_connections 5, short statement/lock/connect timeouts, each case <=30s, whole experiment <=15min, bounded 4KiB protocol captures. Small predefined fixture only; cap directory growth at an operator-reviewed budget and monitor own scope; hard OS memory/disk/process limits need a supported nonprivileged supervisor and are NOT established. Standard PostgreSQL initialization can spawn background children; B5 cleanup must be solved before launching it. Python emulator cannot prove PostgreSQL descendant containment.

Setup after approval: verify existing binaries/provenance/version and safe OS identity; exclusive-create private directories with reviewed DACL/mode; initialize cluster; configure socket-only authentication and verifier-safe logging in this isolated scope; start only exact directory with owned supervisor; verify distinct system identifier in same admin session; create one disposable nonprivileged login; stage synthetic secrets only in memory/private encrypted scope. Never reuse cvflow_test_user. Stop/check all test-owned children before teardown; resolve real paths and identity first, and refuse cleanup on unknown ownership. No broad process kill or automatic recursive deletion. Record sanitized metadata, not SQL/password/verifier material.

## Evidence matrix (all real observations NOT RUN)

| ID | Experiment and future evidence | Independent success/negative oracle |
|---|---|---|
| B6-01 | Exact executable absolute path, file provenance, psql --version, server version and distinct cluster identity | Installed version/source correspondence; no inferred match from server version |
| B6-02 | Controlled terminal availability for own process; both tty opens vs one/none | Own categorical open/stream metadata; never record terminal input; tty-first case sends no redirected secret |
| B6-03 | Actual fallback non-newline prompts, split writes, locale/encoding pinned | Two expected role-specific prompts observed incrementally, bounded response writes; no invented B4 DONE ACK |
| B6-04 | Two matching synthetic values, mismatch, empty EOF, partial final line, EOF between prompts | Fresh independent auth to dummy role; old/new outcome comparison without displaying values; EOF is not an unconditional abort |
| B6-05 | Same-session password_encryption=scram-sha-256 and client-side behavior | Safe metadata classification only; never retrieve/export stored verifier; source evidence separately labeled |
| B6-06 | Connection loss before command, during submission, after server action but before observation | Unknown outcome quarantined; independent password authentication reconciles; no blind reissue |
| B6-07 | ON_ERROR_STOP and noninteractive invocation, startup disabled, hidden query echo disabled | Known unrelated harmless failure stops later sentinel SQL; \password-specific results separately checked; exit code not sole oracle |
| B6-08 | Transaction commit/rollback experiment on disposable role | Auth from a new nonpooled independent connection after explicit COMMIT; rollback retains old correspondence; SELECT success inside open transaction insufficient |
| B6-09 | Fresh SCRAM new credential, old credential and unrelated synthetic wrong value | New succeeds, old/wrong fail, exact dummy user/cluster; no trust or pgpass fallback, no pooled authenticated session |
| B6-10 | Client hidden query echo/logfile/error modes plus server statement/error/duration/audit paths | Source/control inspection and synthetic-only exposure detection without printing secret/verifier; recording-capable modes outside reviewed safe scope remain BLOCKED |
| B6-11 | Crash after staging, after rotation, before active promotion | Same transaction's staged synthetic value retained and privately tested; active not promoted before verified correspondence |

Source-derived: REL_16_15 opens /dev/tty for both directions, fallback if either fails, flushes non-newline prompts, accepts partial EOF input, constructs verifier client-side according to same-session algorithm, submits hidden SQL; native completion is not a B4 marker. B4 fake values were intentionally stricter than psql. Synthetic results prove bounded fake parsing only. Installed binary, tty state, actual error-stop/transaction semantics, authentication and logging remain unverified.

Do not use verifier string equality, prompt completion, transport exit zero, a subsequent query in the same still-open transaction or a trust-authenticated login as commit/password evidence. Recovery reconciles fresh independent SCRAM first; if neither staged nor prior private credential authenticates, stop for narrowly scoped dummy-role reset approval. No conclusions extend automatically to the existing cluster.

References: `D:/CVFlow/docs/agent/task023f3_b4_psql_protocol_review.md`; [psql official invocation/error controls](https://www.postgresql.org/docs/16/app-psql.html). Current server logging/instrumentation never inspected. No raw verifier-bearing query may enter evidence.

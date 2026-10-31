# HBA SCRAM plan — review-only, no reload or connection

Verdict: **COMPLETE PREPARATION; execution BLOCKED on credential correspondence and fresh identity.** Historical remediation rolled back because supplied fixture failed TCP and socket SCRAM; historical 8 PASS/2 FAIL/4 NOT VERIFIED is not fresh. Historical post-rollback trust exposure persists as a known risk, not freshly measured.

## Exact proposed order (only if freshly identical historical three-rule policy)

```text
local all postgres peer
local all all scram-sha-256
host all all 127.0.0.1/32 scram-sha-256
```

Only method tokens of the two identified trust records change. Preserve all selectors/order/other bytes, owner postgres:postgres and mode 0640 subject to fresh metadata. No new IPv6/nonloopback rule, narrow trust exception, listen/relay/network change. If parsed rules, includes, address selectors, ordering, path or ownership differ, stop and produce a new reviewed diff, not apply this template. First-match HBA processing has no fallthrough after failed authentication; keeping peer first allows postgres OS peer admin while rejecting other OS accounts requesting postgres. Both general Unix socket and IPv4 loopback trust must be remediated; TCP alone leaves local role impersonation.

[PostgreSQL HBA matching rules](https://www.postgresql.org/docs/16/auth-pg-hba-conf.html) govern the ordered match; matching a socket peer line and failing it does not proceed to SCRAM/trust.

## Preflight and credential prerequisites

Fresh same-session peer-admin metadata must pin system identifier 7686188509103464071, port 55432, database/server version, `/var/lib/postgresql/16/main`, configured/resolved `/etc/postgresql/16/main/pg_hba.conf`, parsed source order/includes/options/errors, listener bindings and actual server-observed relay client address. Preserve an authenticated peer session and a proven exact-file recovery mechanism before edit. No TCP superuser credential assumption.

cvflow_test_user must be enabled LOGIN, non-superuser, intended role attributes and verified private credential correspondence. Safe classification may report NONE/MD5/SCRAM without ever reading/exporting verifier values. SCRAM verifier existence is insufficient; old fixture failed despite one. Role rotation/setup is separate approval. postgres historically has no password: peer remains supported; postgres TCP login becomes unavailable as intended, not a demand to rotate superuser credentials.

Compatibility inventory: both standardized PowerShell wrappers pin 55432 and select nonempty CVFLOW_TEST_PASSWORD then PGPASSWORD; helper default 5432 is not an acceptable operator shortcut. Set host/db/user/port explicitly for all probes. Npgsql 8.0.3.0 and node-postgres 8.17.0 were historically available under trust; fresh SCRAM compatibility is NOT verified. Existing relay paths resolve to server loopback historically; fresh recheck mandatory. No trust-authenticated success validates a password. No silent client alternate port/password-file/service/pool fallback.

## Reviewed future sequence, rollback and test oracles

1. Obtain separate exact edit/reload/rollback approval naming target cluster/HBA and acceptable client interruption window. Confirm peer recovery and credentials before touching policy; establish how the first positive SCRAM check will be safely made while trust is active (controlled authorized candidate window, immediate rollback on failure; never pretend pre-change trust proves it).
2. Exclusive create restricted exact-byte backup outside any include path, fsync, compare source/backup checksums and owner/mode; record nonsensitive HBA file digest only, never secret fingerprint. Prepare same-directory temp file, same metadata, exact two-method change; verify source unchanged against preflight before atomic replacement.
3. Parse complete candidate via approved metadata before reload; any error/unknown include blocks reload. Targeted reload through retained peer session, not service restart; true signal is insufficient. Confirm fresh load/parsed state and new independent clients, not existing pooled sessions.
4. Positive independent matrix: fresh peer postgres; fresh socket cvflow_test_user from independently suitable non-postgres OS user; fresh Windows nonpooled Npgsql TCP and node-postgres TCP on 55432; exact server/role identity only. Use active private secret with no output/argv/persistence. All positive paths must succeed.
5. Negative independent matrix: test role without password and synthetic wrong password over socket and TCP; non-postgres OS user requests postgres socket -> peer reject; postgres TCP without password -> auth reject; reachable ::1/nonloopback must have no unauthorized match. Clear PG service/password-file/environment fallback, disable prompts/startup and pooling, fresh processes/timeouts. Distinguish credential rejection from network refusal/timeouts: unreachable path is BLOCKED, not authentication PASS. No application records read.
6. Only separate regression authorization permits CVFlow database-writing suites. Run approved wrappers in child processes with private primary credential and fixed endpoint; host removals keep dispatcher disabled. Record actual fresh counts, DB cleanup scope and independent contexts; never rerun provisioning.
7. Any legitimate SCRAM failure, parser/load mismatch, unapproved client impact or recovery loss -> STOP; restore only if live HBA still matches this candidate and backup integrity/identity match, preserving owner/mode. Reload restored bytes via retained peer recovery, fresh peer check and explicit classified expected trust checks if approved. Do not overwrite a concurrent admin edit. Record rollback state and residual exposure prominently.

Rollback restores HBA policy only, not a rotated password or SQL privileges. Reintroduced socket/TCP trust again allows role selection without password, including TCP superuser impersonation; it is a compatibility recovery, not secured completion. Authentication controls who may enter as a role; SQL ACLs/membership determine what that role can do afterward. Both require separate effective checks before automation isolation approval.

No implementation scripts or configuration changes prepared here; this runbook is not an executable apply authorization. Independent auth probes and db-writing regression approvals remain distinct.

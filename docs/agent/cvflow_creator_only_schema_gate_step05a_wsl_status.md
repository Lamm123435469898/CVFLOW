# Schema Gate Step 05A — controlled WSL initialization and cluster status

Date: 2026-10-03. Report timestamp: 22:14:10 +07:00; status observations immediately preceded the report.

**Verdict: authorized WSL initialization succeeded; status tooling reported PostgreSQL 16/main ONLINE on port 55432. Database connectivity, identity, schema and authentication remain UNVERIFIED.** No PostgreSQL start command or database client was invoked. No Q0–Q5 execution or Phase 01B work followed.

## A. Exact commands and exit statuses

Reviewed the [Step 04 environment report](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_step04_environment.md) and verified the existing fixed Windows WSL executable path through file metadata. Step 04 had demonstrated sandbox access denial. The two WSL operations below each went through a separate execution-tool approval request for outside-sandbox execution; both requests were allowed before execution. No failed launch was bypassed or automatically retried, and no elevation/impersonation or permission-change command was used.

### 1. Minimal named-distribution initialization

```powershell
& 'C:\Windows\System32\wsl.exe' --distribution Ubuntu-24.04 --exec /usr/bin/true
$startupExit = $LASTEXITCODE
[pscustomobject]@{Operation='Named WSL initialization only';ExitCode=$startupExit} |
    ConvertTo-Json -Compress
exit $startupExit
```

**Exit status: 0.** No Linux shell profile or arbitrary initialization script was requested by this command. The command initially remained in progress; the existing execution session was polled once without sending input, then completed successfully. No additional process was launched by the poll.

### 2. Primary cluster-status observation with bounded output

```powershell
$clusterOutput = & 'C:\Windows\System32\wsl.exe' --distribution Ubuntu-24.04 --exec /usr/bin/pg_lsclusters --no-header 2>&1
$statusExit = $LASTEXITCODE
[pscustomobject]@{Operation='pg_lsclusters status only';ExitCode=$statusExit} |
    ConvertTo-Json -Compress
if ($statusExit -eq 0) {
    foreach ($clusterLine in $clusterOutput) {
        $clusterMatch = [regex]::Match([string]$clusterLine, '^\s*(\d+)\s+(\S+)\s+(\d+)\s+(\S+)')
        if ($clusterMatch.Success) {
            [pscustomobject]@{
                Version=$clusterMatch.Groups[1].Value
                Name=$clusterMatch.Groups[2].Value
                Port=$clusterMatch.Groups[3].Value
                Status=$clusterMatch.Groups[4].Value
            } | ConvertTo-Json -Compress
        } elseif (-not [string]::IsNullOrWhiteSpace([string]$clusterLine)) {
            [pscustomobject]@{Status='UNRECOGNIZED_STATUS_OUTPUT';RawOutputSuppressed=$true} |
                ConvertTo-Json -Compress
        }
    }
}
exit $statusExit
```

**Exit status: 0.** Returned one parsed cluster record and no unrecognized-output category. Only version/name/port/status were emitted; raw owner/data-directory/log-path fields from status-tool output were not displayed or persisted. No data directory or configuration file was opened by the agent. `pg_lsclusters` was used as the expressly authorized existing status utility; its internal metadata reads are not an independent configuration-file investigation.

Supporting Windows-only commands were `Get-Content` of the Step 04 report, `Get-Item -LiteralPath 'C:\Windows\System32\wsl.exe'` projected to FullName, and `Get-Date -Format 'yyyy-MM-ddTHH:mm:sszzz'`; these completed with execution-tool exit status 0. Report creation/verification were local filesystem operations. No `systemctl`, `service`, `psql`, `pg_isready`, listener check or network probe was executed in Step 05A.

## B. WSL initialization result

The explicitly selected `Ubuntu-24.04` invocation of `/usr/bin/true` completed successfully. The subsequent invocation of its existing status utility also succeeded. This verifies successful entry/initialization in the approved execution context. No distribution settings, packages or networking were changed.

It does not establish the exact moment of a Stopped-to-Running transition: Step 04's state was an earlier observation, not a pre-launch state measurement for this task. No post-task shutdown was authorized or performed.

## C. PostgreSQL cluster-status observations

| Reported major version | Cluster name | Displayed port | Status | Expected cluster present |
|---|---|---|---|---|
| 16 | main | 55432 | online | Yes, 16/main |

No unexpected cluster or port was returned. The utility reports major version 16, **not patch version 16.15**. `online` is the utility's cluster-status observation, not a SQL connection or successful authentication. It does not identify database `cvflow_test`, the current login/effective role, jobs schema, TLS behavior or Windows relay reachability. Service-manager status was not separately inspected because the primary utility supplied the requested bounded observation.

## D. Comparison with historical Step 04 evidence

[Step 04](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_step04_environment.md:33) reported Ubuntu-24.04 Stopped and no matching Windows listener records on 55432/55433. This task successfully initialized the named distribution and then obtained an online cluster-status record.

The historical [TASK023E identity report](D:/CVFlow/docs/agent/task023e_postgresql_verification_report.md:42) recorded PostgreSQL 16.15, cvflow_test and cvflow_test_user, with port 55432. The current **reported major/name/port** match the historical expected 16/main/55432 values. Patch version, database contents/identity and role remain historical only; matching status metadata does not establish the same physical server instance.

Windows listeners were not rechecked in this task. Their present status and any automatically managed relay behavior remain unverified; no forwarding process was deliberately launched or restored.

## E. Evidence classification

| Finding | Classification | Evidence/limit |
|---|---|---|
| Ubuntu-24.04 initialization command completed | VERIFIED | `/usr/bin/true` invocation, exit 0. |
| Expected 16/main cluster appears | VERIFIED status observation | `pg_lsclusters`, exit 0; one record. |
| Reported cluster online and port 55432 | VERIFIED status observation | Does not prove Windows endpoint connectivity or database identity. |
| PostgreSQL patch version 16.15 | HISTORICAL ONLY | No patch-version command or SQL executed. |
| Database cvflow_test / historical user cvflow_test_user | HISTORICAL ONLY | Not verified by cluster status. |
| Current Windows listeners/relay route | UNVERIFIED | No listener/network operation in this task. |
| Current server identity, schema, roles, authentication, TLS, search_path | UNVERIFIED | Requires a separately approved bounded inspection, not inferred from status. |
| Development uses this instance | UNVERIFIED | No configuration reconciliation beyond prior static reports. |
| Whether PostgreSQL activated during WSL boot or was already online | UNVERIFIED | No immediate pre-start cluster observation or boot-event inspection. |

## F. Is separate PostgreSQL startup authorization required?

**No PostgreSQL startup is presently proposed:** the status utility reports online. Do not issue a start/restart/reload merely to repeat that state. If a later authorized status check reports down and startup is desired, an exact separately approved PostgreSQL startup action is required; this task's WSL-start authorization does not include it.

Existing WSL startup behavior may activate already-configured Linux services. This report cannot claim that no PostgreSQL process started automatically when the distribution initialized. It establishes that **no PostgreSQL service-control/start command was issued**, no startup configuration was changed, and the first cluster observation was online. Automatic boot activation is distinguished from an agent-issued PostgreSQL startup action; its timing/cause remains unverified.

Q0–Q5 still needs separate explicit approval and the [Step 03 prerequisites](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_step03_readiness.md:44): exact target/schema/resolution, named inspection/evaluated roles, private authentication mechanism, approved client/binding strategy, TLS policy, available transport and acknowledged catalog-review limits. Neither this status observation nor WSL initialization authorizes relay recovery or a database connection. Test-instance results must not be treated as Development schema verification.

## G. Scope confirmation and stop

No PostgreSQL start/restart/reload/stop command, database connection, SQL, migration, relay/forwarding recovery, service-control action, configuration change, role/password/schema/data change, API/worker/Docker startup, build, test or reset helper was executed. No alternate endpoint, port probe or fallback was used. No HBA/configuration/data-directory inspection, credential/connection-string/token/environment-value or authentication-file access occurred.

The only authorized infrastructure action was initializing Ubuntu-24.04. Its possible pre-existing automatic service activation cannot be excluded and is disclosed above; no claim of zero automatic activation is made. Only this new report was written. Source, EF mappings, migrations, security settings and historical evidence were preserved.

LEARN-001/006 applied: successful status commands are not PostgreSQL connectivity, authentication, physical-schema or creator-only acceptance PASS. Historical results were not rerun.

**STOP. No PostgreSQL startup, relay recovery, Q0–Q5 execution or Phase 01B work follows without its separately scoped explicit authorization.**

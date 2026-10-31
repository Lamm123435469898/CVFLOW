# Milestone 11 — execution handoff

Date: 2026-10-04. Workspace: `D:\CVFlow`. Authorized read-only investigation and two reports completed. No database or implementation acceptance claimed.

## B1. Executive summary

The effective Development database cannot be established without an operator declaration. Current startup reads DefaultConnection through standard WebApplicationBuilder configuration and passes it into Npgsql/EF. No separate Development target constant, custom provider selection or explicit jobs schema/search_path was found. Base/Development appsettings and launchSettings exist but their value-bearing contents remain unread.

cvflow_test is explicitly documented for integration tests; its actual exclusive use or sharing with Development is unknown. A cvflow reference in an automation design is not a Development designation. Proposed automation databases are not API targets or proof of provisioning. Historical PostgreSQL/fixture observations do not close this gap.

The one permitted fresh Windows-only WSL listing again exited -1, with no usable records; host discovery stopped without retry or distribution entry. Current PostgreSQL metadata remains historical only.

Relevant source still agrees with Milestone 10: creator mapping/attribution, real metadata reader, authorizer DI and Job guards remain missing. The focused four-endpoint Batch 1 plan is retained, not implemented. SchemaInspector remains compiled historically and unexecuted, with its authentication gate closed. Physical schema is insufficiently evidenced, not verified incompatible.

The next action is only a six-field non-secret target declaration. Then the exact database/authentication/runtime compatibility and a catalog-only execution boundary can be approved without guesses or new infrastructure.

## B2. Current decision

**DEVELOPMENT TARGET UNRESOLVED — OPERATOR DECLARATION REQUIRED.**

Reporting COMPLETE; database target/schema/execution readiness unresolved. Do not treat report completion as a runtime PASS. Full field-by-field evidence is in [target resolution](D:/CVFlow/docs/agent/cvflow_milestone11_target_resolution.md).

## B3. Evidence matrix

| Class | Finding | Evidence / limit |
|---|---|---|
| CONFIRMED static | API target comes from DefaultConnection; unqualified jobs mapping; separate test selector. | [Program:15/23](D:/CVFlow/src/CVFlow.Api/Program.cs:15), [Infrastructure DI:15](D:/CVFlow/src/CVFlow.Infrastructure/DependencyInjection.cs:15), [JobConfiguration:12](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Configurations/JobConfiguration.cs:12). No runtime settings read. |
| DOCUMENTED | cvflow_test fixture purpose; proposed automation test database; local user-secrets convention. | TestConnectionHelper:49, wrappers, Architecture:1093, dedup design:11. Documentation is not current existence/selection. |
| HISTORICAL | Ubuntu-24.04, PostgreSQL16/main,55432; cvflow_test_user test identity; socket/operator UID observations. | TASK023E and Steps05A/07/08; not current API target or cluster state. |
| Fresh failed observation | Windows WSL listing child/tool exit -1; no usable records, no timeout, raw failure suppressed. | Exactly one 15-second-bounded attempt; cause unknown. No fresh accepted PostgreSQL/distribution metadata. |
| UNKNOWN | Intended API environment/profile; effective provider; Development name/route/port/app role/schema/search_path; sharing and exact instance. | Cannot be obtained safely from unopened secret-bearing configuration under this scope. |
| Source checkpoint | Milestone10 ownership/mapping gaps remain; no relevant new feature found. | Current Job/configuration/JobService/DI/guard search; retained 16-route plan. Not another full audit. |
| Inspector | Step09I compiled; not executed; approved mechanism absent. | AuthenticationGate still denies; Linux UID1000/socket/55432/major16 restrictions remain. No rebuild. |
| Physical schema | **INSUFFICIENT** | No current approved Development Q0–Q5 result; no verified incompatible column or relation. |

## B4. Exactly one next milestone

**Operator declaration of the effective Development API database target using six non-secret fields.** This is the smallest dependency that actually unlocks a targeted approval. No WSL repair, alternative database, repeat build/audit or Batch1 implementation is proposed as the next action.

## B5. Minimal operator request

Reply with these fields only; **UNKNOWN is acceptable**:

```text
Intended API environment / launch profile:
Development database name:
Host or Unix socket / port:
Intended jobs schema / application search_path:
Application role name:
Is this cvflow_test or another database?:
```

No password, token, private key, full connection string, private configuration or diagnostic dump. No need to run a database client to answer. If a field remains unknown, keep inspection blocked for that field rather than guessing. This request is the pending handoff, not a claim of approval by silence.

## B6. Future catalog-inspection approval boundary — proposal only

Once target fields are declared, compare them against the existing tool's fixed Linux effective UID1000, socket `/var/run/postgresql`, port55432, PostgreSQL major16 and accepted identifier syntax. Current target compatibility is UNKNOWN; do not assert a mismatch or force the database to fit the tool. Linux runtime/ordinary username, live transport and exact intended cluster are also unverified. No automatic startup or elevation.

An execution approval must name the exact database/schema/cluster/route, inspection login/effective role, evaluated application principal, ordinary Linux identity and approved client/authentication mechanism/TLS expectations (or explicitly Unix socket). The inspector has **no enabled authentication mechanism**: current binary is not executable for this purpose merely because SQL approval is granted. Any necessary gate-source/authentication/target-compatibility implementation requires separate exact source authorization and verification. Do not remove the gate, try trust, substitute postgres/SET ROLE or use another client under this milestone.

Conditional approved session sequence, **not executable now**:

1. Confirm exact existing transport/identity/client without starting services; stop on mismatch or unavailable prerequisites.
2. Open only the approved target using approved private authentication; no credential output or arbitrary caller SQL.
3. Begin repeatable-read/read-only transaction; retain reviewed local timeout safeguards; run Q0 identity/safeguard check first.
4. Only on matching database/login/effective role/version/safeguards run fixed Q1–Q5 with native positional bindings: Q5Role role $1; Q5Privileges schema $1/application role $2. Inspect catalogs only, no application rows.
5. Keep Q1-I disabled unless separately approved. Retain unknown inheritance/default-expression and application-search_path equivalence as limitations; catalog grants are not successful persistence.
6. Roll back and disconnect under observed ownership/cleanup controls. Retain 5s connection/command/statement, 1s lock, 30s idle, 50s work/60s total observation bounds and bounded sanitized output. A disposal/pending lifecycle uncertainty stops later provider operations; no blind retry or backend/process kill.

The required physical facts remain exact target/cluster/port/schema/relation, id UUID PK, created_by existing UUID/nullability, defaults/generated behavior/triggers/inheritance, inspection visibility and application privileges. Missing/incompatible metadata means stop/review, not DDL/reset/backfill. No inspection command is offered with guessed target/roles.

Database connection and fixed catalog execution approval is separate from authentication source/credential handoff, any WSL/PostgreSQL/relay startup, schema/security remediation, database-writing regressions and application implementation. No new infrastructure/client is proposed. Current milestone authorizes none of them.

## B7. Future Batch 1 readiness

Retain the [Milestone10 focused plan](D:/CVFlow/docs/agent/cvflow_milestone10_final_handoff.md) and [09H plan](D:/CVFlow/docs/agent/cvflow_creator_only_phase01b_readiness.md), with **exactly** POST `/api/jobs`, GET/PUT `/api/jobs/{id:guid}`, PATCH `/api/jobs/{id:guid}/status`. Dependencies: compatible current physical-schema evidence, then exact separate source/build/offline-test approval. No migration or new ownership model.

Likely files: Domain/Entities/Job.cs; Infrastructure/Persistence/Configurations/JobConfiguration.cs; Application/Jobs/JobService.cs; **new** Infrastructure/Persistence/Queries/JobAccessMetadataReader.cs; Infrastructure/DependencyInjection.cs; API/Controllers/JobsController.cs for required error normalization only. Conditional Jobs/JobRepository.cs adjustment only if needed to preserve creator on full Update. All paths rooted at `D:\CVFlow\src\`; exact absolute paths and proposed tests already listed in Milestone10, not recreated as new artifacts here.

Required behavior: nullable creator mapped to verified existing column, trusted server actor on creation, minimal AsNoTracking metadata before full reads/effects, mandatory scoped authorizer/reader DI, generic equal foreign/missing 404, owner equality/Admin existing/legacy-null semantics, creator unchanged on PUT/PATCH including Admin legacy operations, and no unchanged-status no-op bypass. No client owner field or optional authorization constructor.

Offline proposed tests: JobCreationIdentityTests, JobOperationsAuthorizationTests, JobOwnershipModelTests, JobAccessMetadataReaderOfflineTests and updated isolated JobsControllerTests; real DI without API/worker startup or connection; retain primitive/adapter/filter tests. Fictional A/JobA, B/JobB, Admin, Legacy and Missing: invalid actor401/unsupported403 before metadata, foreign/missing identical404, no denied protected reads/writes/effects, correct positive creator/response, no owner spoofing, update preservation. Offline model/query-shape tests do not prove physical SQL behavior.

JobRepository round-trip creator mapping/preservation and positive metadata queries require separately approved isolated database-writing tests. Existing fixture resets application data; never use it for metadata inspection. Historical test counts are not fresh acceptance. Other twelve routes remain unprotected until their later approvals. Preserve background-worker persistence without fabricated HttpContext/Admin, and public interview-token/webhook boundaries. No product beta security certification from Batch1 alone.

## B8. Actual scope and stop

Exactly two authored changes, both new reports:

- `D:\CVFlow\docs\agent\cvflow_milestone11_target_resolution.md`
- `D:\CVFlow\docs\agent\cvflow_milestone11_execution_handoff.md`

Operations: targeted local document/source reads/searches and filename/existence checks; two inspection-shell environment-selection presence checks without values; one bounded failed Windows WSL listing. No other file edit or temporary script/executable. No database/client/SQL/inspector/app runtime, candidate records, secrets/credentials, connection values, environment dump, network probe, WSL distribution/service start/stop/entry, elevated retry, HBA/role/privilege change, migration, build/test, package install, worker/provider/n8n activation or deployment.

All required input files existed. Milestone10 and historical evidence preserved. LEARN-001/006 applied; no new learning registry entry or invented PASS. **STOP. Await target declaration and separately scoped execution/implementation approval.**

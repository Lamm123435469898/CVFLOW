# Schema Gate Step 02 — Development versus historical WSL test database

Date: 2026-10-03. Mode: strictly static audit; report only.

**Conclusion: UNVERIFIED whether the Development API uses the historical integration-test database.** Current source proves separate configuration-selection mechanisms, not separate physical databases. They could select the same target or different targets. No effective Development configuration or current server identity was inspected. Step 01's unresolved target remains unresolved.

## A. Historical facts and evidence

The following are historical observations recorded on 2026-10-01, not fresh verification:

| Historical fact | Repository evidence |
|---|---|
| Windows connection returned database `cvflow_test`, user `cvflow_test_user`, server port `55432` | [TASK023E PostgreSQL verification report](D:/CVFlow/docs/agent/task023e_postgresql_verification_report.md:42), lines 42–47. |
| Windows endpoint was `127.0.0.1:55432` | Same report, line 44. |
| PostgreSQL 16.15 on Ubuntu, cluster `16/main` | Same report, lines 18, 49–51. |
| Ubuntu-24.04 WSL had been stopped; connection recovery depended on existing forwarding/service behavior | Same report, lines 11, 17–22. |
| WSL Python forwarder listened on port 55433; Windows built-in wslrelay provided localhost ports 55432/55433 | Same report, lines 19–21. The alternative Windows Python forwarder was not started, line 22. Do not conflate these processes or assume they are running now. |
| A sandbox TLS failure differed from the outside-sandbox result | Same report, line 13. This does not establish a current TLS policy, credential correctness or endpoint availability. |
| Recorded full-regression result was 461 passed | Same report, section 11. Historical result was not rerun. |

The [earlier closure report](D:/CVFlow/docs/agent/task023e_final_closure_report.md:3) explicitly identifies its blocked attempt as superseded by the PostgreSQL verification report. This reconciles historical closure status; neither report establishes today's Development API target. Historical process IDs, listener observations and successful authentication are not current-state evidence.

## B. Current source facts

All line references below refer to files inspected in this task. Only source-level names, control flow and non-secret fixture endpoint constants are reported; no resolved connection string or credential value was inspected.

| Source | Static finding |
|---|---|
| [API Program.cs](D:/CVFlow/src/CVFlow.Api/Program.cs:15), lines 15, 23–25 | Uses `WebApplication.CreateBuilder(args)`, reads `ConnectionStrings:DefaultConnection` via `GetConnectionString("DefaultConnection")`, rejects missing configuration, and passes it to Infrastructure. No test-helper selection occurs in this bootstrap. |
| [Infrastructure DI](D:/CVFlow/src/CVFlow.Infrastructure/DependencyInjection.cs:13), lines 13–22 | Builds NpgsqlDataSource from the supplied configuration and uses EF Core `UseNpgsql`. It does not select `cvflow_test` itself or map recruiter identity to a database login. |
| [TestConnectionHelper.cs](D:/CVFlow/tests/CVFlow.Infrastructure.Tests/Persistence/TestConnectionHelper.cs:42), lines 42–50 | Test connection construction uses `CVFLOW_TEST_PASSWORD` then `PGPASSWORD`; independent endpoint variables are `CVFLOW_TEST_HOST`, `CVFLOW_TEST_PORT`, `CVFLOW_TEST_DATABASE`, `CVFLOW_TEST_USERNAME`. Defaults in source are localhost, **5432**, `cvflow_test`, `cvflow_test_user`. No environment values were read. |
| [Sequential wrapper](D:/CVFlow/scratch/run_all_suites_sequential.ps1:19), lines 19–22 | Explicitly assigns test endpoint selection to `127.0.0.1`, `55432`, `cvflow_test`, `cvflow_test_user`. Source assignment is not evidence that this wrapper was run or that these are current process values. |
| [TASK023E wrapper](D:/CVFlow/scratch/run_task023e_verification.ps1:18), lines 18–21 | Explicitly selects the same fixture endpoint/database/user as the sequential wrapper. Both wrappers reference the standardized credential-variable names at lines 3–9; neither was executed. |
| [PostgreSqlTestDatabase.cs](D:/CVFlow/tests/CVFlow.Infrastructure.Tests/Persistence/PostgreSqlTestDatabase.cs:68), lines 68–79 | Reset helper is documented to delete application data, obtains its connection through TestConnectionHelper and rejects a database name other than `cvflow_test` before deletion. This is a writing fixture, not a schema-inspection client. A name check alone does not establish physical instance identity. |
| [SafeWebApplicationFactory.cs](D:/CVFlow/tests/CVFlow.Api.Tests/Helpers/SafeWebApplicationFactory.cs:14), lines 14–23 | Clears logging providers and removes hosted services. This inspected helper does not itself establish database selection/isolation; individual test setup may replace dependencies. Do not treat all API tests as evidence of one physical target. |
| [JobConfiguration.cs](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Configurations/JobConfiguration.cs:11), lines 11–16, 36 | Maps unqualified `jobs` and its `id`; explicitly omits `created_by`. |
| [CVFlowDbContext.cs](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/CVFlowDbContext.cs:38) | Applies entity configurations; no default schema is declared in this context. |
| [Canonical DDL](D:/CVFlow/docs/source-of-truth/DDL.sql:104), lines 104–105, 123 | Defines unqualified `jobs`, UUID primary-key `id` and nullable UUID `created_by`. No deployed column/schema evidence follows. |
| [Architecture](D:/CVFlow/docs/source-of-truth/ARCHITECTURE.md:8), [DDL](D:/CVFlow/docs/source-of-truth/DDL.sql:12) | Platform intent is PostgreSQL 16+ with pgvector; no Development endpoint follows from this intent. |

**Important source discrepancy:** wrappers pin 55432, but the shared test helper defaults to 5432 when `CVFLOW_TEST_PORT` is absent. This is a confirmed source-level fallback, not evidence that any current invocation used 5432. No fallback was exercised or changed. A future inspection must specify the approved port and must not use a wrapper/test fixture to discover it.

References reviewed also include the [schema-gate plan](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_plan.md), [Step 01 report](D:/CVFlow/docs/agent/cvflow_creator_only_dev_db_target_discovery.md), [Phase 01A report](D:/CVFlow/docs/agent/cvflow_creator_only_phase01a_implementation.md), implementation rules and relevant agent learnings. Phase 01A's historical offline authorization-primitive tests do not establish physical schema, endpoint enforcement or Development database identity.

## C. Configuration selection comparison

| Aspect | Development API | Integration-test setup |
|---|---|---|
| Selection interface | Framework configuration key `ConnectionStrings:DefaultConnection`. | TestConnectionHelper's `CVFLOW_TEST_*` variables and source defaults. |
| Possible inputs | Base/environment-specific JSON, configured Development user secrets, environment provider, command-line inputs and framework host fallback. | Test endpoint variables; wrapper assignments when those wrappers are actually invoked. |
| Credential-source names | Not determined from the secret-bearing value; private configured connection mechanism. | `CVFLOW_TEST_PASSWORD` then `PGPASSWORD` in source. No values inspected or password correctness inferred. |
| Link proving shared target | None established in inspected source/documents. | Fixture names match historical test observations; this does not connect them to the API's effective `DefaultConnection`. |
| Runtime environment | Actual Development selection/launch profile unverified. | Historical execution used the WSL-backed test instance; current test invocation state unverified. |

`ConnectionStrings__DefaultConnection` is the conventional environment-provider name for the API key. `DOTNET_ENVIRONMENT` and `ASPNETCORE_ENVIRONMENT` are relevant environment-selection names. No presence or values were inspected. A Development JSON filename does not prove selected environment, winning provider or database.

As documented with its evidence limitations in Step 01, standard default application precedence to consider is, highest to lowest: command-line inputs → application environment variables → configured Development user secrets → environment-specific JSON → base JSON, with host fallback where applicable. This is framework-default reasoning, not a captured provider list. Local reference documentation reviewed in Step 01 describes Generic Host defaults; it is not a direct runtime trace of this application's WebApplicationBuilder. No claim about conflicting bootstrap environment variables is used to select a target.

Appsettings, launchSettings, secret stores, environment values and runtime command-line values were left unopened/uninspected. Exact launcher/profile, content root and effective overrides remain operator confirmations. Setting test variables does not, in the inspected bootstrap, automatically assign `DefaultConnection`; conversely, no evidence excludes an operator configuring it to the same instance.

## D. Explicit identity status

VERIFIED below means current **source mechanism/constant**, not a currently connected database. HISTORICAL ONLY means recorded past runtime observation. UNVERIFIED means current effective identity has not been established.

| Field | Development effective target | Historical test runtime | Current static test setup |
|---|---|---|---|
| Database name | UNVERIFIED | HISTORICAL ONLY: `cvflow_test`. | VERIFIED: wrapper assignment/helper default `cvflow_test`; runtime unverified. |
| Schema | UNVERIFIED | UNVERIFIED: cited identity evidence does not establish intended jobs schema. | UNVERIFIED: no schema selection established by inspected setup. |
| Host | UNVERIFIED | HISTORICAL ONLY: Windows `127.0.0.1`. | VERIFIED: wrapper assignment/helper default localhost; runtime unverified. |
| Port | UNVERIFIED | HISTORICAL ONLY: `55432`. | VERIFIED: wrappers 55432; helper fallback 5432; runtime unverified. |
| Login/effective role | UNVERIFIED | HISTORICAL ONLY: reported user `cvflow_test_user`; login/effective-role distinction not separately established by this historical identity summary. | VERIFIED: wrapper assignment/helper username default `cvflow_test_user`; effective role unverified. |
| Application `search_path` | UNVERIFIED | UNVERIFIED | UNVERIFIED: unqualified mapping does not prove resolution. |
| Transport | UNVERIFIED | HISTORICAL ONLY: Windows localhost relay to WSL Ubuntu PostgreSQL, with separately described forwarding processes. | UNVERIFIED as a current available path; no launch/listener inspection performed. |

Same host/port/database-name text would still need authoritative current confirmation; names alone cannot establish physical identity across restarted/replaced instances. An inspection principal's search_path cannot establish the API's resolution context.

## E. Minimum operator confirmations

Supply only these non-secret facts; no connection string, credential or environment dump:

1. Actual API environment, launcher/profile and content root; which provider supplies `DefaultConnection`, accounting for overrides. Confirm its non-secret host/port/database selection privately, without sharing the value-bearing configuration.
2. Exact Development endpoint/transport, database and jobs schema, plus an explicit answer whether this is intended to be the historical integration-test instance. Confirm application unqualified `jobs` resolution/search_path.
3. Application login/effective role and any startup role changes; separately approved inspection principal and existing private authentication mechanism. Confirm expected server version and TLS/certificate requirements.
4. Existing approved metadata client/path, bound-parameter and startup-script behavior, and whether transport is already available without infrastructure startup.

These confirmations distinguish intended configuration from historical observation. If runtime identity is later checked, it requires separate session approval; this report cannot certify current physical identity.

## F. Proposed next approval boundary

**Could historical `cvflow_test` be a future metadata-only target? Conditionally yes; presently unapproved and unverified.** It must first be confirmed as the intended target and have an approved schema/principal/client/TLS/available transport. If it is not the Development target, its metadata can support only that test instance, not Phase 01B Development schema acceptance. Record that scope explicitly rather than relabeling it Development.

After the confirmations, seek separate approval for one bounded session using the existing [Q0–Q5 schema-gate plan](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_plan.md:51), exact endpoint/port/database/schema and named inspection/application roles. Require the approved private credential mechanism, read-only repeatable-read transaction, client connection bound, transaction-local 5s statement/1s lock/30s idle limits, 60s overall budget, bound schema/role parameters, stop-on-error and ROLLBACK/disconnect cleanup.

No application rows, writes, test reset helpers, test wrappers, API startup, ORM initialization, SET ROLE, alternate endpoint/5432 fallback, schema changes or infrastructure recovery are included. Q0 must confirm session identity before Q1–Q5 proceed. Unavailable transport, authentication failure, mismatched identity, missing/incompatible columns or ambiguous resolution means stop, rollback/disconnect and propose a separately scoped action. Trust-authenticated success would not prove password correctness.

Any needed WSL/relay/service startup, private credential handoff, authentication repair, schema remediation, database-writing regression or Phase 01B implementation requires its own explicit authorization. No such action is requested or executed as part of Step 02.

## G. Security boundaries and fresh evidence

No database connection, SQL execution, network probe, WSL/Docker/API/PostgreSQL/relay startup, service operation, build or test occurred. No actual connection-string value, credential, environment-variable value, secret store, password verifier or authentication file was read or displayed. Appsettings and launchSettings contents were not opened. Inspection of test source used names/control flow and non-secret fixture constants; it did not resolve a runtime connection string.

File/document inspection used the provided Windows shell tool. No application, infrastructure or verification child process was launched. Only this report was created; source, configuration, historical evidence, EF mappings, migrations and security policies were preserved. Fresh evidence is static inspection only; historical results were not rerun.

AGENT LEARNINGS APPLIED:

- LEARN-001 — no runtime/build/test PASS inferred from report completion.
- LEARN-006 — PostgreSQL source and historical counts distinguished from current executed verification.
- LEARN-007 — writing/reset fixture identified and excluded; database name alone does not prove isolation.

**STOP. Development-versus-test database equality remains UNVERIFIED. No database target is runtime VERIFIED by this audit.**

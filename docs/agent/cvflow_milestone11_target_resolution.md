# Milestone 11 — Development target resolution

Date: 2026-10-04. Workspace: `D:\CVFlow`. **DEVELOPMENT TARGET UNRESOLVED — OPERATOR DECLARATION REQUIRED.** Authorized bounded read-only work completed; target not guessed, no database access.

## A1. Objective and inputs

Resolve the effective Development API PostgreSQL database/route/schema/principal sufficiently to propose the existing catalog-only inspection. A named test fixture or a conventional database name is not an effective Development target.

Existence check succeeded for **all 12 required inputs**: master prompt, implementation/verification rules, canonical DDL/Architecture, four Milestone 10 reports, Phase 00 contract, Phase 01B readiness and Step 09I report. Relevant sections were reviewed; no missing document fabricated. LEARN-001/006 applied: source/configuration intent, historical executions and fresh OS observations are separate evidence classes.

## A2. Actual configuration trace

```text
Actual launcher/profile/environment/content root: UNKNOWN
  → WebApplication.CreateBuilder(args) [Program.cs:15]
  → framework default configuration providers; no app-added target provider found
  → GetConnectionString("DefaultConnection") [Program.cs:23]
      absent value throws; no test/default database fallback here
  → AddInfrastructure(connectionString) [Program.cs:25]
  → NpgsqlDataSourceBuilder(connectionString) [Infrastructure DI:15]
      EnableDynamicJson / UseVector → Build [16–18]
  → AddDbContext<CVFlowDbContext>, UseNpgsql(dataSource) [20–22]
  → ApplyConfigurationsFromAssembly [CVFlowDbContext.cs:38]
  → JobConfiguration.ToTable("jobs") [12], without explicit schema
  → actual database/schema resolution depends on the unopened effective settings
```

Anchors: [API bootstrap](D:/CVFlow/src/CVFlow.Api/Program.cs:15), [Infrastructure registration](D:/CVFlow/src/CVFlow.Infrastructure/DependencyInjection.cs:13), [context](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/CVFlowDbContext.cs:38), [mapping](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Configurations/JobConfiguration.cs:12).

Targeted source search found no added AddJsonFile/AddUserSecrets/AddEnvironmentVariables/AddCommandLine/ConfigureAppConfiguration/WebApplicationOptions/UseEnvironment/SetBasePath registration, nor explicit HasDefaultSchema/SearchPath selection. This describes inspected source, not the evaluated runtime configuration provider collection.

Relevant framework inputs to account for: appsettings.json, environment-specific JSON, Development user secrets where configured, application environment provider and command-line arguments. Standard application precedence (highest first) is command line → application environment → configured Development user secrets → environment JSON → base JSON, with host fallback. This is default-framework reasoning reused from [Step 02:55](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_step02_reconciliation.md:55), **not a captured runtime provider/value list**. Conflicting DOTNET_ENVIRONMENT/ASPNETCORE_ENVIRONMENT values were not used to infer API environment.

Key names: `ConnectionStrings:DefaultConnection`, environment spelling `ConnectionStrings__DefaultConnection`, `DOTNET_ENVIRONMENT`, `ASPNETCORE_ENVIRONMENT`. Filename checks confirm base/Development appsettings and launchSettings exist; **their contents and values were not opened**. User-secrets values/identifier, connection strings, runtime command lines and private diagnostic files were not inspected. Architecture [1093](D:/CVFlow/docs/source-of-truth/ARCHITECTURE.md:1093) documents local user secrets, not a database name or proof that the provider is active.

A narrowly scoped presence check of the two non-secret environment-selection names in the **inspection shell only** found both unconfigured; no values printed. That shell is not a running API process and cannot establish API environment/default/provider. No connection/credential environment names or complete environment dump were inspected.

## A3. Evidence-backed target candidates

Each discovered database identifier has exactly one requested purpose classification. Documentation of purpose is separate from existence/current runtime selection.

| Name | Purpose classification | Evidence | Current target conclusion |
|---|---|---|---|
| `cvflow_test` | **TEST — EXPLICITLY DOCUMENTED** | [TestConnectionHelper:49](D:/CVFlow/tests/CVFlow.Infrastructure.Tests/Persistence/TestConnectionHelper.cs:49); both test wrappers; [TASK023E identity:42](D:/CVFlow/docs/agent/task023e_postgresql_verification_report.md:42). | Confirmed fixture purpose/static default; historical successful test identity, not current Development target. |
| `cvflow` | **UNKNOWN PURPOSE** | [Dedup design:11](D:/CVFlow/docs/agent/task023f3_dedup_design.md:11) names it separately from cvflow_test/Odoo when excluding existing app databases from the proposed ledger. | Mention is not a Development designation, current existence or a winning DefaultConnection value. Do not select it. Other matches are HTTP paths/headers/effect keys, not database evidence. |
| `n8n_cvflow_automation` | **HISTORICAL / UNVERIFIED** | [Dedup design:5](D:/CVFlow/docs/agent/task023f3_dedup_design.md:5), 9: dedicated integration database proposal, not execution approval/result. | Proposed automation purpose, not an API Development database; no existence claim. |
| `n8n_cvflow_automation_test` | **TEST — EXPLICITLY DOCUMENTED** | Same design:11 explicitly proposes separate integration tests after approval. | Explicit planned test purpose; no provisioning/current existence inferred. |

No explicitly documented Development/shared target was found in the inspected source-of-truth/setup/security reports. No `cvflow_dev`/`cvflow_development` target designation found by targeted documentation search; they are **not invented candidates**. Application/product name, webhook path and header/effect-key tokens were excluded as false database-name evidence. Proposed integration objects were read only to classify names; no automation investigation or provisioning performed.

## A4. Bounded WSL metadata

Reviewed sanitized Milestone 10/Step 05A/Step 06C/Step 07/Step 08 evidence first. It supplied historical platform/cluster clues but not current registration state. Made **one** fresh permitted Windows listing attempt:

```text
C:\Windows\System32\wsl.exe --list --verbose
```

In-memory ProcessStartInfo wrapper, fixed arguments, UseShellExecute=false/CreateNoWindow=true, redirected async streams, 15-second observation deadline. No file or background script created. Successful output would be restricted to distribution/name/state/generation; raw failure output suppressed.

Observed actual child exit **-1** and execution-tool exit **-1**; stderr-presence=false; sanitized category **LIST_FAILED**. Deadline was not exceeded. **No usable distribution record obtained; result inconclusive.** This matches the earlier failure code but does not establish a common cause, permissions defect, stopped WSL or broken PostgreSQL. No diagnosis, escalation, retry, Linux entry, startup or recovery followed.

Ubuntu-24.04, PostgreSQL 16/main, port 55432 and patch 16.15 remain **historical** (TASK023E/Step05A). Step07 records operator-observed socket/UID/client metadata; Step08's failed UID check leaves Linux execution prerequisites unresolved. No fresh PostgreSQL/socket/cluster observation or connectivity evidence. Host discovery STOPPED after the failed listing.

## A5. Development versus tests / target-evidence matrix

Test helper uses independent CVFLOW_TEST_HOST/PORT/DATABASE/USERNAME selection; password source names CVFLOW_TEST_PASSWORD then PGPASSWORD were reviewed in source only, with **no values accessed**. Source defaults include 127.0.0.1, **5432**, cvflow_test and cvflow_test_user. Wrappers explicitly pin 55432 ([sequential:20](D:/CVFlow/scratch/run_all_suites_sequential.ps1:20), [TASK023E:19](D:/CVFlow/scratch/run_task023e_verification.ps1:19)). This existing helper/wrapper port discrepancy was not exercised/changed; no future inspection fallback to 5432. No wrapper/test execution.

Bootstrap does not feed these test variables into DefaultConnection. There are **separate source selection mechanisms**, but physical database separation/sharing is UNKNOWN. cvflow_test is explicitly a test fixture; **exclusive test-only use, Development use and shared runtime use are not established**. No current source conflict identifies two competing effective Development targets.

| Required field | Status | Evidence | Confidence / limit |
|---|---|---|---|
| Intended API environment/profile | UNKNOWN | CreateBuilder(args), named config filenames only. | Runtime not observed; shell metadata cannot select it. |
| Effective configuration provider | UNKNOWN | DefaultConnection lookup confirmed, no explicit custom provider override found. | Chain high-confidence static; winning provider unknown. |
| Development database name | UNKNOWN | No sufficient explicit Development designation. | Do not infer cvflow/cvflow_test. |
| Host or socket | UNKNOWN | Historical test localhost; proposed local inspector socket. | Neither proves Development transport. |
| Port | UNKNOWN | Historical test 55432; test helper source fallback 5432. | Explicit Development value missing. |
| WSL distribution | HISTORICAL | Ubuntu-24.04 in sanitized reports; fresh listing failed. | Current state/registration unknown. |
| PostgreSQL cluster | HISTORICAL | 16/main in TASK023E/Step05A. | Current instance/status unknown. |
| Application principal name | UNKNOWN | cvflow_test_user is historical fixture identity only. | No API principal declaration. |
| Effective role | UNKNOWN | No API session/role-switch observation. | Must not equate fixture login with API role. |
| Schema | UNKNOWN | ToTable("jobs") unqualified; no default schema source found. | No inferred public schema. |
| Search path | UNKNOWN | No explicit code setter found; unopened effective configuration/server defaults may affect it. | Inspection search_path cannot prove application resolution. |
| Test database separation | DOCUMENTED | Independent test helper/wrapper and API configuration paths. | Purpose/selections documented; actual physical separation UNKNOWN. |

CONFIRMED facts here are static lookup/control flow, fixture purpose and actual failed child exit, with cited sources. No intended Development target field is promoted to CONFIRMED.

## A6. Necessary unresolved inspection prerequisites

First need only the operator's non-secret environment/profile, Development database, host-or-socket/port, schema/search_path, application role and whether it is cvflow_test or another database. UNKNOWN is valid; do not request a connection string or password.

Before later execution, additionally approve exact existing cluster/route, ordinary Linux username/effective UID, named inspection login/effective role/evaluated app role, current availability without startup, approved authentication/client/runtime and TLS policy or explicit Unix socket transport. Existing inspector restricts Linux UID 1000, socket `/var/run/postgresql`, port 55432 and major16 ([CatalogInspector:32](D:/CVFlow/tools/CVFlow.SchemaInspector/CatalogInspector.cs:32), [TargetSettings:9](D:/CVFlow/tools/CVFlow.SchemaInspector/TargetSettings.cs:9)). Development compatibility is **UNKNOWN**, not a demonstrated mismatch. Do not force target to tool assumptions.

AuthenticationGate still unconditionally denies before connection construction; no available execution authorization from successful compilation. Q1-I remains disabled. No new framework/client/gate bypass proposed. Any required authentication source correction or target-compatibility change must be separately scoped, not silently bundled into SQL approval.

## A7. Physical schema and source-change checkpoint

**PHYSICAL SCHEMA INSUFFICIENT.** No current adequate Development catalog result found. All eleven required facts remain unresolved: exact target, cluster/port, schema, relation identity, id UUID PK, creator UUID, nullability, defaults/generated behavior, triggers/inheritance, application privileges and inspection identity/visibility. No verified incompatibility.

Fresh relevant source remains consistent with Milestone 10: Job.Id Guid; no Job.CreatedBy; JobConfiguration omits created_by and schema; JobService repository-only/no trusted attribution; no production metadata reader, authorizer DI or service guard call sites. DDL at 104/105/123 retains UUID PK and nullable UUID creator. No relevant new implementation found; retain Milestone 10 reconciliation rather than repeat its full audit. This checks current semantics against reported evidence, not a reconstructed byte-for-byte historical Git diff.

SchemaInspector retains Step09I successful-compilation history; no rebuild/execution. AuthenticationGate/Q1-I/terminal-disposal state and budgets remain in source. Existing Q0–Q5 are catalog-only, with known inheritance/default/runtime limitations retained; no substitute client or trust probe.

## A8. Scope confirmation

Only this report and `D:\CVFlow\docs\agent\cvflow_milestone11_execution_handoff.md` authored. No existing files modified; no scripts/executables/SQL files created. One failed Windows-only WSL listing, local documentation/source/path inspection and two shell environment-selection presence checks only. No distribution entry/start/stop, privilege escalation, PostgreSQL/client/SchemaInspector execution, database connection, SQL, real CV/application data, credential store/value/verifier access, network probe, build/test, migration, HBA/role/privilege/configuration/service change, installation, n8n/worker activation or deployment.

**STOP: target unresolved; independent permitted work finished.**

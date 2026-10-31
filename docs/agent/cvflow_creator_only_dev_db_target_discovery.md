# Creator-only authorization — Schema Gate Step 01

Date: 2026-10-03. Scope: static Development-target discovery only.

**Verdict: target UNVERIFIED; Q0–Q5 execution BLOCKED pending operator confirmation and separate approval.** Static source establishes the configuration mechanism and intended logical relation, but does not identify the effective Development database. Discovery stopped at that boundary. No Phase 01B implementation is authorized by this report.

## A. Verified source facts

Line references below refer to the current files inspected during this task.

| Evidence | Established fact | Limit |
|---|---|---|
| [Program.cs](D:/CVFlow/src/CVFlow.Api/Program.cs:15), lines 15, 23–25 | `WebApplication.CreateBuilder(args)` supplies configuration; the API reads `GetConnectionString("DefaultConnection")`, rejects a missing connection string, and passes it to `AddInfrastructure`. | Source does not identify the winning provider or its value. |
| [DependencyInjection.cs](D:/CVFlow/src/CVFlow.Infrastructure/DependencyInjection.cs:13), lines 13–22 | The supplied string builds an Npgsql data source used by EF Core `UseNpgsql`. | No target, TLS mode or database login has been extracted. JWT recruiter identity is not evidence of a database role. |
| [CVFlow.Api.csproj](D:/CVFlow/src/CVFlow.Api/CVFlow.Api.csproj:4) | API targets .NET 8 using the Web SDK. No `UserSecretsId` declaration appears in this project file. | This alone does not exclude generated/imported user-secret metadata or external configuration. No build was performed. |
| [JobConfiguration.cs](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/Configurations/JobConfiguration.cs:11), lines 11–16, 36 | EF maps `jobs`, with `id` as key and `ValueGeneratedNever`; the mapping explicitly omits `created_by`. No schema is supplied to `ToTable`. | No physical relation or creator persistence is proved. |
| [CVFlowDbContext.cs](D:/CVFlow/src/CVFlow.Infrastructure/Persistence/CVFlowDbContext.cs:38) | Context applies assembly entity configurations; this context does not declare a default schema. | Unqualified relation resolution must be confirmed in the application database context. Do not assume `public`. |
| [DDL.sql](D:/CVFlow/docs/source-of-truth/DDL.sql:104), lines 104–105, 123 | Canonical unqualified `jobs` definition: `id UUID PRIMARY KEY DEFAULT gen_random_uuid()` and nullable `created_by UUID`. Primary key implies non-null `id`. | Canonical DDL is design evidence, not evidence of deployment. It contains writes and must not be executed as inspection. |
| [DDL.sql](D:/CVFlow/docs/source-of-truth/DDL.sql:12), [ARCHITECTURE.md](D:/CVFlow/docs/source-of-truth/ARCHITECTURE.md:8) | Documented platform is PostgreSQL 16+ with pgvector. | Actual server version is unverified. |
| [Phase 01A report](D:/CVFlow/docs/agent/cvflow_creator_only_phase01a_implementation.md:1), [schema-gate plan](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_plan.md:7) | Production creator metadata reader/persistence and physical-schema confirmation remain separate work. | Historical offline results were not rerun and do not prove schema readiness. |

Required references reviewed: Phase 00 contract, Phase 01A implementation report, schema-gate plan, canonical Architecture/DDL, master prompt and implementation rules. No undocumented ownership or deployment model is introduced.

Filename-only inspection confirmed these files exist; their contents were not opened:

- `D:\CVFlow\src\CVFlow.Api\appsettings.json`
- `D:\CVFlow\src\CVFlow.Api\appsettings.Development.json`
- `D:\CVFlow\src\CVFlow.Api\Properties\launchSettings.json`

Their presence proves neither selected environment nor effective connection configuration. Whether launch profiles specify an environment, and which profile the operator uses, remain UNVERIFIED.

## B. Configuration resolution: facts and limits

The application requests configuration key `ConnectionStrings:DefaultConnection`. The conventional environment-provider spelling is `ConnectionStrings__DefaultConnection`; this is a variable **name**, not a value inspected in this task.

The inspected application bootstrap uses framework defaults and supplies command-line arguments; no custom application configuration provider ordering or explicit environment selection was found in that bootstrap. It does not force Development merely because `appsettings.Development.json` exists.

Local installed reference documentation was inspected as static text:

- `C:\Program Files\dotnet\packs\Microsoft.AspNetCore.App.Ref\8.0.29\ref\net8.0\Microsoft.AspNetCore.xml`: `WebApplication.CreateBuilder` entries describe preconfigured defaults.
- [Microsoft.Extensions.Hosting.xml](C:/Program%20Files/dotnet/packs/Microsoft.AspNetCore.App.Ref/8.0.29/ref/net8.0/Microsoft.Extensions.Hosting.xml:64), lines 64–80: `Host.CreateDefaultBuilder(string[])` documents application JSON, environment-specific JSON, Development user secrets, environment variables and command-line inputs, as well as Generic Host bootstrap inputs.

The standard default application-provider precedence to consider, highest to lowest, is command-line arguments → application environment variables → configured Development user secrets → environment-specific JSON → base JSON, followed by host fallback where applicable. **This is framework-default reasoning, not a captured runtime provider list.** The available Generic Host documentation is not a direct implementation trace of this API's `WebApplicationBuilder`; this report does not claim it independently proves every WebApplication bootstrap precedence detail.

Consequently:

- Appsettings, environment variables, configured user secrets and command-line arguments are possible sources. Their active presence and winning source are unverified.
- `DOTNET_ENVIRONMENT` and `ASPNETCORE_ENVIRONMENT` are relevant bootstrap variable names. No values were inspected. No conflict-resolution claim is used to select Development.
- A launch profile can supply process startup/environment configuration when the selected launcher applies it; file presence does not prove use. The actual launcher, profile and environment selection need operator confirmation.
- Content-root selection affects which JSON files are loaded. The actual working/content root and startup invocation are unverified.
- Installed reference documentation does not prove the running application's framework version or configuration state.

Reading a connection-string value, secret store or runtime environment to resolve the remaining ambiguity is prohibited. No such step was attempted.

## C. Target identity table

VERIFIED means inspected source establishes the stated fact; DOCUMENTED ONLY means design/historical documentation, without current runtime evidence; UNVERIFIED means effective target identity is not established.

| Field | Status | Finding |
|---|---|---|
| Environment | UNVERIFIED | Development is the requested inspection context, not a confirmed running API environment. |
| Host/transport category | UNVERIFIED | No authoritative Development host, local/remote/container classification or transport selected. Historical test transport is not application-target proof. |
| Port | UNVERIFIED | No Development port established. Do not adopt the historical test port or silently use 5432. |
| Database name | UNVERIFIED | No Development database selected. Do not equate the historical `cvflow_test` target with Development. |
| Schema | UNVERIFIED | DDL and EF use unqualified `jobs`; intended schema and application resolution/search_path require confirmation. |
| `jobs` relation | VERIFIED (logical); UNVERIFIED (physical) | Canonical/EF name is `jobs`. Exact deployed schema, relation identity and two-column compatibility are unknown. |
| Application login/effective role | UNVERIFIED | Npgsql uses the supplied configuration; database principal and any effective-role changes are not established. Recruiter JWT roles do not answer this question. |
| Inspection principal | UNVERIFIED | Must be explicitly approved; do not substitute the PostgreSQL superuser or a test role. |
| PostgreSQL version | DOCUMENTED ONLY | Architecture/DDL require 16+. Current Development server/version unverified. |
| TLS expectations | UNVERIFIED | Required TLS mode and certificate/hostname verification policy not established. No connection configuration read. |
| Existing client path | UNVERIFIED (inspection client) | API Npgsql mechanism verified from source. No existing approved metadata-query executable/client path or startup behavior confirmed. |
| WSL/service dependency | UNVERIFIED | Historical test use of WSL/relay is not proof of current Development dependency. No service or endpoint inspection performed. |

The previous test environment, ports, relay paths and role must not become defaults for this gate. They cannot establish the Development application target or its availability.

Physical prerequisites remain: confirmed intended `jobs` relation; UUID/non-null primary-key `id`; compatible UUID `created_by` and canonical nullable legacy behavior; reviewed defaults/generated behavior/triggers; and appropriate application-principal catalog privileges. Current omission of creator mapping is a source gap, not evidence that the physical column is absent. Catalog privilege results would not prove runtime authorization or successful persistence.

## D. Minimum operator confirmations

Provide non-secret facts only; do not paste a connection string or credential:

1. Intended API launch mechanism/profile, effective Development environment, content root, and authoritative configuration-provider **name** for `DefaultConnection`. Confirm conflicts/overrides are accounted for without disclosing values.
2. Development host/transport category, exact approved endpoint and port, database name and target schema; confirm this is the application target rather than a test fixture. Explain how the application's unqualified `jobs` resolves there.
3. Application database login and effective role, any startup role changes, plus separately approved inspection login/effective role. Authentication must use an existing private mechanism outside report/log output.
4. Expected PostgreSQL version, TLS/certificate policy, and whether the transport is already available without starting WSL, relays or services.
5. Existing approved client path, parameter-binding support, startup-script suppression, bounded connection/cancellation behavior and sanitized output handling.

No operator confirmation is inferred from earlier test reports. Missing or conflicting answers keep execution BLOCKED.

## E. Security boundaries and evidence

Only static source/document/file-name inspection and this report creation were performed. No connection-string value, credential, password verifier, token, secret-store content or environment-variable value was read or displayed.

No database connection/query, WSL, infrastructure/service startup, endpoint/network probe, application/client execution, build or test was performed. File inspection used the provided Windows shell tool; no application, infrastructure or verification child process was launched for discovery. No source, configuration, mapping, migration, credential or security-policy file was changed. This report is the sole new deliverable.

Fresh evidence is static only. Historical test results remain historical. No physical-schema or runtime acceptance PASS is asserted.

## F. Narrow future approval request — not executed

After all confirmations above are recorded, the proposed authorization is:

> Approve one metadata-only session to the explicitly confirmed Development endpoint/database/schema, using the named existing client and inspection principal, with the existing private authentication mechanism and approved TLS policy. Execute only the previously reviewed Schema Gate Q0–Q5 queries in `cvflow_creator_only_schema_gate_plan.md`, with the confirmed schema and application effective-role names as bound parameters. Require a read-only repeatable-read transaction, proposed 5-second connection/statement bounds, 1-second lock timeout, 30-second idle-in-transaction timeout, 60-second overall budget, stop-on-error, and ROLLBACK/disconnect cleanup. Do not change roles or read application rows.

Whitelist references in the [schema-gate plan](D:/CVFlow/docs/agent/cvflow_creator_only_schema_gate_plan.md:51): Q0 identity/session at line 55; Q1 relation at 71; Q2 two-column metadata at 90; Q3 default/generated function dependencies at 125; Q4 trigger structural metadata at 152; Q5 named principal/catalog privileges at 179. Session safeguards are at line 30; approval checklist at 243.

This request is conditional, not an executable authorization while names/client/TLS remain unresolved. Q0 inspection search_path does not establish the application's search_path. The selected client's startup SQL and binding implementation must be reviewed before execution. No default/trigger body execution, application-row reads, SET ROLE, alternate-endpoint retry, privilege elevation, provisioning, schema repair or infrastructure startup is covered.

Mismatch, missing/incompatible column, unexpected role/version, timeout, unavailable endpoint, ambiguous resolution or unreviewed trigger/policy behavior requires rollback/disconnect and a separate proposal. Successful metadata inspection would not authorize Phase 01B code, migrations, regression writes or deployment.

**STOP: Step 01 report complete. Effective Development target remains unverified; no Q0–Q5 execution or further implementation performed.**

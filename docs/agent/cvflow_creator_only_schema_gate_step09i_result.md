# Milestone 09I — project guard correction and compilation

Date: 2026-10-04. Workspace: `D:\CVFlow`. Authorization: the operator's Milestone 09I attachment `5e0544e2-923c-4694-a5f1-471e1f0e39b2/Pasted text.txt`.

**STEP 09I BUILD SUCCEEDED — RUNTIME UNVERIFIED.** Exactly one no-restore project build completed with exit **0**, **0 warnings**, **0 errors**. No restore, test, inspector runtime, application service or database operation was performed.

## 1. Original defect and localized correction

Step 09F failed at the original project line 32 with the guard's missing-assembly error despite the three declared cached DLLs existing. The condition batched against the whole `Reference` collection, which the SDK also populates with framework references. A missing HintPath on an SDK reference could therefore reject an otherwise valid build. Minimal 09F diagnostics did not identify the individual failing item; this report does not retroactively claim they did.

Only [CVFlow.SchemaInspector.csproj:31](D:/CVFlow/tools/CVFlow.SchemaInspector/CVFlow.SchemaInspector.csproj:31), target `RequireExistingAssemblies`, was changed. Before:

```xml
<Target Name="RequireExistingAssemblies" BeforeTargets="ResolveAssemblyReferences">
  <Error Condition="!Exists('%(Reference.HintPath)')" Text="Required existing inspector assembly is unavailable; stop. Do not restore or install a replacement." />
</Target>
```

After:

```xml
<Target Name="RequireExistingAssemblies" BeforeTargets="ResolveAssemblyReferences">
  <ItemGroup>
    <RequiredCachedAssembly Include="$(ExistingPackageRoot)/npgsql/8.0.3/lib/net8.0/Npgsql.dll" />
    <RequiredCachedAssembly Include="$(ExistingPackageRoot)/microsoft.extensions.logging.abstractions/8.0.0/lib/net8.0/Microsoft.Extensions.Logging.Abstractions.dll" />
    <RequiredCachedAssembly Include="$(ExistingPackageRoot)/microsoft.extensions.dependencyinjection.abstractions/8.0.0/lib/net8.0/Microsoft.Extensions.DependencyInjection.Abstractions.dll" />
  </ItemGroup>
  <Error Condition="!Exists('%(RequiredCachedAssembly.Identity)')" Text="Required existing inspector assembly is unavailable; stop. Do not restore or install a replacement." />
</Target>
```

The dedicated collection contains exactly the three fixed intended paths. Includes have no Exists filter: a missing file remains an item and fails the condition. The error text and target ordering are unchanged. SDK imports, framework, dependency versions, Reference declarations, Private flags and Windows/non-Windows root selection are unchanged. No PackageReference, dependency installation, suppression or guard removal.

Post-edit XML inspection confirmed three explicit References, three validation items and exact one-to-one equality between HintPath and validation Include strings; checked the condition, error text and target timing. This is static verification, not a negative runtime test. No DLL was deleted/renamed and no missing-file test/build was attempted. The deliberate path duplication is confined to the target; future dependency edits must update the matching validation path.

## 2. Fresh preflight evidence

Reviewed the current 09F/09G/readiness/handoff evidence, applicable master/implementation/verification rules and learnings, and current project, CatalogInspector and AuthenticationGate. No historical test count was treated as a fresh result.

| Precondition | Fresh finding |
|---|---|
| Existing assets | `obj/project.assets.json` present; net8.0, standalone inspector only; zero package libraries, project references, package sources, fallback folders and package-download entries. Microsoft.NETCore.App framework reference only. |
| Offline control | Existing `.offline-build/NuGet.Config` clears sources/fallback; generated NuGet props contain bookkeeping only, g.targets empty; restoreAuditProperties.enableAudit=false. No restore required or invoked. |
| SDK/packs | Installed SDK 8.0.423 remains the observed version directory. Fixed dotnet path, net8.0 reference pack/runtime and win-x64 apphost pack 8.0.29 exist. |
| Cached dependencies | Npgsql 8.0.3, Logging.Abstractions 8.0.0 and DependencyInjection.Abstractions 8.0.0 net8.0 DLLs exist at their declared ADMIN package-cache paths. |
| Import/override boundary | No applicable global.json, Directory.Build props/targets, Directory.Packages.props, response or csproj.user file in inspected project/ancestor locations. Directory.Build imports remain disabled. The same two standard SDK ImportAfter chains remain present. Narrow checks found no material process override among curated MSBuild SDK/extensions/custom imports, language targets, NuGet targets, build/restore dependency hooks, directory/asset paths and additional restore-source/fallback names. No full environment/configuration/secret dump. |
| C# integrity | All five C# file hashes match the preflight and previous 09F inventory; no new input C# file appeared. |
| Authentication | AuthenticationGate unconditionally throws AUTHENTICATION_MECHANISM_NOT_APPROVED before any connection construction/opening. Unchanged. |
| Cleanup | CatalogInspector retains disposal wrapper/terminalCleanupFailure, rejection of subsequent provider calls, exact Task ownership and 50-second work/60-second overall budgets. No C# edits. Compilation is now established, but disposal race behavior was not tested. |

The project hash changed from `42C438EBC30776F812BEDC91149D8ED2D35F785130F8A63714D789F1236ABBD3` to `E3D2358B94900F0BBBB7DE4A48C80B08305338EFFC4C2355001C5F86F31804DB`. The unchanged C# integrity hashes are:

| File | SHA-256 before = after |
|---|---|
| CatalogInspector.cs | F9732AC33E66F0D1818F365919521B8E4B10B18CE68C6EAB25E41BD045E0BAD1 |
| CatalogSql.cs | 675075940F82F2F7895F9766630FA9D37B79E06D79F8DB72C1C3DD48A5D1119F |
| AuthenticationGate.cs | AF664F914414B855F176EE010E1C38DE99AB4ECE97B84721619645993650E293 |
| Program.cs | D343644611D3D9908B0EB5EE9AAE6938B5FD8D65F9C384FE7C6D8CBAFA81BAF9 |
| TargetSettings.cs | 754872650B84211593467299D6A467906EFB8E67ED7339B1BDB6D25F916BE055 |

These are source integrity checks, not credential or password hashes.

## 3. Actual build command and diagnostics

Working directory `D:\CVFlow`. Temporary process-scoped settings, matching reviewed 09E/09F controls; no persistent environment/configuration changes:

```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false'
$env:MSBuildEnableWorkloadResolver='false'
$env:MSBuildSDKsPath='C:\Program Files\dotnet\sdk\8.0.423\Sdks'
$env:DOTNET_CLI_HOME='D:\CVFlow\tools\CVFlow.SchemaInspector\.offline-build\cli-home'
$inspectorProject='D:\CVFlow\tools\CVFlow.SchemaInspector\CVFlow.SchemaInspector.csproj'
$offlineProperties=@(
 '-p:NuGetAudit=false',
 '-p:EnableTargetingPackDownload=false',
 '-p:EnableRuntimePackDownload=false',
 '-p:EnableAppHostPackDownload=false',
 '-p:RestoreIgnoreFailedSources=false',
 '-p:RestoreAdditionalProjectSources=',
 '-p:RestoreAdditionalProjectFallbackFolders=',
 '-p:NuGetInteractive=false')
& 'C:\Program Files\dotnet\dotnet.exe' build $inspectorProject --no-restore --disable-build-servers --configuration Debug --verbosity minimal @offlineProperties
exit $LASTEXITCODE
```

Executed **once**, exit **0**. Tool observation: 7.382 seconds; build-reported elapsed 5.77 seconds. Actual complete minimal build output:

```text
  CVFlow.SchemaInspector -> D:\CVFlow\tools\CVFlow.SchemaInspector\bin\Debug\net8.0\CVFlow.SchemaInspector.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:05.77
```

Original guard failure disappeared. Fresh assembly/reference outputs and completed build establish compilation of the current project. References resolved sufficiently for this successful build. The three copied DLL hashes match their original cached files. Generated deps.json lists only inspector 1.0.0, Npgsql 8.0.3.0 and the two abstraction assemblies 8.0.0.0. No runtime loader probe or assembly loading was performed; complete runtime dependency behavior is unverified.

## 4. Artifact inventory and changed files

Assembly: `D:\CVFlow\tools\CVFlow.SchemaInspector\bin\Debug\net8.0\CVFlow.SchemaInspector.dll`, **84,480 bytes**, SHA-256 `699837596C26B71B20780B9077E04843E7A4E8715FDB98056D248087449A39B6`. It did not exist before this build. An apphost EXE was generated but **not executed**.

The following paths are relative to the fixed absolute root `D:\CVFlow\tools\CVFlow.SchemaInspector\`; all are ordinary project-scoped outputs.

New bin files (11):

```text
bin\Debug\net8.0\CVFlow.SchemaInspector.deps.json
bin\Debug\net8.0\CVFlow.SchemaInspector.dll
bin\Debug\net8.0\CVFlow.SchemaInspector.exe
bin\Debug\net8.0\CVFlow.SchemaInspector.pdb
bin\Debug\net8.0\CVFlow.SchemaInspector.runtimeconfig.json
bin\Debug\net8.0\Microsoft.Extensions.DependencyInjection.Abstractions.dll
bin\Debug\net8.0\Microsoft.Extensions.DependencyInjection.Abstractions.xml
bin\Debug\net8.0\Microsoft.Extensions.Logging.Abstractions.dll
bin\Debug\net8.0\Microsoft.Extensions.Logging.Abstractions.xml
bin\Debug\net8.0\Npgsql.dll
bin\Debug\net8.0\Npgsql.xml
```

New obj files (13):

```text
obj\Debug\net8.0\.NETCoreApp,Version=v8.0.AssemblyAttributes.cs
obj\Debug\net8.0\apphost.exe
obj\Debug\net8.0\CVFlow.S.EF7F0DA7.Up2Date
obj\Debug\net8.0\CVFlow.SchemaInspector.AssemblyInfo.cs
obj\Debug\net8.0\CVFlow.SchemaInspector.AssemblyInfoInputs.cache
obj\Debug\net8.0\CVFlow.SchemaInspector.csproj.AssemblyReference.cache
obj\Debug\net8.0\CVFlow.SchemaInspector.csproj.CoreCompileInputs.cache
obj\Debug\net8.0\CVFlow.SchemaInspector.dll
obj\Debug\net8.0\CVFlow.SchemaInspector.GeneratedMSBuildEditorConfig.editorconfig
obj\Debug\net8.0\CVFlow.SchemaInspector.genruntimeconfig.cache
obj\Debug\net8.0\CVFlow.SchemaInspector.pdb
obj\Debug\net8.0\ref\CVFlow.SchemaInspector.dll
obj\Debug\net8.0\refint\CVFlow.SchemaInspector.dll
```

Existing generated `obj\Debug\net8.0\CVFlow.SchemaInspector.csproj.FileListAbsolute.txt` changed from empty to the normal output manifest. Existing assets.cache and GlobalUsings.g.cs retained identical bytes; their timestamps may have been touched by the SDK. All five restore JSON/NuGet bookkeeping files retained identical hashes; assets SHA-256 remains `A753CDD2EE404CB25296A51F529AD84E812769009F92692B26F99A3903EBECF7`. Existing offline config/CLI sentinel hashes unchanged. No restore or package acquisition occurred.

Authored modifications: **only** `D:\CVFlow\tools\CVFlow.SchemaInspector\CVFlow.SchemaInspector.csproj`. New authored report: **only** `D:\CVFlow\docs\agent\cvflow_creator_only_schema_gate_step09i_result.md`. All C# and application/EF/test source, security configuration and historical evidence preserved. Generated files were retained; no deletion/cleanup.

## 5. Evidence boundaries and one recommended next milestone

| Boundary | Status |
|---|---|
| Project guard correction | Implemented, statically reviewed, valid-input build succeeded. Missing-DLL fail-closed behavior supported by target semantics; no negative test executed. |
| Current inspector compilation | **ESTABLISHED**: successful single build and new assembly. |
| Inspector runtime / cleanup concurrency | **UNVERIFIED / NOT EXECUTED**. |
| Authentication | Gate remains unconditionally closed; mechanism/credential correctness **UNVERIFIED**. |
| PostgreSQL / schema / persistence | **UNVERIFIED**; no connection, SQL or application-row access. |
| Creator-only endpoint authorization | **UNVERIFIED**; known unwired application coverage unchanged; Phase 01B not started. |
| No-network evidence | No network operation/probe requested, no restore/download diagnostic, prior assets unchanged. Reviewed settings constrain SDK paths; no traffic capture was performed, so independent zero-outbound-traffic proof is not claimed. |

**Exactly one recommended next milestone: establish current physical-schema evidence for the intended application database before Phase 01B.** Obtain operator-confirmed target/schema/inspection and application principals plus an approved existing authentication/client mechanism, then separately authorize the bounded Q0–Q5 catalog-only inspection or supply equivalent current operator evidence. Keep test-database observations distinct from Development. This is the remaining schema gate for mapping/persisting creator and implementing the minimal create→get authorization slice; another build audit is unnecessary.

This recommendation is not approval to execute the compiled inspector. Its closed gate must not be removed to try a passwordless connection. Any future authentication source change, credential handoff, database connection/metadata execution or infrastructure startup needs an exact separate authorization; no such action occurred here. Phase 01B and later guard implementation/build/tests remain separately scoped. No automatic schema repair, migration, backfill, test reset, provider activation or deployment.

AGENT LEARNINGS APPLIED: LEARN-001 — actual compilation evidence replaces the earlier build uncertainty without claiming runtime correctness; LEARN-006 — no historical or static evidence is treated as fresh test/security acceptance. No learning registry modification or unrelated change.

**STEP 09I BUILD SUCCEEDED — RUNTIME UNVERIFIED. STOP: one build, zero restores, zero tests, zero inspector/application runs, zero database/SQL, zero WSL, no secrets or service/security changes.**

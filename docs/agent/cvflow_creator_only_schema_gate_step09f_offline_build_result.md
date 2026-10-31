# Step 09F — controlled offline restore and build

Date: 2026-10-04. Workspace: `D:\CVFlow`. Governing authorization: autonomous milestone 09F–09H attachment `83ae546b-d744-420f-b5a7-f4e3ed842c85/Pasted text.txt`. Current Step 09D source was used. **STEP 09F BUILD FAILED.**

Exactly one restore completed with exit 0, its generated-assets checkpoint passed, and exactly one build failed with exit 1. No repair, source change or retry followed. This is a project-target failure before compilation, not a demonstrated C# error or proof that a declared dependency is absent.

## Preflight: fresh file and metadata evidence

Reviewed the applicable master prompt, implementation/verification rules, learnings, Step 09C/09D/09E reports and all six inspector source/project files. Historical reports supplied context; their results were not rerun.

| Check | Current evidence / limit |
|---|---|
| Project | `tools/CVFlow.SchemaInspector/CVFlow.SchemaInspector.csproj:1` explicitly imports the standard SDK; net8.0 executable; nullable and implicit usings enabled; NET analyzers disabled. No PackageReference, ProjectReference or PackageDownload. |
| SDK | `C:\Program Files\dotnet\sdk\8.0.423` and its MSBuild/Roslyn files present. Restore banner independently reported SDK 8.0.423. |
| Local packs | Reference, runtime and Windows apphost packs 8.0.29 present, matching inspected SDK bundled-version requirements. Presence alone does not establish runtime compatibility. |
| Explicit references | All three DLLs below existed before execution and still existed after failure. No assemblies were loaded for inspection. |
| Repository/ancestor overrides | No applicable global.json, Directory.Build.props/targets, Directory.Packages.props, response files or project user file found in the inspected project/ancestor context. Project disables Directory.Build imports before SDK.props. |
| SDK imports | Inspected standard SDK/common/CSharp/NuGet/framework-resolution chains. Two default SDK ImportAfter chains: Microsoft.NET.Build.Extensions and TestPlatform. Further Build.Extensions imports require .NETFramework or a non-SDK project; neither applies. VSTest targets were not attached to the reviewed Build/Restore invocation. No applicable custom executable hook found. |
| Invocation overrides | Narrow process-environment checks found no material override among the curated MSBuild SDK/extensions/user-path, custom before/after imports, Directory.Build paths, language targets, project-extension paths, BuildDependsOn/RestoreDependsOn, pre/post-build events, NuGet target/props paths, additional restore sources/fallback and SDK-resolver path names. Only names/presence were inspected; no full environment dump or credential-variable inspection. |
| Step 09D correction | `CatalogInspector.cs:350` wraps observed disposal; failed/uncertain disposal persists terminalCleanupFailure at 370; provider-start guard at 424 rejects later operations. Work and overall budgets remain 50/60 seconds. Source evidence only. |
| Closed authentication | `AuthenticationGate.cs:7` unconditionally throws; `CatalogInspector.cs:45` calls it before constructing/opening a connection. Q1-I remains disabled. |

Existing direct files:

- `C:\Users\ADMIN\.nuget\packages\npgsql\8.0.3\lib\net8.0\Npgsql.dll`
- `C:\Users\ADMIN\.nuget\packages\microsoft.extensions.logging.abstractions\8.0.0\lib\net8.0\Microsoft.Extensions.Logging.Abstractions.dll`
- `C:\Users\ADMIN\.nuget\packages\microsoft.extensions.dependencyinjection.abstractions\8.0.0\lib\net8.0\Microsoft.Extensions.DependencyInjection.Abstractions.dll`

## Actual invocation

Working directory was `D:\CVFlow`. Created only the approved `.offline-build\NuGet.Config` control file with the following contents:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
  </packageSources>
  <fallbackPackageFolders>
    <clear />
  </fallbackPackageFolders>
</configuration>
```

The following temporary process settings and arguments were supplied separately to each invocation. They were not persisted as user/machine environment configuration.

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
$offlineConfig='D:\CVFlow\tools\CVFlow.SchemaInspector\.offline-build\NuGet.Config'
$offlinePackages='D:\CVFlow\tools\CVFlow.SchemaInspector\.offline-build\packages'
$offlineProperties=@(
  '-p:NuGetAudit=false',
  '-p:EnableTargetingPackDownload=false',
  '-p:EnableRuntimePackDownload=false',
  '-p:EnableAppHostPackDownload=false',
  '-p:RestoreIgnoreFailedSources=false',
  '-p:RestoreAdditionalProjectSources=',
  '-p:RestoreAdditionalProjectFallbackFolders=',
  '-p:NuGetInteractive=false')
```

Restore, executed once:

```powershell
& 'C:\Program Files\dotnet\dotnet.exe' restore $inspectorProject --configfile $offlineConfig --packages $offlinePackages --disable-parallel --verbosity minimal @offlineProperties
```

Exit **0**; tool observation 2.867 seconds. Minimal restore diagnostic: `Restored D:\CVFlow\tools\CVFlow.SchemaInspector\CVFlow.SchemaInspector.csproj (in 150 ms).` First-use welcome text reported SDK 8.0.423; documentation links printed by the CLI are not evidence of network requests.

## Restore checkpoint

Fresh inspection of generated JSON/XML established:

| Item | Result |
|---|---|
| Assets file / target | Present; target `net8.0`. |
| Graph | Exactly one project: inspector. Zero package libraries, project references and package-download entries. |
| Sources | Zero package sources; fallback folders empty; only the approved config file listed. |
| Framework | Microsoft.NETCore.App only; installed SDK portable RID graph. Compatibility imports net461–net481 are SDK fallback-framework metadata, not downloaded dependencies or package feeds. |
| Audit/cache | Audit disabled; project.nuget.cache success=true, expectedPackageFiles=[], logs=[]. |
| Generated imports | NuGet g.props has ordinary restore/asset bookkeeping and SourceRoot; g.targets is an empty Project. No generated executable hook. |
| Package directory | Only the isolated package-folder path is registered; no package files acquired there. |

A preliminary metadata display counted an absent JSON property incorrectly using PowerShell null-array `.Count`. A corrected read-only inspection explicitly excluded nulls and used the actual `net8.0` key; the table records those corrected observations. Restore was not repeated, and build proceeded only after the corrected checkpoint.

Build, executed once after checkpoint:

```powershell
& 'C:\Program Files\dotnet\dotnet.exe' build $inspectorProject --no-restore --disable-build-servers --configuration Debug --verbosity minimal @offlineProperties
```

Exit **1**; tool observation 1.806 seconds; build reported elapsed 0.87 seconds. Actual diagnostic:

```text
CVFlow.SchemaInspector.csproj(32,5): error : Required existing inspector assembly is unavailable; stop. Do not restore or install a replacement.
Build FAILED.
0 Warning(s)
1 Error(s)
```

The same diagnostic was repeated by the build summary; it is one reported error, not two. No C# compiler diagnostic or successful reference-resolution result was emitted. No inspector assembly, PDB, apphost, deps or runtimeconfig output was generated. Compilation/API compatibility remains UNVERIFIED. See Step 09G for the localized correction proposal.

## Created files and integrity

Below are the ten actual control/generated files, all under `D:\CVFlow\tools\CVFlow.SchemaInspector\`:

1. `.offline-build\NuGet.Config` — authored control file.
2. `.offline-build\cli-home\.dotnet\8.0.423.dotnetFirstUseSentinel` — CLI metadata.
3. `obj\CVFlow.SchemaInspector.csproj.nuget.dgspec.json`
4. `obj\CVFlow.SchemaInspector.csproj.nuget.g.props`
5. `obj\CVFlow.SchemaInspector.csproj.nuget.g.targets`
6. `obj\project.assets.json`
7. `obj\project.nuget.cache`
8. `obj\Debug\net8.0\CVFlow.SchemaInspector.assets.cache`
9. `obj\Debug\net8.0\CVFlow.SchemaInspector.csproj.FileListAbsolute.txt` — empty on inspection.
10. `obj\Debug\net8.0\CVFlow.SchemaInspector.GlobalUsings.g.cs`

No existing inspector source/project was changed. SHA-256 before/after checks matched for all six files (source integrity hashes, not credential hashes):

| File | Identical before/after SHA-256 |
|---|---|
| CatalogInspector.cs | F9732AC33E66F0D1818F365919521B8E4B10B18CE68C6EAB25E41BD045E0BAD1 |
| CatalogSql.cs | 675075940F82F2F7895F9766630FA9D37B79E06D79F8DB72C1C3DD48A5D1119F |
| Program.cs | D343644611D3D9908B0EB5EE9AAE6938B5FD8D65F9C384FE7C6D8CBAFA81BAF9 |
| TargetSettings.cs | 754872650B84211593467299D6A467906EFB8E67ED7339B1BDB6D25F916BE055 |
| AuthenticationGate.cs | AF664F914414B855F176EE010E1C38DE99AB4ECE97B84721619645993650E293 |
| CVFlow.SchemaInspector.csproj | 42C438EBC30776F812BEDC91149D8ED2D35F785130F8A63714D789F1236ABBD3 |

## Boundary and verdict

One restore, one build, zero tests, zero inspector/application executions. No WSL, PostgreSQL/SQL, network probe, credential access, installation, service operation, migration or application-source change. No network/download requirement appeared in the diagnostics or generated graph. The approved settings constrain SDK/NuGet networking; no packet capture was performed, so independent proof of zero outbound traffic is not claimed. Generated artifacts were retained; no cleanup/deletion was attempted.

AGENT LEARNINGS APPLIED: LEARN-001 — actual build failure reported separately from source correctness; LEARN-006 — historical test results and runtime acceptance were not promoted to fresh evidence. NEW LEARNING CANDIDATE: the broad Reference.HintPath guard actually failed despite all three declared files existing; scope any future guard correction to intended cached references. No learning registry was modified.

**STEP 09F BUILD FAILED. Execution stopped; only independently authorized static analysis/reporting continued.**

# Step 09E — standalone inspector build readiness

**STEP 09E BUILD PATH IDENTIFIED — NOT EXECUTED**

Recommended path: preserve the current project, authorize one standard local-only SDK restore to generate its missing bookkeeping, then authorize a project-scoped `--no-restore` build. No application execution is involved. This identifies a feasible compilation **attempt**, not a guaranteed successful build. Master Prompt verification classification: **UNVERIFIED** for compilation/runtime.

## 1. Scope and current-source inventory

Read relevant hierarchy/scope/evidence rules in `ANTIGRAVITY_MASTER_PROMPT.md`, `IMPLEMENTATION_RULES.md` and `VERIFICATION_RULES.md`; the Step 09C/09D reports; and all six current files in `D:\CVFlow\tools\CVFlow.SchemaInspector\`:

`CatalogInspector.cs`, `CatalogSql.cs`, `Program.cs`, `TargetSettings.cs`, `AuthenticationGate.cs`, `CVFlow.SchemaInspector.csproj`.

Current inspector has 497 lines, including Step 09D's terminal-disposal latch at 370 and provider-start denial at 424–427. This review uses that source, not the earlier 472-line snapshot. Authentication remains unconditionally closed before connection construction; Q1-I remains false. Compilation does not execute those methods, native UID calls or SQL.

| Item | Fresh file/metadata evidence | Limit |
|---|---|---|
| dotnet host | `Get-Command dotnet` resolves to `C:\Program Files\dotnet\dotnet.exe`. | Host was not executed. |
| SDK | Only version directory found under the inspected installation: `C:\Program Files\dotnet\sdk\8.0.423`. MSBuild.dll and Roslyn/bincore/csc.dll exist. | No SDK version command, evaluation or binary load. |
| Project | Executable, `net8.0`, nullable and implicit usings enabled; NET analyzers disabled. | C# 12 follows the .NET 8 SDK default; no explicit LangVersion. |
| Framework pack | `C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref\8.0.29` exists; `ref\net8.0\System.Runtime.dll` exists. | Presence is not binary integrity/compiler validation. |
| Runtime/apphost | Shared Microsoft.NETCore.App 8.0.29 and `Microsoft.NETCore.App.Host.win-x64\8.0.29\runtimes\win-x64\native\apphost.exe` exist. | Native apphost would be generated, never launched. |
| SDK pack requirement | Installed `Microsoft.NETCoreSdk.BundledVersions.props`:43–57 specifies net8.0 targeting/apphost packs 8.0.29; SDK runtime identifier is win-x64. | Matches observed pack directories under default framework-dependent settings. |
| Explicit references | All three existing HintPath DLLs exist: Npgsql 8.0.3; Logging.Abstractions 8.0.0; DependencyInjection.Abstractions 8.0.0 beneath `C:\Users\ADMIN\.nuget\packages`. | Complete dependency loading/runtime resolution remains untested. |
| Package/project graph | No PackageReference, PackageDownload or ProjectReference in the project; only three direct Reference items. | SDK can create implicit pack-download items if required packs are missing. |
| Assets/output | Project directory contains only its six source/project files. No obj, project.assets.json, NuGet generated props/targets/dgspec/cache, bin or .csproj.user. | No deleted-file history was established. |
| Ancestor build configuration | No global.json, Directory.Build.props/targets, Directory.Packages.props or MSBuild/Directory.Build response files found at project, tools, workspace or D:\ ancestors. | Recheck before later execution if files change. |

Exact cached references:

- `C:\Users\ADMIN\.nuget\packages\npgsql\8.0.3\lib\net8.0\Npgsql.dll`
- `C:\Users\ADMIN\.nuget\packages\microsoft.extensions.logging.abstractions\8.0.0\lib\net8.0\Microsoft.Extensions.Logging.Abstractions.dll`
- `C:\Users\ADMIN\.nuget\packages\microsoft.extensions.dependencyinjection.abstractions\8.0.0\lib\net8.0\Microsoft.Extensions.DependencyInjection.Abstractions.dll`

The user NuGet.Config exists at `C:\Users\ADMIN\AppData\Roaming\NuGet\NuGet.Config`; **only existence was inspected, never contents**. No NuGet.Config was found at the inspected D:\/workspace/tools/project ancestors. A future explicit fresh configuration avoids relying on the unknown user configuration or its credentials.

## 2. Why an assets file is required

Installed SDK `Microsoft.NET.Sdk.props`:105–109 explicitly selects PackageReference-style restore **even with no PackageReference items**. `Microsoft.PackageDependencyResolution.targets`:23–24 selects `$(MSBuildProjectExtensionsPath)/project.assets.json`. Its `ResolvePackageAssets` target at 230–232 is enabled for a normal non-design-time build, and its task at 266–268 receives that assets path.

Direct assembly HintPaths replace package dependency acquisition; they do not remove normal SDK framework/asset bookkeeping. The historical reports describe source-only work with no restore/build, consistent with the observed absent obj. Absence is confirmed; a specific deletion or failed earlier restore is not inferred.

Ordinary unchanged-project `dotnet build --no-restore` is therefore **not a viable fresh compilation path before assets are generated**. Missing-assets failure is expected from the SDK source, not an observed NETSDK1004 diagnostic. Copying another project's assets, hand-writing assets, setting DesignTimeBuild or bypassing ResolvePackageAssets would not be the standard reviewed workflow.

A legitimate standard restore can generate the graph/SDK bookkeeping without downloading packages: the project has no package/project dependencies and the required framework/apphost packs are installed. The direct HintPaths remain direct files; restore need not install Npgsql. Missing/changed packs or an unexpected dependency must cause failure, not a download or online fallback.

## 3. Concrete import and side-effect findings

Installed SDK/common target files were inspected as text, including SDK props/targets, Microsoft.Common.props/CurrentVersion.targets, CSharp.targets, framework/package resolution, bundled pack versions, NuGet.targets, UseArtifactsOutputPath.props and both observed SDK ImportAfter chains.

| Import/hook | Confirmed source finding | Build significance |
|---|---|---|
| Project SDK props/targets | Explicit standard Microsoft.NET.Sdk imports; Directory.Build props/targets disabled before SDK.props. | Does not require replacing the project with custom build machinery. |
| Common props and targets | Support conditional custom paths, wildcard imports, generated project extensions and `.user` files. | Potential extension points are real; actual hostile hooks are **not** established. |
| Default extension locations | ADMIN's default local MSBuild extension directory, SDK Current/Imports, common-props ImportBefore/After and vCurrent Custom.Before/After props were absent; SDK MSBuild.rsp was absent. | Narrows default-path uncertainty; does not certify arbitrary future invocation overrides. |
| SDK `Microsoft.NET.Build.Extensions.targets` ImportAfter | Imports the installed Build.Extensions file. Its further imports require `.NETFramework`, or a non-SDK project with conflict resolution. Neither describes this net8.0 SDK project. | No applicable external script/database hook identified in this chain. |
| SDK TestPlatform ImportAfter | Imports installed Microsoft.TestPlatform.targets defining VSTest/test targets. No inspected attachment makes ordinary Build or Restore invoke VSTest. | Imported test targets are not proof that tests will execute. Never select test targets/commands. |
| SDK Run | Separate Exec target, not the proposed Build/Restore target. | Do not select Run, Test, Publish or Pack. |
| Project custom target | `RequireExistingAssemblies`, before ResolveAssemblyReferences, contains only Error/Exists. | No process/SQL/network action. It is not a normal Restore compilation target. |
| SDK-generated source | Standard assembly attributes/global usings/framework attributes; framework references may add built-in analyzers/source generators despite EnableNETAnalyzers=false. | Expected SDK/compiler work, not execution of inspector Main. No project-defined generator/package build assets were found. |
| SDK package/framework resolution | Missing packs can create PackageDownload items; NuGetAudit defaults true in installed NuGet.targets:71–72. | Explicit source clearing, audit disabling and pack-download denial are needed for a deliberately local-only restore proposal. |

A restore evaluates imports and executes standard restore targets, including framework-reference processing. It is not a plain file write, and can invoke arbitrary hooks **if introduced**. None was found in the concrete applicable project/default chains inspected. Known default SDK imports are sufficient to identify a bounded standard approach; proof against every hypothetical machine-level injection is not a prerequisite imposed by this report.

Precise missing static evidence: inherited non-secret MSBuild override paths for a future launch and the eventual evaluated imports/items have not been observed. Those should be checked narrowly in the approved execution context, without dumping environment values or secret-bearing configuration. A new override/custom import, unexpected PackageReference/PackageDownload/ProjectReference or response file requires stop and review. This is an execution precondition, not a claim that such an override currently exists.

## 4. Issue classification

| Issue | Classification | Consequence |
|---|---|---|
| Missing project.assets.json under default SDK build | **CONFIRMED BLOCKER** to a fresh no-restore-only compilation | One legitimate asset-generation restore is needed before build. |
| No approval for restore/build/artifact creation in Step 09E | **CONFIRMED BLOCKER** to execution now | Planning/report only. |
| Future effective SDK/import/override inputs, generated restore graph and local pack selection | **UNVERIFIED PRECONDITION** | Narrow approved checkpoint; not proof of unsafe machine behavior. |
| Bare restore with unknown ambient NuGet sources/audit | **UNVERIFIED PRECONDITION** for no-network behavior | Use explicit no-source config and deny audit/downloads; do not use ignore-failed-sources as an offline safeguard. |
| Missing-file guard on all Reference.HintPath items | **NON-BLOCKING LIMITATION** of readiness analysis; possible build failure | SDK adds framework References via ResolveTargetingPackAssets; their actual HintPath metadata is not established. Do not preemptively patch the guard. If it fails, capture diagnostic and stop for separate correction approval. |
| Step 09D compilation/API compatibility | **UNVERIFIED PRECONDITION** to claiming compilation success | Only a later build can establish it. |
| Authentication, cleanup, schema and Creator-only runtime behavior | **NON-BLOCKING LIMITATION** for compilation | Stay unverified; compilation does not authorize execution. |
| Host/EDR/OS side effects outside SDK/project graph | **NON-BLOCKING LIMITATION** | Do not demand universal absence-of-side-effects proof or claim it. |

## 5. One minimal viable approach — recommended

**Preserve all six project/source files; use standard SDK restore followed by no-restore build.** Only disposable build-control files/artifacts and temporary non-secret process settings would be created after separate approval. No package installation/update or application configuration change is required.

Required restore control file, proposed only:

`D:\CVFlow\tools\CVFlow.SchemaInspector\.offline-build\NuGet.Config`

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources><clear /></packageSources>
  <fallbackPackageFolders><clear /></fallbackPackageFolders>
</configuration>
```

No sources are necessary for this zero-PackageReference project. Use the exact file via --configfile, disable NuGet audit and pack downloads, disable interactivity and background CLI networking features, and fail on missing inputs. `--ignore-failed-sources` is deliberately not proposed: it can still attempt network access and disguise missing requirements.

Expected generated files: `.offline-build/NuGet.Config`, isolated CLI-home metadata/sentinels and possibly an empty packages directory; `obj/project.assets.json`, `obj/*.nuget.dgspec.json`, `obj/*.nuget.g.props`, `obj/*.nuget.g.targets`, `obj/project.nuget.cache`; then standard Debug/net8.0 compiler intermediates, apphost, inspector DLL/PDB/deps/runtimeconfig and copied existing reference DLLs under bin. These are proposed future SDK outputs; none exists from this task. Generated assets must be produced by restore, never fabricated/copied manually.

Network constraint: no configured package/fallback source, no audit, no pack download, no interactive credential provider request, and CLI telemetry/workload advertising suppressed in a disposable operator session. This constrains the normal proposed SDK/NuGet paths; **no traffic capture or runtime no-network proof occurred**. Unexpected source/dependency/download requirements must fail. No firewall, networking or system-policy change is part of the plan.

Verification criteria: restore exits 0 using the observed SDK and local packs; resulting graph contains no unexpected packages/projects/downloads or credential-bearing values; generated imports are ordinary reviewed SDK bookkeeping; then scoped build exits 0 with actual compiler diagnostics recorded. Inspect generated files narrowly/sanitize diagnostics; do not dump raw environment/configuration, binary logs or full diagnostic output. If the HintPath guard or compiler fails, stop without edits or retries using a workaround. Even a successful build leaves runtime/security conclusions unverified.

Why only one approach: converting to shorthand `<Project Sdk="Microsoft.NET.Sdk">` does not eliminate the assets requirement and could reopen Directory.Build imports unless isolation is preserved. Replacing references with PackageReferences expands restore resolution without helping this first compilation. Direct csc/custom targets or asset suppression add complexity and change the reviewed contract. No project simplification is necessary before trying the standard workflow; a separately reviewed targeted project correction is justified only by a concrete build failure.

## 6. Exact proposed commands — future approval only

Prerequisite: separately approve creation of the no-source config above and a disposable `.offline-build` directory. The commands below assume that exact reviewed file has been created. **No command in this section was executed.** Run in a dedicated operator PowerShell session and close it afterward so temporary process settings do not contaminate the operator's ordinary session.

```powershell
Set-Location -LiteralPath 'D:\CVFlow'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = 'true'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
$env:MSBuildEnableWorkloadResolver = 'false'
$env:MSBuildSDKsPath = 'C:\Program Files\dotnet\sdk\8.0.423\Sdks'
$env:DOTNET_CLI_HOME = 'D:\CVFlow\tools\CVFlow.SchemaInspector\.offline-build\cli-home'

$inspectorProject = 'D:\CVFlow\tools\CVFlow.SchemaInspector\CVFlow.SchemaInspector.csproj'
$offlineConfig = 'D:\CVFlow\tools\CVFlow.SchemaInspector\.offline-build\NuGet.Config'
$offlinePackages = 'D:\CVFlow\tools\CVFlow.SchemaInspector\.offline-build\packages'
$offlineProperties = @(
  '-p:NuGetAudit=false'
  '-p:EnableTargetingPackDownload=false'
  '-p:EnableRuntimePackDownload=false'
  '-p:EnableAppHostPackDownload=false'
  '-p:RestoreIgnoreFailedSources=false'
  '-p:RestoreAdditionalProjectSources='
  '-p:RestoreAdditionalProjectFallbackFolders='
  '-p:NuGetInteractive=false'
)

& 'C:\Program Files\dotnet\dotnet.exe' restore $inspectorProject `
  --configfile $offlineConfig --packages $offlinePackages `
  --disable-parallel --verbosity minimal @offlineProperties
if ($LASTEXITCODE -ne 0) { throw 'Offline restore failed; stop without repair.' }
```

Stop after restore for the approved generated-graph/import checkpoint. Only after it satisfies the same future approval scope, run this separate build command in that dedicated session:

```powershell
& 'C:\Program Files\dotnet\dotnet.exe' build $inspectorProject `
  --no-restore --disable-build-servers --configuration Debug `
  --verbosity minimal @offlineProperties
if ($LASTEXITCODE -ne 0) { throw 'Offline build failed; stop without source changes.' }
```

The settings are temporary invocation controls, not an approval to persist environment variables or change user/machine configuration. SDK-path pinning is specific to the observed installation; recheck that no new global.json/SDK selection overrides affect a future launch. Do not execute either command if the isolated-context/import checkpoint is unresolved. No solution build, test, run, publish or pack is proposed. Do not delete generated artifacts or alter the project automatically after a failure.

These commands intentionally propose the **new restore authorization** required to resolve Step 09C, rather than treating Step 09C's no-restore authorization as sufficient. They remain untested proposals.

## 7. Explicit approval boundary and scope confirmation

Minimum requested future scope: create the specified disposable non-secret control config/directories, set only the listed temporary process settings, perform one standalone local-only restore, review its bounded generated graph/import evidence, and then attempt one no-restore standalone build. Record real exit codes and sanitized diagnostics; stop on unexpected inputs/network requirements or failure. No automatic source/project/SDK repair. Artifact cleanup would need an explicitly scoped path-checked decision if desired.

Approval does not include executing the compiled inspector, tests, WSL/PostgreSQL/SQL, credentials/authentication changes, schema inspection, Q1-I, Step 10 or Phase 01B. Any project-guard correction requires a separate source authorization after actual evidence.

Only this new report was created: `D:\CVFlow\docs\agent\cvflow_creator_only_schema_gate_step09e_build_readiness.md`. No existing source/project/configuration/report was modified. Read-only local file/path metadata tools were used; **dotnet, MSBuild, NuGet, compilers, assemblies, project targets, tests, WSL, database clients and network/socket probes were not executed**. No credential or secret-bearing configuration contents, authentication environment values or application data were accessed. No assets/config/directories were created for the proposed workflow.

AGENT LEARNINGS APPLIED: LEARN-001 — distinguish an identified path from successful compilation; LEARN-006 — no runtime/test acceptance from source inventory. No learning registry modification or new speculative learning.

**STOP. STEP 09E BUILD PATH IDENTIFIED — NOT EXECUTED.**

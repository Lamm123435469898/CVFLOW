# Step 09G — compilation evidence review

Date: 2026-10-04. **COMPILATION NOT ESTABLISHED — PROJECT REFERENCE GUARD FAILED.** Fresh read-only review of current source, generated assets and the sole Step 09F build result. No further executable invocation or assembly loading.

## Actual failure and classification

The build exited 1 at [CVFlow.SchemaInspector.csproj:32](D:/CVFlow/tools/CVFlow.SchemaInspector/CVFlow.SchemaInspector.csproj:32):

```xml
<Target Name="RequireExistingAssemblies" BeforeTargets="ResolveAssemblyReferences">
  <Error Condition="!Exists('%(Reference.HintPath)')"
         Text="Required existing inspector assembly is unavailable; stop. Do not restore or install a replacement." />
</Target>
```

**Classification: dependency/reference validation issue in the project target.** A completed restore and compatible local asset graph exist. The actual diagnostic is not a C# compiler error, NETSDK assets error, missing SDK error or observed external import failure. All three explicitly declared HintPath DLLs remain present. Their absence is therefore not supported as the explanation.

The guard applies to the entire `Reference` item collection rather than the three cached dependencies. Installed SDK `Microsoft.NET.Sdk.FrameworkReferenceResolution.targets:14` makes targeting-pack resolution part of reference resolution; at approximately 412 it adds targeting-pack references to `Reference`. A framework reference without HintPath can make this broad condition fail. That is the strongest source-backed explanation, **not identification of the actual failing item**: minimal diagnostics do not name the item or show its evaluated metadata. No additional evaluation/diagnostic build was authorized or performed.

## Evidence status

| Question | Evidence / result |
|---|---|
| Compiler errors/warnings | Build summary: 1 MSBuild guard error, 0 warnings. No C# diagnostic. Zero warnings is not evidence of warning-free compilation. |
| Assembly | No new bin/net8.0 DLL/PDB/apphost/deps/runtimeconfig generated. Expected eventual Debug path is `D:\CVFlow\tools\CVFlow.SchemaInspector\bin\Debug\net8.0\CVFlow.SchemaInspector.dll`; currently no successful output. |
| Direct references | Three files present. Successful ResolveAssemblyReferences and full dependency/API compatibility not established. |
| Source participation | Five C# sources remain in the standard implicit Compile scope and GlobalUsings.g.cs was generated. The build failed before successful compilation; actual compiler participation/completion is not established by this inventory. |
| Generated graph | net8.0; one project; zero package/project dependencies/downloads; zero package/fallback sources; Microsoft.NETCore.App framework reference only. Matches the reviewed project. |
| Current cleanup correction | Source review confirms the terminal-disposal state remains; no compiled or runtime acceptance. |
| Security boundaries | AuthenticationGate unchanged and closed. Database/schema, authentication, cleanup races and Creator-only runtime behavior UNVERIFIED. |

## Smallest proposed correction — not implemented

Separately authorize a localized edit to **only** `D:\CVFlow\tools\CVFlow.SchemaInspector\CVFlow.SchemaInspector.csproj`: scope RequireExistingAssemblies to the three intentionally declared cached assembly paths, using a dedicated validation item collection or an equivalent explicit three-path check. Preserve the existing fail-closed error when any intended cached dependency is unavailable. Let standard SDK reference resolution handle framework references; do not disable the target, suppress errors globally, remove dependencies or install substitutes.

An explicit three-path guard is the smallest option for this fixed project; a shared dedicated item list is also reasonable if it avoids duplicated paths. The chosen patch should be reviewed to ensure it checks all three paths after the same ExistingPackageRoot selection and does not silently skip missing intended dependencies. This report does not supply or apply a patch.

Then, under a separate bounded approval, recheck assets/control inputs and execute **one** standalone no-restore build using the already generated assets and Step 09F offline settings. A restore is not currently needed: assets exist and the proposed edit would change only validation, not dependencies. Unexpected input/graph changes require stop. New compiler errors must be reported without automatic repair. No test, inspector runtime, credential mechanism or database operation belongs to that approval.

No existing file was edited in 09G; only this report was created. LEARN-001 and LEARN-006 applied: build-target failure, compiler status and runtime status remain separate. **NOT COMPILED / NOT EXECUTED / RUNTIME UNVERIFIED / DATABASE UNVERIFIED / ENDPOINT AUTHORIZATION UNVERIFIED.**

# T174 declared native tool-runtime closure

The fixed patch retains the complete declared tool/framework closure before build and verifies actual
native host selection during the build. Existing raw Core path, six complete native Csc argument/output
maps, actual task loader paths and fail-closed Csc TaskRun checks remain mandatory.

The installed SDK source is
`D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet/sdk/10.0.401`.
Its MSBuild and Csc runtimeconfigs both declare `Microsoft.NETCore.App 10.0.12`; Csc keeps its shipped
`rollForward=Major`. The actual round13 Csc TaskRun log at line 108266 loads TraceSource from this
installation's `shared/Microsoft.NETCore.App/10.0.12`. These are historical selection evidence and
installed declarations. Fresh native host selection is still unproved.

The boundary includes all runtime/native/resources/runtimeTargets entries in these shipped manifests,
their deps/runtimeconfig files, adjacent existing PDBs, native dotnet/MSBuild/Csc apphosts and the actual
selected hostfxr. Inherited SDK imports, compile references, package analyzers and capture runtime
remain covered by the existing source identity generation and PE/PDB/runtime proof.

| Manifest | Declared assets in installed bytes |
| --- | ---: |
| selected Microsoft.NETCore.App.deps.json | 186: 172 managed and 14 native |
| SDK dotnet.deps.json | 86 |
| SDK MSBuild.deps.json | 593 |
| Roslyn Microsoft.Build.Tasks.CodeAnalysis.deps.json | 14 |
| Roslyn/bincore csc.deps.json | 43 |

SDK manifests retain both their declared RID paths and existing flattened deployment paths where
both exist; locale metadata maps shipped resource paths. Every declared asset must have an existing
deployment file within its tool directory. The mapping records both candidates without calling them
executed; actual native task load paths must belong to the retained set. Missing declarations or
observed unretained loads fail. The complete installed-manifest analysis covers 821 physical files,
214,456,189 original bytes, including manifests/configs/native hosts. No SDK bytes were copied here.

On a separately granted source-proof slot, preparation performs three read-only native launches:
the existing SDK property-query argv, the same query through its shipped MSBuild.exe, and Csc.exe
`/help`. Native `DOTNET_HOST_TRACE` records each actual chosen framework, hostfxr and CoreCLR path.
The tracing messages are present in the installed native binaries. Preparation requires matching
selections, enumerates their complete declared closure, saves original bytes/hashes, then collects
PE/file/product versions before build. Trace settings affect diagnostics; framework resolution,
SDK/packages, compiler arguments, shared compilation and numerical behavior are unchanged.

The real native build uses a new trace file, requires the same actual chosen framework/hostfxr/CoreCLR
and six native Csc apphost starts, and retains the existing full ordered argument/output maps. All
observed Csc task loads must map to original retained bytes. Both original and saved hashes are checked
after build, and the entire before/after version records must match. Native PE `HasMetadata=false`
records a null assembly version while preserving actual file/product version, size and SHA.

`investigation/round14-preparation/checks.json` is read-only analysis, not successful source proof.
Its SHA is `559191f918436ef48457a82b52d2eb7142d283954ddb4282698209421a8bdb2f`.
It checks all installed declarations and PE/file identities, covers both round13 observed Csc loads,
and reproduces six full argument maps. Nine actual negative assertions reject omitted TraceSource,
omitted native CoreCLR, omitted task resource, missing declared native asset, missing native selection,
wrong native CoreCLR path and changed native output. Native-trace parser fixtures are explicitly
synthetic; no dotnet, compiler, build, proof or capture was launched by these checks.

Its exact evidence paths are `declared-closures.json`, `installed-inventory.json`,
`installed-versions.json` and `installed-versions.log` under the same preparation directory.
The PowerShell version collector ran read-only with exit 0 across all 821 files; coreclr.dll has
HasMetadata=false, AssemblyVersion=null and SHA
`128aee8c62a673d64739e585e3876b61133571cec83a46240a62581d5465639b`.

No additional write domain is required. All patch files and durable preparation evidence are under
`docs/requests/T174/`. Round11 and failed round12/13 bytes remain preserved. Independent fixed-patch
review and an explicit AO grant precede a fresh `generated/round14` and `investigation/round14` proof.
That generation must deliver native host traces, complete retained tool/framework bytes and before/
after versions, six real args/TSV mappings, fixed closure/plan/identity, PE/PDB/runtime proof and prior
preservation. Formal nine-case capture/seal remains separately gated after fresh source review.

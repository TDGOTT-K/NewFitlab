"""Read-only installed-manifest/old-log checks; never launch dotnet or copy SDK asset bytes."""
import ast
import copy
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
import compiler_runtime as runtime
import compiler_tools as tools


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
OUTPUT = HERE / "investigation/round14-preparation"


def read(path):
    return json.loads(Path(path).read_bytes())


def digest(path):
    data = Path(path).read_bytes()
    return {"bytes": len(data), "sha256": hashlib.sha256(data).hexdigest()}


def save(path, value):
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def rejected(action):
    try:
        action()
    except AssertionError as error:
        return str(error)
    raise AssertionError("Negative provenance check did not reject")


def main():
    OUTPUT.mkdir(parents=True, exist_ok=False)
    before = read(HERE / "generated/round13/compiler-tools-before.json")
    host = Path(before["evaluations"][0]["properties"]["MSBuildBinPath"]).resolve()
    dotnet_root = host.parents[1]
    log_path = HERE / "generated/round13/build.log"
    log = log_path.read_text(encoding="utf-8")
    observed = {Path(p).resolve() for line in log.splitlines()
                if "TaskRun (Microsoft.CodeAnalysis.BuildTasks.Csc)" in line
                for p in re.findall(r"[A-Za-z]:[^\r\n]*?\.dll", line)}
    framework = next(p.parent for p in observed if p.name == "System.Diagnostics.TraceSource.dll")
    assert framework.parent == dotnet_root / "shared/Microsoft.NETCore.App"
    paths, framework_closure = runtime.framework_members(framework, read)
    closures = [framework_closure]
    for entry in (host / "dotnet.dll", host / "MSBuild.dll",
                  host / "Roslyn/Microsoft.Build.Tasks.CodeAnalysis.dll", host / "Roslyn/bincore/csc.dll"):
        members, closure = runtime.declared(entry, read)
        paths.update(members)
        closures.append(closure)
    # hostfxr here is a static candidate, never an assertion of this run's native selection.
    fxr = dotnet_root / "host/fxr/10.0.12/hostfxr.dll"
    paths.update((dotnet_root / "dotnet.exe", host / "MSBuild.exe", host / "Roslyn/bincore/csc.exe", fxr))
    inventory = [{"actual_path": str(p), **digest(p)} for p in sorted(paths)]
    retained = set(map(str, paths))
    runtime.require_retained(closures, retained)
    tools.task_runtime_loads(log, retained)
    negatives = {}
    for name in ("System.Diagnostics.TraceSource.dll", "coreclr.dll",
                 "zh-Hans/Microsoft.Build.Utilities.Core.resources.dll"):
        path = framework / name if "/" not in name else host / name
        negatives["omitted-" + name] = rejected(lambda: runtime.require_retained(closures, retained - {str(path)}))
        if path in observed:
            negatives["observed-" + name] = rejected(lambda: tools.task_runtime_loads(log, retained - {str(path)}))
    manifest = framework / "Microsoft.NETCore.App.deps.json"
    mutation = copy.deepcopy(read(manifest))
    library = next(data for libraries in mutation["targets"].values() for data in libraries.values()
                   if "native" in data)
    library["native"]["T174-missing-native.dll"] = {}
    negatives["missing-declared-native"] = rejected(lambda: runtime.framework_members(framework,
        lambda path: mutation if path == manifest else read(path)))
    synthetic = (f"Chose FX version [{framework}]\nResolved fxr [{fxr}]...\n"
                 + f"CoreCLR path = '{framework / 'coreclr.dll'}', CoreCLR dir = '{framework}'")
    runtime.selection(synthetic, dotnet_root)
    negatives["missing-native-selection-record"] = rejected(lambda: runtime.selection(
        synthetic.replace("Resolved fxr", "Candidate fxr"), dotnet_root))
    negatives["wrong-native-coreclr-path"] = rejected(lambda: runtime.selection(
        synthetic.replace("coreclr.dll", "System.Diagnostics.TraceSource.dll"), dotnet_root))
    projects = ["docs/requests/T174/Capture.csproj"] + ["src/NEngine." + name + "/NEngine." + name + ".csproj"
        for name in ("Admission", "Kernel", "Dogma", "Rules.Eve", "Analyzers")]
    invocations = [line for line in log.splitlines() if re.search(r"csc\.(dll|exe)\b", line, re.I) and "/out:" in line]
    calls = tools.native_calls(HERE / "generated/round13", projects, invocations)
    wrong = list(invocations)
    wrong[0] = wrong[0].replace("/out:", "/out:wrong-", 1)
    negatives["changed-native-output"] = rejected(lambda: tools.native_calls(
        HERE / "generated/round13", projects, wrong))
    for name in ("compiler_runtime.py", "compiler_tools.py", "build_identity.py", "runtime_closure_check.py"):
        text = (HERE / name).read_text(encoding="utf-8")
        ast.parse(text)
        assert len(text.splitlines()) <= 400 and max(map(len, text.splitlines())) <= 120
    save(OUTPUT / "installed-inventory.json", {"analysis_only": True, "bytes_retained": False, "files": inventory})
    argv = [shutil.which("pwsh"), "-NoProfile", "-File", str(HERE / "compiler_tool_versions.ps1"),
            "-Inventory", str(OUTPUT / "installed-inventory.json")]
    result = subprocess.run(argv, cwd=ROOT, capture_output=True, text=True, encoding="utf-8", timeout=60)
    (OUTPUT / "installed-versions.log").write_text(result.stdout + result.stderr, encoding="utf-8")
    assert result.returncode == 0, "Read-only installed PE/file version check failed"
    versions = json.loads(result.stdout)
    assert {v["Path"] for v in versions} == retained
    coreclr = next(v for v in versions if v["Path"] == str(framework / "coreclr.dll"))
    assert coreclr["HasMetadata"] is False and coreclr["AssemblyVersion"] is None
    save(OUTPUT / "installed-versions.json", versions)
    save(OUTPUT / "declared-closures.json", closures)
    evidence = {"analysis_only": True, "dotnet_executed": False, "build_executed": False,
        "bytes_retained": False, "acceptance_evidence": False, "fresh_native_selection_proved": False,
        "historical_observed_framework": str(framework), "historical_build_log": digest(log_path),
        "framework_configs": {str(p): read(p) for p in (host / "MSBuild.runtimeconfig.json",
                                                      host / "Roslyn/bincore/csc.runtimeconfig.json")},
        "complete_declared_assets": [{"deps": c["deps"], "assets": len(c["assets"]),
                                     "manifest_identity": digest(c["deps"])} for c in closures],
        "physical_files": len(paths), "original_bytes": sum(p.stat().st_size for p in paths),
        "observed_csc_loads_covered": sorted(map(str, observed)), "complete_native_argument_maps": len(calls),
        "synthetic_native_trace_parser_checks": True, "negative_checks": negatives,
        "versions_argv": argv, "versions_exit_code": result.returncode,
        "native_coreclr_metadata": coreclr,
        "artifacts": {name: digest(OUTPUT / name) for name in ("installed-inventory.json",
                      "installed-versions.json", "declared-closures.json")}}
    save(OUTPUT / "checks.json", evidence)
    print(json.dumps({"analysis_only": True, "physical_files": len(paths), "negative_checks": len(negatives),
                      "check_identity": digest(OUTPUT / "checks.json")}, indent=2))


if __name__ == "__main__":
    main()

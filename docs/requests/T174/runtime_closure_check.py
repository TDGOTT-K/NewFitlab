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
import compiler_tasks as tasks


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
OUTPUT = HERE / "investigation/round14-task-preparation2"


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
                if "TaskRun" in line for p in re.findall(tasks.ROOTED_DLL, line)}
    framework = next(p.parent for p in observed if p.name == "System.Diagnostics.TraceSource.dll")
    assert framework.parent == dotnet_root / "shared/Microsoft.NETCore.App"
    paths, framework_closure = runtime.framework_members(framework, read)
    closures = [framework_closure]
    for entry in (host / "dotnet.dll", host / "MSBuild.dll",
                  host / "Roslyn/Microsoft.Build.Tasks.CodeAnalysis.dll", host / "Roslyn/bincore/csc.dll"):
        members, closure = runtime.declared(entry, read)
        paths.update(members)
        closures.append(closure)
    properties = {}
    for name, value in re.findall(r"^([A-Za-z_][A-Za-z_0-9]*) = ([^\r\n]*)$", log, re.M):
        properties.setdefault(name, value)
    defaults = [row for name in ("Microsoft.Common.tasks", "Microsoft.Common.overridetasks")
                for row in tasks.declarations((host / name).read_text(encoding="utf-8-sig"))]
    task_rows = []
    for index in range(6):
        text = (HERE / ("generated/round11/preprocess-" + str(index) + ".xml")).read_text(encoding="utf-8-sig")
        task_rows.extend(tasks.resolve(tasks.declarations(text) + defaults, properties, host))
    entries = {Path(row["actual_path"]) for row in task_rows if "actual_path" in row}
    names = {row["declaration"]["AssemblyName"] for row in task_rows
             if "actual_path" in row and "AssemblyName" in row["declaration"]}
    task_paths, task_closures = tasks.members(entries, host, paths, read)
    paths.update(task_paths)
    closures.extend(task_closures)
    # hostfxr here is a static candidate, never an assertion of this run's native selection.
    fxr = dotnet_root / "host/fxr/10.0.12/hostfxr.dll"
    paths.update((dotnet_root / "dotnet.exe", host / "MSBuild.exe", host / "Roslyn/bincore/csc.exe", fxr))
    inventory = [{"actual_path": str(p), **digest(p)} for p in sorted(paths)]
    retained = set(map(str, paths))
    runtime.require_retained(closures, retained)
    tools.task_runtime_loads(log, retained)
    all_tasks = tasks.observed(log, retained, names)
    assert len(observed) == 19 and len(all_tasks["actual_task_runtime_loads"]) == 18
    assert all(not p.startswith("D: ") for p in retained)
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
    for name in ("Microsoft.SourceLink.Common.dll", "zh-Hans/Microsoft.SourceLink.Common.resources.dll"):
        path = host / "Sdks/Microsoft.SourceLink.Common/tools/net" / name
        negatives["observed-" + name] = rejected(lambda: tasks.observed(log, retained - {str(path)}, names))
    unknown = str(host / "T174-unretained.dll")
    negatives["unknown-task-load"] = rejected(lambda: tasks.observed(
        log + "\nTaskRun Location: " + unknown, retained, names))
    negatives["unknown-task-loader"] = rejected(lambda: tasks.observed(log
        + '\nUsing "T174Unknown" task from assembly "' + unknown + '".', retained, names))
    assert re.findall(tasks.ROOTED_DLL, "MVID: value, AssemblyLoadContext: MSBuild plugin " + unknown) == [unknown]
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
    for name in ("compiler_runtime.py", "compiler_tools.py", "compiler_tasks.py",
                 "build_identity.py", "runtime_closure_check.py"):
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
    save(OUTPUT / "historical-task-declarations.json", task_rows)
    save(OUTPUT / "all-task-loads.json", all_tasks)
    evidence = {"analysis_only": True, "dotnet_executed": False, "build_executed": False,
        "bytes_retained": False, "acceptance_evidence": False, "fresh_native_selection_proved": False,
        "historical_observed_framework": str(framework), "historical_build_log": digest(log_path),
        "framework_configs": {str(p): read(p) for p in (host / "MSBuild.runtimeconfig.json",
                                                      host / "Roslyn/bincore/csc.runtimeconfig.json")},
        "complete_declared_assets": [{"deps": c["deps"], "assets": len(c["assets"]),
            "manifest_identity": digest(c["deps"]) if c["deps"] else None} for c in closures],
        "physical_files": len(paths), "original_bytes": sum(p.stat().st_size for p in paths),
        "all_observed_task_paths_covered": sorted(map(str, observed)), "complete_native_argument_maps": len(calls),
        "historical_task_entries": len(entries), "fresh_task_declarations_proved": False,
        "rooted_parser_rejects_mvid_suffix": True,
        "synthetic_native_trace_parser_checks": True, "negative_checks": negatives,
        "versions_argv": argv, "versions_exit_code": result.returncode,
        "native_coreclr_metadata": coreclr,
        "artifacts": {name: digest(OUTPUT / name) for name in ("installed-inventory.json",
            "installed-versions.json", "declared-closures.json", "historical-task-declarations.json",
            "all-task-loads.json")}}
    save(OUTPUT / "checks.json", evidence)
    print(json.dumps({"analysis_only": True, "physical_files": len(paths), "negative_checks": len(negatives),
                      "check_identity": digest(OUTPUT / "checks.json")}, indent=2))


if __name__ == "__main__":
    main()

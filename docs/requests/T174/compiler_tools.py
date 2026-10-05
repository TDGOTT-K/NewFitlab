"""Bind a new build's actual SDK compiler/task calls to retained vendor tool bytes."""
import json
import ctypes
import os
from pathlib import Path
import re
import shutil
import subprocess
import compiler_runtime
import compiler_tasks


def native_environment():
    # Diagnostic MSBuild logs dump inherited properties; agent credentials are not build inputs.
    return {key: value for key, value in os.environ.items()
            if not key.upper().startswith(("AO_", "CODEX_", "OPENAI_", "ANTHROPIC_"))
            and not any(part in key.upper() for part in ("TOKEN", "SECRET", "PASSWORD", "API_KEY"))}


def prepare(sdk, generated, projects, command, read, save, digest, retain):
    """Candidate inputs only. Native diagnostic binding below establishes actual execution."""
    evaluations = []
    paths = {sdk.resolve()}
    candidates = set()
    tasks = set()
    compilers = set()
    hosts = set()
    for project in projects:
        argv, output = command(sdk, project, "-getProperty:RoslynTargetsPath,CscToolPath,CscToolExe,"
                               "MSBuildBinPath,UseSharedCompilation")
        properties = json.loads(output[output.index("{"):])["Properties"]
        assert properties["UseSharedCompilation"].lower() == "false"
        task = Path(properties["RoslynTargetsPath"]) / "Microsoft.Build.Tasks.CodeAnalysis.dll"
        tool_directory = Path(properties["CscToolPath"] or str(task.parent / "bincore"))
        # A new overridden tool is a build-contract change, not an implicit SDK identity extension.
        assert not properties["CscToolExe"], "Custom CscToolExe requires separate source review"
        assert tool_directory.resolve() == (task.parent / "bincore").resolve()
        compiler = tool_directory / "csc.dll"
        compilers.add(compiler.resolve())
        candidates.add(str(compiler.resolve()))
        tasks.add(str(task.resolve()))
        apphost = tool_directory / "csc.exe"
        if apphost.is_file():
            paths.add(apphost)
            candidates.add(str(apphost.resolve()))
        host = Path(properties["MSBuildBinPath"])
        hosts.add(host.resolve())
        paths.update(host / name for name in ("Microsoft.Common.tasks", "Microsoft.Common.overridetasks",
                     "Microsoft.Build.Framework.dll", "Microsoft.Build.Utilities.Core.dll",
                     "Microsoft.Build.Tasks.Core.dll"))
        evaluations.append({"project": project, "argv": argv, "properties": properties})
    assert len(hosts) == 1, "Distinct MSBuild hosts require separate source review"
    runtime_paths, runtime = compiler_runtime.prepare(sdk, next(iter(hosts)), compilers,
        {Path(path) for path in tasks}, evaluations[0]["argv"], generated, native_environment(), read, save)
    paths.update(runtime_paths)
    task_paths, task_proof = compiler_tasks.prepare(sdk, next(iter(hosts)), projects, generated,
                                                  command, read, runtime_paths, save)
    paths.update(task_paths)
    runtime["declared_closures"].extend(task_proof["declared_task_closures"])
    originals = [retain(path) for path in sorted(paths)]
    evidence = {"evaluations": evaluations, "files": originals, **runtime, "task_declarations": task_proof,
                "compiler_candidates": sorted(candidates), "task_candidates": sorted(tasks)}
    compiler_runtime.require_retained(evidence["declared_closures"], {r["actual_path"] for r in originals})
    save(generated / "compiler-tools-before.json", evidence)
    argv, before_versions = versions(generated, "before", save)
    return {**evidence, "before_version_argv": argv, "before_versions": before_versions}


def versions(generated, phase, save):
    root = generated.parents[4]
    inventory = generated / "compiler-tools-before.json"
    argv = [shutil.which("pwsh"), "-NoProfile", "-File",
            str(root / "docs/requests/T174/compiler_tool_versions.ps1"), "-Inventory", str(inventory)]
    assert argv[0], "Existing PowerShell is required for tool PE/file version evidence"
    result = subprocess.run(argv, cwd=root, capture_output=True, text=True, encoding="utf-8")
    (generated / ("compiler-tool-versions-" + phase + ".log")).write_text(
        result.stdout + result.stderr, encoding="utf-8")
    save(generated / ("compiler-tool-versions-" + phase + "-run.json"), {"argv": argv,
        "exit_code": result.returncode, "acceptance_evidence": False})
    assert result.returncode == 0, "Tool version collection failed: " + phase
    value = json.loads(result.stdout)
    save(generated / ("compiler-tool-versions-" + phase + ".json"), value)
    return argv, value


def windows_arguments(command):
    """Use Windows parsing, preserving argument boundaries and values across logger quoting."""
    parser = ctypes.windll.shell32.CommandLineToArgvW
    parser.argtypes = [ctypes.c_wchar_p, ctypes.POINTER(ctypes.c_int)]
    parser.restype = ctypes.POINTER(ctypes.c_wchar_p)
    count = ctypes.c_int()
    result = parser(command, ctypes.byref(count))
    assert result, "Native command line parsing failed"
    try:
        return [result[index] for index in range(count.value)]
    finally:
        free = ctypes.windll.kernel32.LocalFree
        free.argtypes = [ctypes.c_void_p]
        free.restype = ctypes.c_void_p
        free(ctypes.cast(result, ctypes.c_void_p))


def native_calls(generated, projects, invocations):
    used = []
    for project in projects:
        lines = (generated / (Path(project).stem + ".args.txt")).read_text(encoding="utf-8-sig").splitlines()
        expected = []
        for line in lines:
            parsed = windows_arguments("tool " + line)[1:]
            assert len(parsed) == 1, "Csc argument output has ambiguous argument boundaries"
            expected.extend(parsed)
        outputs = [arg[5:] for arg in expected if arg.startswith("/out:")]
        assert len(outputs) == 1
        matches = []
        for line in invocations:
            command = re.sub(r"\s+\([^()]*:\s*\d+\)\s*$", "", line.strip())
            parsed = windows_arguments(command)
            if parsed[1:] == expected:
                matches.append({"project": project, "compiler": str(Path(parsed[0]).resolve()),
                    "output": str((Path(project).parent / outputs[0]).resolve()), "native_command": line.strip()})
        assert len(matches) == 1, "Expected one exact native Csc argument match per project"
        used.extend(matches)
    assert len({call["output"] for call in used}) == len(projects), "Distinct project outputs required"
    assert len({call["native_command"] for call in used}) == len(invocations)
    return used


def task_runtime_loads(log, retained):
    lines = [line for line in log.splitlines() if "TaskRun (Microsoft.CodeAnalysis.BuildTasks.Csc)" in line]
    loaded = {str(Path(path).resolve()) for line in lines
              for path in re.findall(compiler_tasks.ROOTED_DLL, line)}
    assert loaded <= retained, "Unretained native Csc task dependency/resource"
    return lines


def bind(generated, evidence, projects, digest, save, root):
    log = (generated / "build.log").read_text(encoding="utf-8")
    invocations = [line for line in log.splitlines()
                   if re.search(r"csc\.(dll|exe)\b", line, re.IGNORECASE) and "/out:" in line]
    assert len(invocations) == len(projects), "Expected exactly one native Csc call for each real project"
    used = native_calls(generated, projects, invocations)
    assert all(call["compiler"] in evidence["compiler_candidates"] for call in used)
    task_lines = [line for line in log.splitlines() if re.search(r'["“]Csc["”]', line)
                  and "Microsoft.Build.Tasks.CodeAnalysis.dll" in line]
    actual_tasks = {str(Path(path).resolve()) for line in task_lines for path in re.findall(
        r'["“]([A-Za-z]:[^"”]*Microsoft.Build.Tasks.CodeAnalysis.dll)["”]', line)}
    assert actual_tasks == set(evidence["task_candidates"]), "Actual Csc task loader path missing"
    retained = {record["actual_path"] for record in evidence["files"]}
    runtime_lines = task_runtime_loads(log, retained)
    names = {row["declaration"]["AssemblyName"] for project in evidence["task_declarations"]["projects"]
             for row in project["using_tasks"] if "actual_path" in row and "AssemblyName" in row["declaration"]}
    all_tasks = compiler_tasks.observed(log, retained, names)
    native_runtime = compiler_runtime.bind(generated, evidence, used)
    for record in evidence["files"]:
        assert digest(record["actual_path"]) == {k: record[k] for k in ("bytes", "sha256")}
        assert digest(root / record["saved_path"]) == {k: record[k] for k in ("bytes", "sha256")}
    argv, after_versions = versions(generated, "after", save)
    assert after_versions == evidence["before_versions"], "Tool/runtime versions changed during build"
    assert {v["Path"] for v in after_versions} == {r["actual_path"] for r in evidence["files"]}
    proof = {**evidence, **native_runtime, **all_tasks, "actual_compiler_calls": used,
             "actual_csc_task_loader_lines": task_lines, "actual_csc_task_runtime_loads": runtime_lines,
             "version_argv": argv, "versions": after_versions, "before_after_identical": True,
             "acceptance_evidence": False}
    save(generated / "compiler-tools.json", proof)
    return proof

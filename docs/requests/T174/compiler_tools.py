"""Bind a new build's actual SDK compiler/task calls to retained vendor tool bytes."""
import json
import os
from pathlib import Path
import re
import shutil
import subprocess


def native_environment():
    # Diagnostic MSBuild logs dump inherited properties; agent credentials are not build inputs.
    return {key: value for key, value in os.environ.items()
            if not key.upper().startswith(("AO_", "CODEX_", "OPENAI_", "ANTHROPIC_"))
            and not any(part in key.upper() for part in ("TOKEN", "SECRET", "PASSWORD", "API_KEY"))}


def members(entry, read):
    """Keep shipped deps/runtime/resources; neither vbc nor compiler-server assets are needed."""
    directory = entry.parent
    deps = entry.with_suffix(".deps.json")
    paths = {entry, deps}
    config = entry.with_suffix(".runtimeconfig.json")
    if config.is_file():
        paths.add(config)
    for target in read(deps)["targets"].values():
        for library in target.values():
            for kind in ("runtime", "native", "resources", "runtimeTargets"):
                for name in library.get(kind, {}):
                    path = (directory / name).resolve()
                    assert path.is_relative_to(directory.resolve()), "Tool deps path escapes its directory"
                    assert path.is_file(), "Tool dependency missing: " + str(path)
                    paths.add(path)
    for path in list(paths):
        pdb = path.with_suffix(".pdb")
        if path.suffix == ".dll" and pdb.is_file():
            paths.add(pdb)
    return paths


def prepare(sdk, generated, projects, command, read, save, digest, retain):
    """Candidate inputs only. Native diagnostic binding below establishes actual execution."""
    evaluations = []
    paths = {sdk.resolve()}
    candidates = set()
    tasks = set()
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
        candidates.add(str(compiler.resolve()))
        tasks.add(str(task.resolve()))
        paths.update(members(compiler, read) | members(task, read))
        apphost = tool_directory / "csc.exe"
        if apphost.is_file():
            paths.add(apphost)
            candidates.add(str(apphost.resolve()))
        host = Path(properties["MSBuildBinPath"])
        paths.update(host / name for name in ("Microsoft.Common.tasks", "Microsoft.Common.overridetasks",
                     "Microsoft.Build.Framework.dll", "Microsoft.Build.Utilities.Core.dll",
                     "Microsoft.Build.Tasks.Core.dll"))
        evaluations.append({"project": project, "argv": argv, "properties": properties})
    originals = [retain(path) for path in sorted(paths)]
    save(generated / "compiler-tools-before.json", {"evaluations": evaluations, "files": originals})
    return {"evaluations": evaluations, "files": originals,
            "compiler_candidates": sorted(candidates), "task_candidates": sorted(tasks)}


def bind(generated, evidence, projects, digest, save, root):
    log = (generated / "build.log").read_text(encoding="utf-8")
    invocations = [line for line in log.splitlines()
                   if re.search(r"csc\.(dll|exe)\b", line, re.IGNORECASE) and "/out:" in line]
    assert len(invocations) == len(projects), "Expected exactly one native Csc call for each real project"
    used = []
    for line in invocations:
        paths = [path for path in evidence["compiler_candidates"]
                 if path.lower() in line.lower() or path.replace("\\", "/").lower() in line.lower()]
        assert len(paths) == 1, "Native Csc call did not resolve to one retained compiler"
        used.append({"compiler": paths[0], "native_command": line.strip()})
    task_lines = [line for line in log.splitlines() if "Csc" in line
                  and "Microsoft.Build.Tasks.CodeAnalysis.dll" in line]
    actual_tasks = {path for path in evidence["task_candidates"]
                    if any(path.lower() in line.lower() for line in task_lines)}
    assert actual_tasks == set(evidence["task_candidates"]), "Actual Csc task loader path missing"
    for record in evidence["files"]:
        assert digest(record["actual_path"]) == {k: record[k] for k in ("bytes", "sha256")}
        assert digest(root / record["saved_path"]) == {k: record[k] for k in ("bytes", "sha256")}
    inventory = generated / "compiler-tools-before.json"
    argv = [shutil.which("pwsh"), "-NoProfile", "-File",
            str(root / "docs/requests/T174/compiler_tool_versions.ps1"), "-Inventory", str(inventory)]
    assert argv[0], "Existing PowerShell is required for tool PE/file version evidence"
    version_run = subprocess.run(argv, cwd=root, capture_output=True, text=True, encoding="utf-8", check=True)
    (generated / "compiler-tool-versions.json").write_text(version_run.stdout, encoding="utf-8")
    versions = json.loads(version_run.stdout)
    assert {v["Path"] for v in versions} == {r["actual_path"] for r in evidence["files"]}
    proof = {**evidence, "actual_compiler_calls": used, "actual_task_loader_lines": task_lines,
             "version_argv": argv, "versions": versions, "before_after_identical": True,
             "acceptance_evidence": False}
    save(generated / "compiler-tools.json", proof)
    return proof

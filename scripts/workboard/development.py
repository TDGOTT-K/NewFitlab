"""Typed project checks with conservative, freshly enumerated source and artifact proofs."""
import hashlib
import json
import os
import xml.etree.ElementTree as ET
from pathlib import Path
from typing import Union

from .evidence import file_hash, trx_counts
from .model import read_json
from .probes import run_probe

Root = Union[str, Path]
SCHEMA = 1
EXCLUDED = {".git", ".tools", ".worktrees", "bin", "obj", "artifacts", "evidence", "__pycache__"}
SOURCE_ROOTS = {"src", "tests", "build", "api"}
CONFIG_SUFFIXES = {".csproj", ".fsproj", ".vbproj", ".props", ".targets", ".sln", ".slnx", ".ruleset", ".rsp"}
CONFIG_NAMES = {"global.json", "nuget.config", "packages.lock.json", ".editorconfig", "diff-allowlist.json"}
ROOT_CODE = {".cs", ".fs", ".vb", ".py", ".ps1"}


def _digest(value):
    data = json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=False).encode("utf-8")
    return hashlib.sha256(data).hexdigest()


def _project(root, project):
    relative = Path(project)
    target = (root / relative).resolve()
    try:
        canonical = target.relative_to(root)
    except ValueError:
        raise ValueError("Project must stay within the current checkout") from None
    if relative.is_absolute() or ".." in relative.parts or target.suffix.lower() != ".csproj":
        raise ValueError("Development checks require one checkout-relative .csproj, never a solution")
    if not target.is_file() or any(part.casefold() in EXCLUDED for part in canonical.parts):
        raise ValueError("Development project is missing or belongs to an excluded output directory")
    return canonical.as_posix()


def _test_filter(value):
    if not isinstance(value, str) or not value.strip() or value.strip() == "*":
        raise ValueError("Development tests require a nonempty, explicit test filter")
    if value.rstrip().endswith(("~", "=", "!", "|", "&")):
        raise ValueError("Development test filter has no target")
    return value


def _command(kind, project, test_filter):
    command = ["dotnet", kind, project, "--no-restore", "-c", "Release", "-m:1",
               "-p:UseSharedCompilation=false", "-nodeReuse:false"]
    if kind == "test":
        command += ["--filter", test_filter, "--logger", "trx", "--results-directory", "{out}"]
    return command


def source_snapshot(root: Root, project: str) -> dict:
    """Include code/fixtures, all checkout compile configurations and locks; never enumerate cached outputs."""
    root = Path(root).resolve()
    project_parent = Path(project).parent
    files = {}
    for directory, children, names in os.walk(root):
        children[:] = sorted(name for name in children if name.casefold() not in EXCLUDED)
        for name in sorted(names):
            path = Path(directory) / name
            relative = path.relative_to(root)
            if path.suffix.casefold() == ".md":
                continue
            scoped = relative.parts[0].casefold() in SOURCE_ROOTS
            if project_parent != Path("."):
                scoped |= relative.parts[:len(project_parent.parts)] == project_parent.parts
            else:
                scoped |= relative.parent == Path(".") and path.suffix.casefold() in ROOT_CODE
            config = path.suffix.casefold() in CONFIG_SUFFIXES or name.casefold() in CONFIG_NAMES
            if scoped or config:
                files[relative.as_posix()] = file_hash(path)
    return {"scope_version": SCHEMA, "project": project, "files": files, "digest": _digest(files)}


def _artifacts(directory):
    return {path.relative_to(directory).as_posix(): file_hash(path)
            for path in sorted(directory.rglob("*"))
            if path.is_file() and (path.name == "output.log" or path.suffix.casefold() == ".trx")}


def _run(root, project, kind, test_filter, timeout, wait_seconds):
    root = Path(root).resolve()
    original_project = str(project)
    canonical = _project(root, project)
    command = _command(kind, canonical, test_filter)
    inputs = {"kind": kind, "project": original_project, "canonical_project": canonical,
              "filter": test_filter, "command": command}
    return run_probe(root, command, timeout, require_trx=kind == "test", wait_seconds=wait_seconds,
                     source_snapshot=lambda: source_snapshot(root, canonical), finalize=_finalize,
                     metadata={"kind": "development_" + kind, "development_schema": SCHEMA,
                               "root": str(root), "inputs": inputs, "inputs_digest": _digest(inputs)})


def _finalize(result, directory):
    result["command_digest"] = _digest(result["command"])
    result["artifacts"] = _artifacts(directory)
    if "output.log" not in result["artifacts"]:
        result["passed"] = False
    if result["inputs"]["kind"] == "test":
        try:
            trx_counts(directory)
        except (ValueError, ET.ParseError) as error:
            result.update(passed=False, test_report_error=str(error))


def dev_build(root: Root, project: Root, timeout: int = 120, *, wait_seconds: int = 120) -> dict:
    """Build one project through the bounded light lane, with shell-free argv."""
    return _run(root, project, "build", None, timeout, wait_seconds)


def dev_test(root: Root, project: Root, filter: str, timeout: int = 120, *, wait_seconds: int = 120) -> dict:
    """Run explicitly filtered project tests; require actual passing tests and zero skips."""
    return _run(root, project, "test", _test_filter(filter), timeout, wait_seconds)


def inspect_development(root: Root, receipt_path: Root) -> dict:
    """Old probes and incomplete/altered proofs cannot establish a current development checkpoint."""
    root = Path(root).resolve()
    path = Path(receipt_path)
    path = (path if path.is_absolute() else root / path).resolve()
    status = {"passed": False, "current": False, "kind": None, "head": None,
              "source": None, "reasons": [], "receipt": str(path), "acceptance_evidence": False}
    try:
        value = read_json(path)
        status["head"] = value.get("head")
        kind = {"development_build": "build", "development_test": "test"}.get(value.get("kind"))
        status["kind"] = kind
        if kind is None or value.get("development_schema") != SCHEMA:
            status["reasons"].append("not_development_proof")
            return status
        reasons = status["reasons"]
        if value.get("acceptance_evidence") is not False or value.get("root") != str(root):
            reasons.append("receipt_checkout_or_evidence_kind_changed")
        passed = value.get("passed") is True
        execution = value.get("execution", {})
        if execution.get("exit_code") != 0 or execution.get("timed_out") is not False:
            passed = False
        status["passed"] = passed
        if not passed:
            reasons.append("failed")
        inputs = value["inputs"]
        project = _project(root, inputs["project"])
        test_filter = _test_filter(inputs["filter"]) if kind == "test" else None
        command = _command(kind, project, test_filter)
        if (inputs.get("kind") != kind or inputs.get("canonical_project") != project
                or inputs.get("command") != command or inputs.get("filter") != test_filter
                or value.get("inputs_digest") != _digest(inputs)):
            reasons.append("inputs_changed")
        actual_command = [arg.replace("{out}", str(path.parent)) for arg in command]
        actual_command[0] = value["command"][0]
        if (value["command"] != actual_command or Path(actual_command[0]).stem.casefold() != "dotnet"
                or value.get("command_digest") != _digest(value["command"])):
            reasons.append("command_changed")
        before, after = value["source_before"], value["source_after"]
        status["source"] = before
        if before != after:
            reasons.append("source_changed_during_run")
        if source_snapshot(root, project) != before:
            reasons.append("source_changed")
        artifacts = value["artifacts"]
        if "output.log" not in artifacts or _artifacts(path.parent) != artifacts:
            reasons.append("artifact_missing_or_changed")
        if kind == "test":
            counts, projects = trx_counts(path.parent)
            if (projects == 0 or counts["total"] == 0 or counts["passed"] != counts["total"]
                    or counts["failed"] != 0 or counts["notExecuted"] != 0 or counts != value.get("tests")):
                reasons.append("test_report_invalid_or_changed")
        status["current"] = not reasons
    except (OSError, ValueError, KeyError, TypeError, IndexError, ET.ParseError) as error:
        status["reasons"].append("invalid_or_missing_proof:" + str(error))
    return status

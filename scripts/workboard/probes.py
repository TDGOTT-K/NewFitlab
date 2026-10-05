"""Development checks: bounded, independently runnable and deliberately not acceptance evidence."""
import time
import uuid
from pathlib import Path

from .environment import check_prepared_references, sdk_executable, stored_environment
from .evidence import trx_counts
from .model import git, write_json
from .processes import execute
from .resources import ValidationSlot


def run_probe(root, command, timeout=120, *, require_trx=False, wait_seconds=120,
              source_snapshot=None, metadata=None, finalize=None):
    if not command or not 1 <= timeout <= 120:
        raise ValueError("A development command and timeout of 1..120 seconds are required")
    # Known whole-suite entry points belong in verify; the timeout bounds other task-local probes.
    joined = " ".join(command).lower()
    if ("board.py" in joined and "verify" in command) or any(".sln" in arg.lower() for arg in command):
        raise ValueError("Whole-suite validation uses board verify, not the light probe lane")
    if "ne.ps1" in joined and ("test" in command or "build" in command):
        raise ValueError("Use a project-level command for a light probe")
    if "test" in command and Path(command[0]).stem.lower() == "dotnet":
        if not require_trx or "--filter" not in command:
            raise ValueError("Dotnet probe tests require --trx and an explicit --filter")
    root = Path(root).resolve()
    out = root / "artifacts/probes" / uuid.uuid4().hex
    out.mkdir(parents=True)
    command = [arg.replace("{out}", str(out)) for arg in command]
    result = {"kind": "development_probe", **(metadata or {}), "acceptance_evidence": False, "command": command,
              "head": git(root, "rev-parse", "HEAD"), "started": time.time(), "passed": False}
    try:
        if Path(command[0]).stem.lower() == "dotnet":
            command[0] = str(sdk_executable(root)[0])
        with ValidationSlot(root, "probe", "light", wait_seconds) as slot:
            check_prepared_references(root)
            if source_snapshot is not None:
                result["head"] = git(root, "rev-parse", "HEAD")
                result["source_before"] = source_snapshot()
            result["execution"] = execute(command, root, out / "output.log", timeout,
                                          environment=stored_environment(root), slot=slot)
            result["resource_receipt"] = str(slot.path)
            result["passed"] = result["execution"]["exit_code"] == 0 and not result["execution"]["timed_out"]
            check_prepared_references(root)
            if source_snapshot is not None:
                result["source_after"] = source_snapshot()
                result["passed"] &= result["source_before"] == result["source_after"]
            if require_trx:
                counts, projects = trx_counts(out, allow_empty_projects=True)
                result["tests"] = counts
                result["passed"] &= (projects > 0 and counts["total"] > 0
                                     and counts["passed"] == counts["total"]
                                     and counts["notExecuted"] == counts["failed"] == 0)
    except BaseException as error:
        result.update(passed=False, error=str(error))
        raise
    finally:
        result["finished"] = time.time()
        if finalize is not None:
            finalize(result, out)
        write_json(out / "result.json", result)
    return {**result, "receipt": str(out / "result.json")}

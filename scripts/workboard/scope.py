"""Review both committed and uncommitted changes; include deletes and both sides of a rename."""
import subprocess
from pathlib import Path

from .evidence import inspect
from .model import contains, read_json, safe_path


def generated_receipts(root, task, untracked):
    plan_path = Path(root) / "docs/plan/tasks.json"
    if not plan_path.is_file():
        return set(), []
    suites = read_json(plan_path)["suites"]
    allowed, receipts = set(), []
    for name in sorted(untracked):
        parts = Path(name).parts
        if len(parts) != 3 or parts[0] != "evidence" or parts[2] != "result.json":
            continue
        try:
            run = (Path(root) / Path(name).parent).resolve()
            if run.parent != (Path(root) / "evidence").resolve():
                continue
            (Path(root) / name).resolve().relative_to(run)
            result = read_json(Path(root) / name)
            prefix = "evidence/" + result["id"] + "/"
            if name != prefix + "result.json" or result["suite"] not in task["suites"]:
                continue
            artifacts = set(result["artifacts"])
            if prefix + "output.log" not in artifacts:
                continue
            if any(not safe_path(p) or not p.startswith(prefix) for p in artifacts):
                continue
            for artifact in artifacts:
                (Path(root) / artifact).resolve().relative_to(run)
            actual = {p.relative_to(root).as_posix() for p in (Path(root) / prefix).rglob("*") if p.is_file()}
            expected = artifacts | {name}
            if actual != expected or not expected.issubset(untracked):
                continue
            status = inspect(root, result, suites)
            if any(reason not in ("failed", "source_changed") for reason in status["reasons"]):
                continue
            allowed.update(expected)
            receipts.append(status)
        except (ValueError, KeyError, TypeError, AttributeError):
            continue
    return allowed, receipts


def check_scope(root, task, base):
    def names(*args):
        output = subprocess.check_output(["git", "-C", str(root), *args])
        return {p for p in output.decode("utf-8").split("\0") if p}

    changed = names("diff", "--no-renames", "--name-only", "-z", base)
    untracked = names("ls-files", "--others", "--exclude-standard", "-z")
    commits = subprocess.check_output(["git", "-C", str(root), "rev-list", base + "..HEAD"]).decode().splitlines()
    history = set()
    for commit in commits:
        history |= names("diff-tree", "-m", "--root", "--no-commit-id", "--no-renames", "--name-only",
                         "-r", "-z", commit)
    changed |= untracked | history
    baseline = names("ls-tree", "-r", "--name-only", "-z", base)
    generated, receipts = generated_receipts(root, task, untracked - baseline - history)
    forbidden = sorted(p for p in changed - generated if not any(contains(s, p) for s in task["write"]))
    return {"base": base, "changed": sorted(changed), "generated_receipts": receipts,
            "outside_scope": forbidden, "passed": not forbidden}

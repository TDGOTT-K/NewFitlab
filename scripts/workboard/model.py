"""Versioned task definitions, bounded read packets and source identity."""
import hashlib
import json
import subprocess
from pathlib import Path


def read_json(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def write_json(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    temp = path.with_suffix(path.suffix + ".tmp")
    temp.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    temp.replace(path)


def git(root, *args):
    result = subprocess.run(["git", "-C", str(root), *args], capture_output=True, check=True)
    return result.stdout.decode("utf-8").strip()


def safe_path(path):
    p = Path(path)
    return bool(path) and not p.is_absolute() and ".." not in p.parts and ":" not in path and "\\" not in path


def contains(scope, path):
    scope, path = scope.casefold(), path.casefold()
    return path == scope.rstrip("/") or (scope.endswith("/") and path.startswith(scope))


def overlaps(a, b):
    return contains(a, b.rstrip("/")) or contains(b, a.rstrip("/"))


def files(root):
    data = subprocess.check_output(["git", "-C", str(root), "ls-files", "-co", "--exclude-standard", "-z"])
    return sorted(set(p for p in data.decode("utf-8").split("\0") if p))


def fingerprint(root, scopes):
    root = Path(root)
    result = {}
    candidates = set(files(root))
    # Explicit ignored assets (e.g. frozen oracle DLLs) are inputs too, unlike arbitrary build outputs.
    for scope in scopes:
        target = root / scope
        if target.is_file() or not scope.endswith("/"):
            candidates.add(scope)
        elif target.is_dir():
            for path in target.rglob("*"):
                if path.is_file() and not {"bin", "obj", "__pycache__"}.intersection(path.relative_to(target).parts):
                    candidates.add(path.relative_to(root).as_posix())
    for name in sorted(candidates):
        if not any(contains(scope, name) for scope in scopes):
            continue
        path = root / name
        # A missing tracked file is part of the identity, not silently omitted.
        result[name] = hashlib.sha256(path.read_bytes()).hexdigest() if path.is_file() else "MISSING"
    payload = json.dumps(result, sort_keys=True, separators=(",", ":")).encode()
    return {"sha256": hashlib.sha256(payload).hexdigest(), "files": result}


def load_plan(root):
    plan = read_json(Path(root) / "docs/plan/tasks.json")
    tasks = {t["id"]: t for t in plan["tasks"]}
    if len(tasks) != len(plan["tasks"]):
        raise ValueError("duplicate task id")
    visiting, visited = set(), set()

    def visit(task_id):
        if task_id in visiting:
            raise ValueError("cyclic task dependency: " + task_id)
        if task_id in visited:
            return
        visiting.add(task_id)
        task = tasks[task_id]
        for dependency in task["depends"]:
            if dependency not in tasks:
                raise ValueError("unknown dependency: " + dependency)
            visit(dependency)
        for path in task["write"] + task["read"] + task.get("oracle_read", []) + [task["card"]]:
            if not safe_path(path):
                raise ValueError("unsafe task path: " + path)
        if not (Path(root) / task["card"]).is_file():
            raise ValueError("missing task card: " + task["card"])
        for suite in task["suites"]:
            if suite not in plan["suites"]:
                raise ValueError("unknown suite: " + suite)
        if task["read_budget_bytes"] > 300000:
            raise ValueError("read packet exceeds conservative context budget")
        visiting.remove(task_id)
        visited.add(task_id)

    for task_id in tasks:
        visit(task_id)
    return plan, tasks


def packet(root, task):
    names = [p for p in files(root) if any(contains(s, p) for s in task["read"] + [task["card"]])]
    for name in task.get("oracle_read", []):
        if not (Path(root) / name).is_file():
            raise ValueError("missing frozen read material; run ./ne.ps1 oracle: " + name)
        names.append(name)
    names = sorted(set(names))
    size = sum((Path(root) / p).stat().st_size for p in names if (Path(root) / p).is_file())
    if size > task["read_budget_bytes"]:
        raise ValueError("read packet too large; split task: " + task["id"])
    return {"files": names, "bytes": size, "limit_bytes": task["read_budget_bytes"]}

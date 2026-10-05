"""Versioned task definitions, bounded read packets and source identity."""
import hashlib
import json
import stat
import subprocess
import time
from pathlib import Path


def read_json(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def write_json(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    temp = path.with_suffix(path.suffix + ".tmp")
    temp.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    for attempt in range(6):
        try:
            temp.replace(path)
            return
        except PermissionError as error:
            # Windows readers may briefly deny deletion of the existing receipt.
            # Keep both the old receipt and new temp bytes; permanent denial still fails.
            if getattr(error, "winerror", None) not in (5, 32, 33) or attempt == 5:
                raise
            time.sleep(0.05 * 2 ** attempt)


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


class AssetDiscovery:
    """Names only, owned by one explicit read operation; never cache bytes or admission results."""
    def __init__(self, root):
        self.root = Path(root).resolve()
        self._active = None
        self._files = None
        self._machines = {}

    def __enter__(self):
        if self._active is not None:
            raise ValueError("asset discovery cannot be reopened")
        self._active = True
        return self

    def __exit__(self, *args):
        self._active = False
        self._machines.clear()

    def check_root(self, root):
        if not self._active or Path(root).resolve() != self.root:
            raise ValueError("asset discovery requires its active operation and workspace root")

    def names(self, root):
        self.check_root(root)
        if self._files is None:
            self._files = tuple(files(root))
        return self._files

    def machine(self, root, task, required):
        self.check_root(root)
        scopes = _machine_scopes(task)
        key = tuple(scopes)
        if key not in self._machines:
            material = {**task, "card": None}
            self._machines[key] = tuple(_discover_machine(root, material, False, discovery=self))
        names = self._machines[key]
        for scope in scopes:
            target = _machine_path(self.root, scope)
            valid = target.is_dir() if scope.endswith("/") else target.is_file()
            if not valid and (required or target.exists()):
                kind = "directory: " if scope.endswith("/") else "file: "
                raise ValueError("missing machine material " + kind + scope)
        resolved = set()
        for name in names:
            target = _machine_path(self.root, name)
            if required and not target.is_file():
                raise ValueError("missing machine material file: " + name)
            resolved.add(target.resolve())
        if task.get("card") and (self.root / task["card"]).resolve() in resolved:
            raise ValueError("task card cannot be machine material: " + task["card"])
        return list(names)


def _machine_scopes(task):
    scopes = task.get("machine_read", [])
    if not isinstance(scopes, list) or any(not isinstance(s, str) for s in scopes):
        raise ValueError("machine_read must be a list of fixture paths")
    return scopes


def machine_files(root, task, required=True, *, discovery=None):
    return (_discover_machine(root, task, required) if discovery is None
            else discovery.machine(root, task, required))


def _discover_machine(root, task, required, *, discovery=None):
    scopes = _machine_scopes(task)
    root = Path(root).resolve()
    names = set()
    for scope in scopes:
        segments = scope.rstrip("/").split("/")
        if not safe_path(scope) or "\0" in scope or any(not p or p.endswith((" ", ".")) for p in segments):
            raise ValueError("unsafe machine material path: " + scope)
        parts = Path(scope).parts
        if len(parts) < 2 or parts[0] != "tests" or not (parts[1] == "fixtures" or "Fixtures" in parts[1:]):
            raise ValueError("machine material must be in a test fixture directory: " + scope)
        target = _machine_path(root, scope)
        if scope.endswith("/"):
            if not target.is_dir():
                if required or target.exists():
                    raise ValueError("missing machine material directory: " + scope)
                continue
            pending = [target]
            while pending:
                for child in sorted(pending.pop().iterdir()):
                    name = child.relative_to(root).as_posix()
                    child = _machine_path(root, name)
                    if child.is_dir():
                        pending.append(child)
                    elif child.is_file():
                        _machine_suffix(name)
                        names.add(child.resolve().relative_to(root).as_posix())
                    else:
                        raise ValueError("unsupported machine material: " + name)
            for name in files(root) if discovery is None else discovery.names(root):
                if Path(name).is_relative_to(Path(scope)):
                    child = _machine_path(root, name)
                    _machine_suffix(name)
                    if required and not child.is_file():
                        raise ValueError("missing machine material file: " + name)
                    names.add(child.resolve().relative_to(root).as_posix())
        else:
            _machine_suffix(scope)
            if not target.is_file() and (required or target.exists()):
                raise ValueError("missing machine material file: " + scope)
            names.add(target.resolve().relative_to(root).as_posix())
    if task.get("card") and (root / task["card"]).resolve() in {(root / name).resolve() for name in names}:
        raise ValueError("task card cannot be machine material: " + task["card"])
    return sorted(names)


def _machine_suffix(name):
    if Path(name).suffix.casefold() not in (".json", ".jsonl", ".bin"):
        raise ValueError("machine material must be a json/jsonl/bin fixture: " + name)


def _machine_path(root, name):
    target = root
    for part in Path(name).parts:
        target /= part
        try:
            attributes = target.lstat()
        except FileNotFoundError:
            continue
        if stat.S_ISLNK(attributes.st_mode) or getattr(attributes, "st_file_attributes", 0) & 0x400:
            raise ValueError("linked machine material path is unsafe: " + name)
    if not target.resolve().is_relative_to(root):
        raise ValueError("machine material escapes workspace: " + name)
    return target


def _asset_files(root, declarations):
    if not isinstance(declarations, (list, tuple)):
        raise ValueError("asset_inputs must be a list of explicit asset scopes")
    names = set()
    for item in declarations:
        if not isinstance(item, dict) or set(item) != {"path", "exclude_dirs"}:
            raise ValueError("asset input requires path and exclude_dirs")
        scope, excluded = item["path"], item["exclude_dirs"]
        if not isinstance(scope, str) or not safe_path(scope) or "\0" in scope or not scope.endswith("/"):
            raise ValueError("unsafe asset input path")
        if any(not part or part == "." or part.endswith((" ", ".")) for part in scope[:-1].split("/")):
            raise ValueError("asset input must be a canonical explicit directory scope")
        if not isinstance(excluded, list) or any(not isinstance(p, str) or not p or
                p in (".", "..") or any(c in p for c in "/\\:\0") for p in excluded):
            raise ValueError("asset exclusions must be directory names")
        names.add(scope)
        target = root / scope
        if scope.endswith("/") and target.is_dir():
            for path in target.rglob("*"):
                if path.is_file() and not set(excluded).intersection(path.relative_to(target).parts):
                    names.add(path.relative_to(root).as_posix())
    return names


def fingerprint(root, scopes, asset_inputs=(), *, discovery=None, file_digest=None, source_snapshot=None):
    if source_snapshot is not None and file_digest is not None:
        raise ValueError("source snapshot and independent digest callback are exclusive")
    root = Path(root)
    result = {}
    candidates = set(files(root) if discovery is None else discovery.names(root))
    assets = _asset_files(root, asset_inputs)
    candidates.update(assets)
    # Explicit ignored assets (e.g. frozen oracle DLLs) are inputs too, unlike arbitrary build outputs.
    for scope in scopes:
        target = root / scope
        if target.is_file() or not scope.endswith("/"):
            candidates.add(scope)
        elif target.is_dir():
            for path in target.rglob("*"):
                if path.is_file() and not {"bin", "obj", "__pycache__"}.intersection(path.relative_to(target).parts):
                    candidates.add(path.relative_to(root).as_posix())
    # Saved machine declarations bind ignored fixtures without admitting ordinary build outputs.
    plan_path = root / "docs/plan/tasks.json"
    if plan_path.is_file():
        plan = read_json(plan_path) if source_snapshot is None else source_snapshot.read_json(plan_path)
        for task in plan.get("tasks", []):
            for name in machine_files(root, task, required=False, discovery=discovery):
                if any(contains(scope, name) for scope in scopes):
                    candidates.add(name)
    selected = [name for name in sorted(candidates)
                if name in assets or any(contains(scope, name) for scope in scopes)]
    existing = []
    for name in selected:
        path = root / name
        # A missing tracked file is part of the identity, not silently omitted.
        if path.is_file():
            if source_snapshot is None:
                result[name] = (hashlib.sha256(path.read_bytes()).hexdigest() if file_digest is None
                                else file_digest(path))
            else:
                existing.append((name, path))
        else:
            result[name] = "DIRECTORY" if name in assets and path.is_dir() else "MISSING"
    if source_snapshot is not None:
        source_snapshot.hash_many(path for _, path in existing)
    for name, path in existing:
        result[name] = source_snapshot.digest(path)
    payload = json.dumps(result, sort_keys=True, separators=(",", ":")).encode()
    return {"sha256": hashlib.sha256(payload).hexdigest(), "files": {name: result[name] for name in selected}}


def load_plan(root, *, discovery=None):
    if discovery is not None:
        discovery.check_root(root)
    plan = read_json(Path(root) / "docs/plan/tasks.json")
    profile = plan.get("worker_environment")
    if profile is not None:
        if (not isinstance(profile, dict) or set(profile) != {"references", "restore_project"}
                or not isinstance(profile["references"], bool) or not safe_path(profile["restore_project"])):
            raise ValueError("Invalid worker environment profile")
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
        machine_files(root, task, required=False, discovery=discovery)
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
    from .dependencies import validate_contracts
    validate_contracts(tasks)
    return plan, tasks


def packet(root, task, *, discovery=None):
    if task.get("lifecycle") == "historical":
        # Historical cards retain their original read declarations for provenance, not a growing live read pack.
        card = root / task["card"]
        return {"files": [task["card"]], "bytes": card.stat().st_size,
                "limit_bytes": task["read_budget_bytes"], "historical": True, "launchable": False,
                "machine_files": [], "machine_bytes": 0, "missing_machine_files": [], "missing_machine_dirs": []}
    if task["read_budget_bytes"] > 300000:
        raise ValueError("read packet exceeds conservative context budget")
    machine = machine_files(root, task, required=False, discovery=discovery)
    candidates = files(root) if discovery is None else discovery.names(root)
    names = [p for p in candidates if any(contains(s, p) for s in task["read"] + [task["card"]])]
    for name in task.get("oracle_read", []):
        if not (Path(root) / name).is_file():
            raise ValueError("missing frozen read material; run ./ne.ps1 oracle: " + name)
        names.append(name)
    machine_paths = {Path(p) for p in machine}
    names = sorted({p for p in names if Path(p) not in machine_paths})
    size = sum((Path(root) / p).stat().st_size for p in names if (Path(root) / p).is_file())
    if size > task["read_budget_bytes"]:
        raise ValueError("read packet too large; split task: " + task["id"])
    missing_files = [p for p in machine if not (Path(root) / p).is_file()]
    missing_dirs = [s for s in task.get("machine_read", []) if s.endswith("/") and not (Path(root) / s).is_dir()]
    machine_size = sum((Path(root) / p).stat().st_size for p in machine if p not in missing_files)
    return {"files": names, "bytes": size, "limit_bytes": task["read_budget_bytes"],
            "machine_files": machine, "machine_bytes": machine_size,
            "missing_machine_files": missing_files, "missing_machine_dirs": missing_dirs}

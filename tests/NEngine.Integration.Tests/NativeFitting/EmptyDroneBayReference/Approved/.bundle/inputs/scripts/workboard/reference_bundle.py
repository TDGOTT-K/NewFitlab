"""Seal candidate observations and historical binaries; publication requires a concrete approval."""
import hashlib
import json
import os
import re
from pathlib import Path, PurePosixPath


FORMAT = 1
ROLES = {"capture", "auxiliary", "oracle", "input", "schema", "lock"}


def _json(data):
    return json.loads(data)


def _bytes(value):
    return (json.dumps(value, ensure_ascii=False, indent=2) + "\n").encode("utf-8")


def _entry(path, data, **extra):
    return {"path": path, "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest(), **extra}


def _name(name):
    if (not isinstance(name, str) or not name or "\\" in name or ":" in name
            or name.startswith("/") or re.search(r'[<>"|?*\x00-\x1f]', name)
            or any(p in ("", ".", "..") or p.endswith((" ", "."))
                   or re.fullmatch(r"(?i)(con|prn|aux|nul|com[1-9]|lpt[1-9])(\..*)?", p)
                   for p in name.split("/"))):
        raise ValueError("Unsafe relative path: " + str(name))
    return PurePosixPath(name)


def _ordinary(path):
    info = path.lstat()
    if path.is_symlink() or getattr(info, "st_file_attributes", 0) & 0x400:
        raise ValueError("Links/reparse points are forbidden: " + str(path))


def _path(root, name):
    parts = _name(name).parts
    root = Path(root).absolute()
    _ordinary(root)
    path = root
    for part in parts:
        path /= part
        if path.exists() or path.is_symlink():
            _ordinary(path)
    path.resolve().relative_to(root.resolve())
    return path


def _files(root, name):
    path = _path(root, name)
    if not path.is_dir():
        raise ValueError("Expected directory: " + name)
    names = []
    for parent, dirs, files in os.walk(path):
        for item in dirs + files:
            _ordinary(Path(parent) / item)
        names.extend((Path(parent) / item).relative_to(root).as_posix() for item in files)
    return sorted(names)


def _plan(plan):
    if set(plan) != {"format", "dependencies", "runtime"} or plan["format"] != FORMAT:
        raise ValueError("Unsupported capture plan")
    if set(plan["dependencies"]) != ROLES:
        raise ValueError("Declare capture/auxiliary/oracle/input/schema/lock separately")
    for role, selectors in plan["dependencies"].items():
        if not isinstance(selectors, list) or (not selectors and role != "auxiliary"):
            raise ValueError("Missing explicit dependency list: " + role)
        for selector in selectors:
            if set(selector) != {"path", "kind"} or selector["kind"] not in ("file", "tree"):
                raise ValueError("A dependency must specify path and file/tree kind")
            _name(selector["path"])
    runtime = plan["runtime"]
    if not isinstance(runtime, dict) or not runtime:
        raise ValueError("Runtime binaries are required")
    prefixes = set()
    for slot, name in runtime.items():
        if not re.fullmatch(r"[a-z][a-z0-9-]*\.(dll|pdb)", slot):
            raise ValueError("Runtime slot must name a DLL or PDB: " + slot)
        _name(name)
        if Path(name).suffix.lower() != Path(slot).suffix:
            raise ValueError("Runtime path extension differs from its evidence slot")
        prefixes.add(slot.rsplit(".", 1)[0])
    if not {"capture", "loaded-oracle"}.issubset(prefixes):
        raise ValueError("Capture and actually loaded oracle DLL/PDB evidence is mandatory")
    if any(prefix + ext not in runtime for prefix in prefixes for ext in (".dll", ".pdb")):
        raise ValueError("Every runtime DLL requires its actual matching PDB")


def _identity(root, plan, plan_path, include_runtime=True):
    _plan(plan)
    paths = {plan_path: "plan"}
    for role in sorted(ROLES):
        for selector in plan["dependencies"][role]:
            name = selector["path"]
            names = _files(root, name) if selector["kind"] == "tree" else [name]
            for member in names:
                if member in paths:
                    raise ValueError("Overlapping capture dependencies: " + member)
                paths[member] = role
    inputs = [_entry(name, _path(root, name).read_bytes(), role=role) for name, role in sorted(paths.items())]
    runtime = [_entry(name, _path(root, name).read_bytes(), slot=slot)
               for slot, name in sorted(plan["runtime"].items())] if include_runtime else []
    if len({entry["path"] for entry in runtime}) != len(runtime):
        raise ValueError("Runtime evidence paths must be distinct")
    return {"format": FORMAT, "inputs": inputs, "runtime": runtime}


def identity(root, plan_path):
    """Capture must verify this before/after running and attest actual loaded DLL/PDB identities."""
    root = Path(root).absolute()
    return _identity(root, _json(_path(root, plan_path).read_bytes()), plan_path)


def _compare(expected, actual, key="path"):
    old, new = ({e[key]: e for e in entries} for entries in (expected, actual))
    return {"added": sorted(set(new) - set(old)), "removed": sorted(set(old) - set(new)),
            "changed": sorted(name for name in old.keys() & new.keys() if old[name] != new[name])}


def _different(diff):
    return any(diff.values())


def _new_directory(root, name):
    path = _path(root, name)
    if path.exists():
        raise FileExistsError("Refusing to overwrite: " + str(path))
    path.parent.mkdir(parents=True, exist_ok=True)
    _path(root, name)
    path.mkdir()
    return path


def _write(root, name, data):
    path = _path(root, name)
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("xb") as stream:
        stream.write(data)


def _receipt(receipt, expected):
    keys = {"format", "identity", "command", "exit_code", "runtime_verified_by_capture"}
    if set(receipt) != keys or receipt["format"] != FORMAT or receipt["identity"] != expected:
        raise ValueError("Run receipt does not bind these exact capture inputs and historical binaries")
    if (receipt["exit_code"] != 0 or receipt["runtime_verified_by_capture"] is not True
            or not isinstance(receipt["command"], list) or not receipt["command"]
            or any(not isinstance(arg, str) or not arg for arg in receipt["command"])):
        raise ValueError("Successful capture and actual loaded-runtime attestation are required")


def _approval(approval, digest, target=None):
    keys = {"format", "author", "decision", "manifest_sha256", "target"}
    if (set(approval) != keys or approval["format"] != FORMAT or approval["author"] != "coordinator"
            or not isinstance(approval["decision"], str) or not approval["decision"].strip()
            or approval["manifest_sha256"] != digest or (target is not None and approval["target"] != target)):
        raise ValueError("Independent coordinator approval must identify this manifest SHA256 and exact target")
    _name(approval["target"])


def seal(root, plan_path, observations_path, target):
    """Save a new candidate only. Never execute a capture, create expectations, or grant publication."""
    root = Path(root).absolute()
    plan_data = _path(root, plan_path).read_bytes()
    plan = _json(plan_data)
    before = _identity(root, plan, plan_path)
    observation_names = _files(root, observations_path)
    if observations_path + "/run.json" not in observation_names or len(observation_names) < 2:
        raise ValueError("Complete observations plus run.json are required")
    _receipt(_json(_path(root, observations_path + "/run.json").read_bytes()), before)
    destination = _path(root, target)
    sources = [s["path"] for selectors in plan["dependencies"].values() for s in selectors]
    sources += [observations_path] + [e["path"] for e in before["inputs"] + before["runtime"]]
    for source in sources:
        source_path = _path(root, source)
        if destination == source_path or source_path in destination.parents or destination in source_path.parents:
            raise ValueError("Candidate must be separate from capture inputs/runtime/observations")
    entries, material = [], []
    for group in ("inputs", "runtime"):
        for entry in before[group]:
            stored = group + "/" + entry["path"]
            data = _path(root, entry["path"]).read_bytes()
            if _entry(entry["path"], data, **{k: v for k, v in entry.items()
                                          if k not in ("path", "bytes", "sha256")}) != entry:
                raise ValueError("Capture evidence changed before copying: " + entry["path"])
            entries.append({**entry, "stored": stored, "group": group})
            material.append((stored, data))
    observations = []
    for name in observation_names:
        relative = Path(name).relative_to(observations_path).as_posix()
        data = _path(root, name).read_bytes()
        entry = _entry(relative, data)
        observations.append(entry)
        entries.append({**entry, "stored": "observations/" + relative, "group": "observations"})
        material.append(("observations/" + relative, data))
    if _identity(root, plan, plan_path) != before or _files(root, observations_path) != observation_names:
        raise ValueError("Capture evidence changed during sealing")
    _receipt(_json(dict(material)["observations/run.json"]), before)
    for entry in observations:
        if _entry(entry["path"], _path(root, observations_path + "/" + entry["path"]).read_bytes()) != entry:
            raise ValueError("Observation changed during sealing: " + entry["path"])
    manifest = {"format": FORMAT, "status": "candidate", "plan_path": plan_path, "plan": plan,
                "observations_path": observations_path, "identity": before, "observations": observations,
                "files": entries, "runtime_evidence": "historical_capture_attestation"}
    bundle = _new_directory(root, target)
    for stored, data in material:
        _write(bundle, stored, data)
    _write(bundle, "manifest.json", _bytes(manifest))
    return inspect(bundle)


def _manifest(bundle):
    data = _path(bundle, "manifest.json").read_bytes()
    manifest = _json(data)
    keys = {"format", "status", "plan_path", "plan", "observations_path", "identity", "observations",
            "files", "runtime_evidence"}
    if (set(manifest) != keys or manifest["format"] != FORMAT or manifest["status"] != "candidate"
            or manifest["runtime_evidence"] != "historical_capture_attestation"):
        raise ValueError("Unsupported candidate manifest")
    _plan(manifest["plan"])
    entries = [{**e, "stored": group + "/" + e["path"], "group": group}
               for group in ("inputs", "runtime") for e in manifest["identity"][group]]
    entries += [{**e, "stored": "observations/" + e["path"], "group": "observations"}
                for e in manifest["observations"]]
    if manifest["files"] != entries:
        raise ValueError("Manifest inventory differs from input/runtime/observation identities")
    expected = {"manifest.json"}
    for entry in manifest["files"]:
        stored = entry["stored"]
        if stored in expected or not stored.startswith(("inputs/", "runtime/", "observations/")):
            raise ValueError("Duplicate or invalid stored evidence path: " + stored)
        expected.add(stored)
        actual = _path(bundle, stored).read_bytes()
        if len(actual) != entry["bytes"] or hashlib.sha256(actual).hexdigest() != entry["sha256"]:
            raise ValueError("Historical evidence differs: " + stored)
    actual = set(_files(bundle.parent, bundle.name))
    actual = {Path(name).relative_to(bundle.name).as_posix() for name in actual}
    if "publication.json" in actual:
        publication = _json(_path(bundle, "publication.json").read_bytes())
        approval_data = _path(bundle, "approval.json").read_bytes()
        if (set(publication) != {"approval", "approval_file", "candidate"}
                or publication["approval"] != _json(approval_data)
                or _entry(publication["approval_file"]["path"], approval_data) != publication["approval_file"]):
            raise ValueError("Publication receipt differs from original approval bytes")
        _name(publication["candidate"])
        _approval(publication["approval"], hashlib.sha256(data).hexdigest())
        expected.update(("approval.json", "publication.json"))
    if actual != expected:
        raise ValueError("Historical evidence file set differs")
    plan_entry = next(e for e in manifest["identity"]["inputs"] if e["role"] == "plan")
    if _json(_path(bundle, "inputs/" + plan_entry["path"]).read_bytes()) != manifest["plan"]:
        raise ValueError("Stored plan differs from manifest")
    _receipt(_json(_path(bundle, "observations/run.json").read_bytes()), manifest["identity"])
    return manifest, hashlib.sha256(data).hexdigest()


def inspect(bundle, root=None):
    """Verify history; optionally check live capture inputs/outputs. Live binary changes are reported separately."""
    bundle = Path(bundle).absolute()
    manifest, digest = _manifest(bundle)
    result = {"manifest_sha256": digest, "historical_evidence_valid": True,
              "runtime_evidence": "historical_capture_attestation", "capture_matches": None}
    if root is not None:
        try:
            current = _identity(Path(root).absolute(), manifest["plan"], manifest["plan_path"], False)
            inputs = _compare(manifest["identity"]["inputs"], current["inputs"])
            names = _files(Path(root).absolute(), manifest["observations_path"])
            outputs = [_entry(Path(name).relative_to(manifest["observations_path"]).as_posix(),
                              _path(root, name).read_bytes()) for name in names]
            observations = _compare(manifest["observations"], outputs)
            result.update(inputs=inputs, observations=observations,
                          capture_matches=not _different(inputs) and not _different(observations))
        except (OSError, ValueError) as error:
            result.update(capture_matches=False, live_error=str(error))
        try:
            runtime = [_entry(name, _path(root, name).read_bytes(), slot=slot)
                       for slot, name in sorted(manifest["plan"]["runtime"].items())]
            result["current_runtime_matches"] = not _different(_compare(
                manifest["identity"]["runtime"], runtime, "slot"))
        except (OSError, ValueError) as error:
            result.update(current_runtime_matches=False, current_runtime_error=str(error))
    return result


def publish(root, candidate, target, approval_path):
    """Copy byte-identical history to an explicitly approved new directory; preserve candidate and approval."""
    root = Path(root).absolute()
    bundle = _path(root, candidate)
    manifest, digest = _manifest(bundle)
    approval_data = _path(root, approval_path).read_bytes()
    approval = _json(approval_data)
    _approval(approval, digest, target)
    destination = _path(root, target)
    if bundle == destination or bundle in destination.parents or destination in bundle.parents:
        raise ValueError("Published directory must be separate from the candidate")
    if (bundle / "publication.json").exists():
        raise ValueError("Publish the original candidate, not an existing publication")
    material = [("manifest.json", _path(bundle, "manifest.json").read_bytes())]
    material += [(e["stored"], _path(bundle, e["stored"]).read_bytes()) for e in manifest["files"]]
    if _manifest(bundle)[1] != digest:
        raise ValueError("Candidate changed during publication")
    destination = _new_directory(root, target)
    for name, data in material:
        _write(destination, name, data)
    publication = {"approval": approval, "approval_file": _entry(approval_path, approval_data),
                   "candidate": candidate}
    _write(destination, "approval.json", approval_data)
    _write(destination, "publication.json", _bytes(publication))
    return inspect(destination)

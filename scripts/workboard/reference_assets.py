"""Copy sealed reference assets once; validate existing destinations without overwriting or rebuilding."""
import hashlib
import os
import shutil
import uuid
from pathlib import Path

from .model import read_json, safe_path


COMMIT = "d45e7547f6daba2a9d94707ac30d85b2e60b59c8"


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def ordinary(path):
    info = path.lstat()
    if path.is_symlink() or getattr(info, "st_file_attributes", 0) & 0x400:
        raise ValueError("Reference asset cannot be a link: " + str(path))


def manifest_files(directory, kind, sdk):
    ordinary(directory)
    manifest_path = directory / "ORACLE.json"
    ordinary(manifest_path)
    manifest = read_json(manifest_path)
    if manifest["commit"] != COMMIT or manifest["sdk"] != sdk or manifest["detMathPatched"] != (kind == "patched"):
        raise ValueError("Wrong frozen reference identity: " + str(directory))
    if kind == "patched" and (not manifest.get("usableAsDifferentialReference")
                              or not manifest.get("mathPatchComplete") or manifest.get("blocking_remaining")):
        raise ValueError("Patched reference is not sealed for differential use")
    entries = {**manifest["source_files"], **manifest["outputs"]}
    if not manifest["source_files"] or "bin/NEngine.Core.dll" not in manifest["outputs"]:
        raise ValueError("Incomplete reference manifest")
    for name, expected in entries.items():
        if not safe_path(name) or not (name.startswith(("src/", "bin/")) or name == "export.tar"):
            raise ValueError("Unsafe reference manifest path: " + name)
        path = directory
        for part in Path(name).parts:
            path /= part
            ordinary(path)
        if digest(path) != expected:
            raise ValueError("Reference content differs: " + str(path))
    actual = set()
    for subtree in ("src", "bin"):
        base = directory / subtree
        ordinary(base)
        for parent, dirs, files in os.walk(base):
            # Build intermediates are not sealed reference inputs.
            if subtree == "src":
                dirs[:] = [d for d in dirs if d not in ("bin", "obj")]
            for name in dirs + files:
                ordinary(Path(parent) / name)
            actual.update((Path(parent) / name).relative_to(directory).as_posix() for name in files)
    if kind == "raw":
        actual.add("export.tar")
    if actual != set(entries):
        raise ValueError("Reference file set differs: " + str(directory))
    return {**entries, "ORACLE.json": digest(manifest_path)}


def prepare_references(source_root, target_root, sdk):
    source_root, target_root = Path(source_root), Path(target_root)
    manifests = {}
    source = source_root / "oracle"
    ordinary(source)
    for kind in ("raw", "patched"):
        manifests[kind] = manifest_files(source / kind, kind, sdk)
    if read_json(source / "patched/ORACLE.json")["raw_manifest_sha256"] != manifests["raw"]["ORACLE.json"]:
        raise ValueError("Patched reference is bound to a different raw manifest")
    target = target_root / "oracle"
    target.mkdir(exist_ok=True)
    ordinary(target)
    statuses = {}
    for kind, expected in manifests.items():
        destination = target / kind
        if destination.exists():
            if manifest_files(destination, kind, sdk) != expected:
                raise ValueError("Existing reference differs; preserve and investigate: " + str(destination))
            statuses[kind] = "verified_existing"
            continue
        staging = target_root / ".tools" / ("reference-copy-" + uuid.uuid4().hex)
        staging.mkdir(parents=True)
        for name in expected:
            out = staging / name
            out.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(source / kind / name, out)
        if manifest_files(staging, kind, sdk) != expected:
            raise ValueError("Reference changed during copy; staging preserved: " + str(staging))
        staging.rename(destination)
        statuses[kind] = "copied_and_verified"
    # Check source again so a concurrent rebuild cannot create a mixed seal.
    for kind, expected in manifests.items():
        if manifest_files(source / kind, kind, sdk) != expected:
            raise ValueError("Reference source changed during preparation")
    files = {"oracle/" + kind + "/" + name: value
             for kind, entries in manifests.items() for name, value in entries.items()}
    return {"status": statuses, "files": files, "source": str(source_root.resolve())}

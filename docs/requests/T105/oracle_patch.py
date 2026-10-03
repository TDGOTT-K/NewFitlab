"""Pinned, byte-preserving oracle patch plan; Roslyn supplies syntax spans, never legacy bodies."""
import argparse
import hashlib
import json
import subprocess
import tarfile
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path, PurePosixPath

COMMIT = "d45e7547f6daba2a9d94707ac30d85b2e60b59c8"
ARCHIVE = "83ae3c32fcb3df2ded2993e681d3ee59be80f9218dd8e9b74da14f0851a94e3a"
PREFIX = "global::NEngine.Kernel.Determinism."
ARITY = {"Exp": 1, "Log": 1, "Pow": 2, "Sin": 1, "Cos": 1, "Atan2": 2, "Acos": 1, "Atan": 1, "Asinh": 1}
BASIC = {"Abs", "Max", "Min", "Sqrt", "Clamp", "Round", "Ceiling", "Floor", "Sign", "Truncate",
         "CopySign", "ScaleB", "IEEERemainder", "BitIncrement", "BitDecrement", "PI", "E", "Tau"}
MATH = {
    "DetMath.cs": "04fa0c52053b7ff96b81af695bb409faa5fa7554d10d97557026dbdec0fe408f",
    "DetMath.Exp.cs": "c2ac375dcf9226afc9c2bd7ca7a002f3ff73d3695ff92b076e91c2e3e72b89eb",
    "DetMath.Log.cs": "84f273f45431f46759a8d37cbc49c1ef0ba53573abc65547d21f6bda507e2cb0",
    "DetMath.Pow.cs": "e537e07cc97b2ef0541fc110b94edf8c0ccf49baeb5dbe7f035536a8693488f2",
    "StackingPenalty.cs": "b62d571bc8873aad52da6e3d4b760742c65de03c87d1ff72cf8070cffefb8901",
    "InverseTrig/DetMath.InverseTrig.cs": "e6050e0055a9c610fecdae7739f9d36baa91140ffc6fbf8baaa3d88c9adf762a",
    "Reduction/ArgumentReduction.Constants.cs": "9d05799a048d17f9b84c89be18f20ece05b376c7fe5b11cff71ed4640747a46b",
    "Reduction/ArgumentReduction.cs": "9d9792ea8a78b35b2c7d76cf07a03bbd8807958c102bfc604f7415613c45d168",
    "Reduction/ArgumentReduction.Large.cs": "26b4049abc09793ccc5ad74c59170b3aade142fbb11a79fda46f93c26a10a7a9",
    "Trigonometry/DetMath.Trig.cs": "0d1dacf343b6f86ac31aa66aee9644dd082f6e31649d968674ccdc8e7b6429e8",
    "Hyperbolic/DetMath.Asinh.cs": "9df3716d716bd6741f845d3471d251dabddebc0342ce43a9a5d692ed6887b213",
    "Hyperbolic/DetMath.Log1p.cs": "46ab1978cb4766380d0ac6725c5d4396df35b3f237218396278a19a5525454af",
}
HYPERBOLIC_COMMIT = "e39c86f108f11ee05f8ddc41ba467e0ec3dd3749"
HYPERBOLIC = {
    "Hyperbolic/DetMath.Asinh.cs": (1529, "8fa2572c15c9ad2af3e186aa778b76df92a0fea1"),
    "Hyperbolic/DetMath.Log1p.cs": (4023, "c6000bb7f9789a336313a7d312ad49d392c11978"),
}


def sha(data):
    return hashlib.sha256(data).hexdigest()


def run(*args):
    return subprocess.check_output(args, text=True, encoding="utf-8").strip()


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8"))


def write_json(path, value):
    path.write_text(json.dumps(value, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def safe_path(root, name):
    parts = PurePosixPath(name).parts
    if not parts or ".." in parts or PurePosixPath(name).is_absolute() or "\\" in name:
        raise ValueError("Noncanonical manifest path: " + name)
    path = root.joinpath(*parts)
    if not path.resolve().is_relative_to(root.resolve()):
        raise ValueError("Manifest path escapes its root: " + name)
    return path


def source_bytes(root):
    return {p.relative_to(root).as_posix(): p.read_bytes() for p in sorted((root / "src").rglob("*"))
            if p.is_file() and not {"bin", "obj"}.intersection(p.relative_to(root / "src").parts)}


def outputs(root):
    return {p.relative_to(root).as_posix(): sha(p.read_bytes()) for p in sorted((root / "bin").rglob("*"))
            if p.is_file()}


def frozen(raw):
    manifest = read_json(raw / "ORACLE.json")
    if manifest["commit"] != COMMIT or manifest["detMathPatched"] or manifest["sdk"] != "10.0.401":
        raise ValueError("Wrong raw oracle identity")
    if sha((raw / "export.tar").read_bytes()) != ARCHIVE:
        raise ValueError("Wrong frozen archive SHA256")
    with tarfile.open(raw / "export.tar") as archive:
        data = {}
        for entry in archive:
            if entry.isdir():
                continue
            if not entry.isfile():
                raise ValueError("Unexpected frozen archive entry")
            name = "src/" + entry.name
            safe_path(raw, name)
            if name in data:
                raise ValueError("Duplicate frozen archive entry")
            data[name] = archive.extractfile(entry).read()
    expected = {name: sha(value) for name, value in data.items()}
    if manifest["source_files"] != expected or source_bytes(raw) != data:
        raise ValueError("Raw sources differ from pinned frozen archive")
    actual_outputs = outputs(raw) | {"export.tar": ARCHIVE}
    if manifest["outputs"] != actual_outputs:
        raise ValueError("Raw oracle output set/hash changed")
    return manifest, data


def math_identities(root):
    sources = ["src/NEngine.Kernel/Determinism/" + relative for relative in MATH]
    def latest(source):
        return run("git", "-C", str(root), "log", "-1", "--format=%H", "--", source)
    with ThreadPoolExecutor(max_workers=4) as workers:
        commits = list(workers.map(latest, sources))
    for index, relative in enumerate(MATH):
        if relative in HYPERBOLIC:
            commits[index] = HYPERBOLIC_COMMIT
    references = [commit + ":" + source for commit, source in zip(commits, sources)]
    blobs = run("git", "-C", str(root), "rev-parse", *references).splitlines()
    if len(blobs) != len(sources):
        raise ValueError("Incomplete Git math source identities")
    return dict(zip(sources, zip(commits, blobs)))


def plan(args, raw_manifest, data):
    inventory = json.loads(run(args.dotnet, args.syntax, str(args.raw / "src/src/NEngine.Core")))
    syntax_dir = args.root / ".tools/T105-syntax"
    write_json(syntax_dir / "inventory.json", inventory)
    stack = inventory["stacking"]
    changes = {stack["path"]: [stack | {"method": "StackingPenalty",
                                      "replacement": PREFIX + "StackingPenalty.ForRank(rank)"}]}
    remaining, blockers = [], []
    for call in inventory["calls"]:
        if call["path"] == stack["path"] and stack["start"] <= call["start"] < stack["start"] + stack["length"]:
            continue
        method = call["method"]
        if call["receiver"] == "MathF" or method not in ARITY and method not in BASIC:
            blockers.append(call)
        elif method in ARITY:
            if call["arity"] != ARITY[method]:
                blockers.append(call)
            else:
                changes.setdefault(call["path"], []).append(call | {"replacement": PREFIX + "DetMath." + method})
        else:
            remaining.append(call)
    write_json(syntax_dir / "blockers.json", blockers)
    if blockers:
        raise ValueError("Unsupported Math calls/overloads; see .tools/T105-syntax/blockers.json")
    result = dict(data)
    patches = []
    for path, edits in sorted(changes.items()):
        name = "src/src/NEngine.Core/" + path
        before = data[name]
        after = before
        edits = sorted(edits, key=lambda e: e["start"])
        previous_end = 0
        for edit in edits:
            if edit["start"] < previous_end:
                raise ValueError("Overlapping syntax replacements")
            previous_end = edit["start"] + edit["length"]
            edit["original"] = before[edit["start"]:previous_end].decode("utf-8")
        for edit in reversed(edits):
            offset = edit["start"]
            after = after[:offset] + edit["replacement"].encode("utf-8") + after[offset + edit["length"]:]
        result[name] = after
        patches.append({"path": name, "before_sha256": sha(before), "after_sha256": sha(after),
                        "count": len(edits), "replacements": edits})
    copied = []
    identities = math_identities(args.root)
    for relative, expected in MATH.items():
        source = "src/NEngine.Kernel/Determinism/" + relative
        value = (args.root / source).read_bytes()
        if sha(value) != expected:
            raise ValueError("Unapproved math bytes: " + source)
        commit, blob = identities[source]
        if hashlib.sha1(b"blob " + str(len(value)).encode() + b"\0" + value).hexdigest() != blob:
            raise ValueError("Math bytes differ from their Git source blob")
        if relative in HYPERBOLIC and (len(value), blob) != HYPERBOLIC[relative]:
            raise ValueError("Wrong approved hyperbolic source identity")
        target = "src/src/NEngine.Core/DetMath/" + relative
        if target in result:
            raise ValueError("Frozen source collides with copied math")
        result[target] = value
        copied.append({"source": source, "destination": target, "bytes": len(value), "sha256": expected,
                       "source_commit": commit, "source_blob": blob})
    manifest = {"patchVersion": 2, "commit": COMMIT, "sdk": "10.0.401", "detMathPatched": True,
                "raw_manifest_sha256": sha((args.raw / "ORACLE.json").read_bytes()),
                "frozen_archive_sha256": ARCHIVE, "sourceRepository": raw_manifest["sourceRepository"],
                "scope": "Isolated Windows math patch; full EVE and cross-platform equivalence unverified",
                "mathPatchComplete": True, "usableAsDifferentialReference": True,
                "patches": patches, "copied_math": copied,
                "remaining_basic_math": remaining, "blocking_remaining": blockers,
                "source_files": {name: sha(value) for name, value in sorted(result.items())}, "outputs": {}}
    return manifest, result, inventory


def check(args, expected, data, check_outputs=True):
    existing = read_json(args.destination / "ORACLE.json")
    wanted = expected | {"outputs": existing["outputs"]}
    if existing != wanted or source_bytes(args.destination) != data:
        raise ValueError("Patched identity/source set/hash changed; refusing to overwrite")
    required = {"bin/NEngine.Core.dll", "bin/NEngine.Core.deps.json"}
    if args.require_outputs and not required.issubset(existing["outputs"]):
        raise ValueError("Patched outputs have not been built/sealed")
    if check_outputs and existing["outputs"]:
        if existing["outputs"] != outputs(args.destination):
            raise ValueError("Patched output set/hash changed; refusing to overwrite")
    return existing


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("action", choices=["inventory", "apply", "check", "seal"])
    for name in ("root", "raw", "destination", "dotnet", "syntax"):
        parser.add_argument("--" + name, required=True, type=Path)
    parser.add_argument("--require-outputs", action="store_true")
    args = parser.parse_args()
    args.root, args.raw, args.destination = args.root.resolve(), args.raw.resolve(), args.destination.resolve()
    if not any(args.destination.is_relative_to(args.root / p) for p in ("oracle", ".tools")):
        raise ValueError("Destination must be an isolated workspace oracle/.tools child")
    if (args.destination == args.root / "oracle" or args.destination == args.root / ".tools" or
            args.destination.is_relative_to(args.raw) or args.raw.is_relative_to(args.destination)):
        raise ValueError("Destination overlaps original/broad asset directory")
    raw_manifest, data = frozen(args.raw)
    manifest, data, inventory = plan(args, raw_manifest, data)
    if args.action == "apply":
        if args.destination.exists():
            check(args, manifest, data)
        else:
            args.destination.mkdir(parents=True)
            for name, value in data.items():
                target = safe_path(args.destination, name)
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes(value)
            write_json(args.destination / "ORACLE.json", manifest)
            check(args, manifest, data)
    elif args.action == "check":
        check(args, manifest, data)
    elif args.action == "seal":
        existing = check(args, manifest, data, check_outputs=False)
        built = outputs(args.destination)
        if "bin/NEngine.Core.dll" not in built or "bin/NEngine.Core.deps.json" not in built:
            raise ValueError("Missing patched assembly/dependency metadata")
        existing["outputs"] = built
        write_json(args.destination / "ORACLE.json", existing)
        check(args, manifest, data)
    frozen(args.raw)
    if sha((args.raw / "ORACLE.json").read_bytes()) != manifest["raw_manifest_sha256"]:
        raise ValueError("Raw oracle manifest changed during patch check")
    if args.action != "inventory":
        check(args, manifest, data)
    print(json.dumps({"action": args.action, "detMathPatched": True,
                      "source_files": len(data), "patched_files": len(manifest["patches"]),
                      "replacements": sum(p["count"] for p in manifest["patches"]),
                      "copied_math": len(manifest["copied_math"]),
                      "math_tokens": dict(sorted(Counter(c["method"] for c in inventory["calls"]).items())),
                      "blocking_remaining": manifest["blocking_remaining"]}))


if __name__ == "__main__":
    main()

"""Capture explicit minima from unchanged frozen53ac CLI; never reimplement the SP formula.

--work must be a fresh retained directory. Build once from the pinned source, then use
--validate with that directory to compare the existing fixture without rewriting answers.
No account data, network, training-time or combat calls are made.
"""
import argparse
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[2]
COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
SOURCE = "src/NEngine.Core/Data/EveSkillPoints.cs"
IDS = (3300, 3408, 9955, 11015, 20127, 587, 2147483647)
FIXTURE = ROOT / "tests/fixtures/skill-points-v1/legacy.json"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--legacy-root", type=Path, required=True)
    parser.add_argument("--data", type=Path, required=True)
    parser.add_argument("--dotnet", type=Path, required=True)
    parser.add_argument("--work", type=Path, required=True)
    parser.add_argument("--validate", action="store_true")
    args = parser.parse_args()
    args.legacy_root = args.legacy_root.resolve()
    args.work = args.work.resolve()
    args.data = args.data.resolve()
    args.dotnet = args.dotnet.resolve()
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    env = dict(os.environ, DOTNET_ROOT=str(args.dotnet.parent))
    spec = importlib.util.spec_from_file_location("legacy_capture", Path(__file__).parent / "legacy/capture.py")
    native = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(native)
    args.commit = COMMIT
    if args.validate:
        args.cli = args.work / "build/bin/NEngine.Cli/release/NEngine.Cli.dll"
    else:
        args.work.mkdir(parents=True, exist_ok=False)
        args.cli = None
    cli, revision = native.build(args, args.dotnet, env, args.work)
    source = subprocess.check_output(["git", "show", f"{COMMIT}:{SOURCE}"], cwd=args.legacy_root)
    result = {"revision": revision, "sourcePath": SOURCE, "sourceSha256": hashlib.sha256(source).hexdigest(),
              "coreSha256": hashlib.sha256((cli.parent / "NEngine.Core.dll").read_bytes()).hexdigest(),
              "dataBuild": lock["buildNumber"], "dataSourceSha256": lock["sha256"], "levels": []}
    for level in range(6):
        query = {"buildNumber": lock["buildNumber"], "skills": {str(i): level for i in IDS}}
        path = args.work / f"level{level}-query.json"
        if not args.validate:
            path.write_text(json.dumps(query), encoding="utf-8")
        elif json.loads(path.read_text(encoding="utf-8")) != query:
            raise ValueError("Retained native query changed")
        raw = native.run([str(args.dotnet), str(cli), "sde-skill-points", "--data", str(args.data),
                          "--query", str(path)], args.legacy_root, env)
        response = json.loads(raw)
        if response["source"]["buildNumber"] != lock["buildNumber"] \
                or response["source"]["archiveHash"] != lock["sha256"]:
            raise ValueError("Frozen CLI data is not the pinned SDE")
        if response["ruleVersion"] != "skill-level-sp-v1":
            raise ValueError("Unexpected native rule")
        if not args.validate:
            (args.work / f"level{level}-raw.json").write_text(raw, encoding="utf-8")
        result["levels"].append(response)
    if args.validate:
        if json.loads(FIXTURE.read_text(encoding="utf-8")) != result:
            raise ValueError("Frozen skill-point fixture differs")
    else:
        if FIXTURE.exists():
            raise ValueError("Refusing to overwrite an existing fixture; validate it instead")
        FIXTURE.parent.mkdir(parents=True, exist_ok=True)
        FIXTURE.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(f"Frozen53ac level0..5 skill-point {'validation' if args.validate else 'capture'} passed: {args.work}")


if __name__ == "__main__":
    main()

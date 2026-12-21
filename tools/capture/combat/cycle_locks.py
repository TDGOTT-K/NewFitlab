"""Capture #632 ordinary cycle/parallel lock evidence from the unchanged pinned runtime.

python tools/capture/combat/cycle_locks.py [--validate]
Ordinary cycle-end active/deactivating and independent auto-repeat are explicit reference gaps.
"""
import argparse
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import tempfile

ROOT = Path(__file__).resolve().parents[3]
spec = importlib.util.spec_from_file_location("legacy", Path(__file__).parents[1] / "legacy/capture.py")
legacy = importlib.util.module_from_spec(spec)
spec.loader.exec_module(legacy)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--validate", action="store_true")
    parser.add_argument("--work-root", type=Path, help="Directory for temporary build and capture diagnostics")
    args = parser.parse_args()
    args.legacy_root, args.commit, args.cli = legacy.LEGACY, legacy.FROZEN_COMMIT, None
    args.data = args.legacy_root / "artifacts/sde-mutation-index-002"
    work_root = args.work_root or args.legacy_root / "artifacts"
    work_root.mkdir(parents=True, exist_ok=True)
    work = Path(tempfile.mkdtemp(prefix="cycle-locks-", dir=work_root))
    print(f"Capture work: {work}", flush=True)
    dotnet = args.legacy_root / ".tools/dotnet/dotnet.exe"
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent), DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    cli, commit = legacy.build(args, dotnet, env, work)
    core = cli.parent / "NEngine.Core.dll"
    project = Path(__file__).parents[1] / "legacy-combat/legacy-combat.csproj"
    output = work / "adapter"
    legacy.run([str(dotnet), "build", str(project), "-c", "Release", "-m:1", f"-p:LegacyCore={core}",
                "--artifacts-path", str(output), "-p:UseSharedCompilation=false"], ROOT, env)
    adapter = output / "bin/legacy-combat/release/legacy-combat.dll"
    skills, _, _, _, _, _ = legacy.tables(args.data)
    manifest = legacy.read(args.data / "manifest.json")
    if manifest["source"]["buildNumber"] != 3503375:
        raise ValueError("Expected pinned SDE 3503375")
    for path in sorted((ROOT / "cases/combat/commands").glob("*.json")):
        config = legacy.read(path)
        participants = []
        for pilot in config["pilots"]:
            eft = work / (pilot["id"] + ".eft")
            eft.write_text(pilot["eft"], encoding="utf-8")
            imported = json.loads(legacy.run([str(dotnet), str(cli), "sde-eft-import", "--data", str(args.data),
                                             "--id", pilot["id"], "--text", str(eft)], ROOT, env))
            if imported["state"] != "converted":
                raise ValueError(imported["issues"])
            fit = imported["fit"]
            fit["skills"] = skills
            for item in fit["items"]:
                item["active"] = False
            participants.append({"id": pilot["id"], "team": pilot["id"], "fit": fit,
                                 "position": {"x": pilot.get("x", 0), "y": 0, "z": 0},
                                 "velocity": {"x": 0, "y": 0, "z": 0},
                                 "targetingPolicy": "scan-signature-community-v1", "lockDurationSeconds": None,
                                 "shieldFraction": 1, "armorFraction": pilot.get("armor", 1),
                                 "hullFraction": 1, "capacitorFraction": 1})
            participants[-1]["supplies"] = {}
        request = {"id": path.stem, "seed": 17, "horizonSeconds": 60, "participants": participants}
        setup = {"cycleLockProbe": True, "commands": config["commands"], "observeAtUs": config["observeAtUs"]}
        request_path, setup_path = work / "request.json", work / "setup.json"
        legacy.save(request_path, request)
        legacy.save(setup_path, setup)
        captured = json.loads(legacy.run([str(dotnet), str(adapter), str(args.data), str(request_path),
                                          str(setup_path)], ROOT, env))
        evidence = {"generator": {"version": commit, "data": "3503375",
                                  "sourceSha256": manifest["source"]["sha256"],
                                  "coreDllSha256": hashlib.sha256(core.read_bytes()).hexdigest()},
                    "config": config, "request": request, "setup": setup, "capture": captured,
                    "referenceGaps": config["referenceGaps"]}
        target = ROOT / "cases/ref/legacy/combat-raw" / (path.stem + ".json")
        if args.validate:
            previous = legacy.read(target)
            previous["generator"].pop("coreDllSha256")
            evidence["generator"].pop("coreDllSha256")
            if previous != evidence:
                raise ValueError(f"CAPTURE_CHANGED: {target}")
        else:
            legacy.save(target, evidence)
        print(f"{path.stem}: {len(captured['observations'])} unchanged-runtime observations", flush=True)


if __name__ == "__main__":
    main()

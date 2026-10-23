"""Capture #726's low-rack consumer boundary without exporting or changing references.

Link only unchanged frozen53ac assemblies. Inputs and complete native results (including
admission failures) remain diagnostic evidence until the actual consumer is established.
"""
import argparse
import gzip
import hashlib
import io
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import tarfile

ROOT = Path(__file__).resolve().parents[3]
spec = importlib.util.spec_from_file_location("legacy", ROOT / "tools/capture/legacy/capture.py")
legacy = importlib.util.module_from_spec(spec)
spec.loader.exec_module(legacy)


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def save(path, value):
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def collect(args):
    lock = legacy.read(ROOT / "data/source-lock.json")
    assert sha(args.sde) == lock["sha256"]
    manifest = legacy.read(args.data / "manifest.json")
    assert manifest["source"] == lock
    # The supplied build is owned by this capture and comes from this exact immutable archive.
    native = args.cli.parents[4]
    archive = subprocess.check_output(["git", "-C", str(args.legacy_root), "archive", "--format=tar",
        legacy.FROZEN_COMMIT, "src", "Directory.Build.props", "global.json", "NuGet.Config", "tests/fixtures"])
    assert (native / "source.tar").read_bytes() == archive
    with tarfile.open(fileobj=io.BytesIO(archive)) as stream:
        for member in stream.getmembers():
            if member.isfile():
                assert (native / "source" / member.name).read_bytes() == stream.extractfile(member).read()
    args.output.mkdir(parents=True, exist_ok=False)
    adapter = args.output / "adapter"
    env = dict(os.environ, DOTNET_ROOT=str(args.dotnet.parent), DOTNET_NOLOGO="1",
               DOTNET_CLI_TELEMETRY_OPTOUT="1")
    core = args.cli.with_name("NEngine.Core.dll")
    build = legacy.run([str(args.dotnet), "build", str(ROOT / "tools/capture/legacy-combat/legacy-combat.csproj"),
        "-c", "Release", "-m:1", f"-p:LegacyCore={core}", "--artifacts-path", str(adapter),
        "-p:UseSharedCompilation=false", "-nr:false"], ROOT, env)
    (args.output / "adapter-build.log").write_text(build, encoding="utf-8")
    executable = adapter / "bin/legacy-combat/release/legacy-combat.dll"
    skills = legacy.tables(args.data)[0]
    configs = legacy.read(args.config)
    save(args.output / "source-config.json", configs)
    for config in configs:
        directory = args.output / config["id"]
        directory.mkdir()
        participants = []
        for pilot in config["pilots"]:
            eft = directory / (pilot["id"] + ".eft")
            eft.write_text(pilot["eft"], encoding="utf-8")
            imported = legacy.run([str(args.dotnet), str(args.cli), "sde-eft-import", "--data", str(args.data),
                "--id", pilot["id"], "--text", str(eft)], ROOT, env)
            (directory / (pilot["id"] + ".import.json")).write_text(imported, encoding="utf-8")
            imported = json.loads(imported)
            assert imported["state"] == "converted", imported["issues"]
            fit = imported["fit"]
            fit["skills"] = skills
            for item in fit["items"]:
                item["id"] = pilot.get("moduleIds", {}).get(item["id"], item["id"])
                item["active"] = item["id"] not in pilot.get("onlineOnly", [])
            participant = {"id": pilot["id"], "team": pilot.get("team", pilot["id"]), "fit": fit,
                "position": {"x": pilot["x"], "y": 0, "z": 0}, "velocity": {"x": 0, "y": 0, "z": 0},
                "targetingPolicy": "scan-signature-community-v1", "shieldFraction": pilot["shield"],
                "lockDurationSeconds": None,
                "armorFraction": pilot["armor"], "hullFraction": pilot.get("hull", 1),
                "capacitorFraction": pilot.get("capacitor", 1),
                "supplies": {m["id"]: {"loaded": 100, "reserve": 0, "automaticReload": False}
                             for m in fit["items"] if m.get("chargeTypeId") is not None}}
            for key in ("moduleOverloadExperiment", "moduleThermalDamageExperiment", "commandBurstExperiment"):
                if key in pilot:
                    participant[key] = pilot[key]
            participants.append(participant)
        request = {"id": config["id"], "seed": config["seed"],
                   "horizonSeconds": config["observeAtUs"][-1] // 1000000, "participants": participants}
        setup = {"schemaVersion": 21, "lowCapacityAudit": True,
                 "locks": config["locks"], "observeAtUs": config["observeAtUs"],
                 "heatFits": {p["id"]: p["eft"] for p in config["pilots"]},
                 "sourceHeat": config["sourceHeat"], "heatCommands": config["heatCommands"],
                 "requiredBurnouts": []}
        save(directory / "request.json", request)
        save(directory / "setup.json", setup)
        result = subprocess.run([str(args.dotnet), str(executable), str(args.data),
            str(directory / "request.json"), str(directory / "setup.json")], cwd=ROOT, env=env,
            capture_output=True, timeout=300)
        # Preserve exact native stdout, including negative results; no reference projection or filtering.
        (directory / "stdout.json.gz").write_bytes(gzip.compress(result.stdout, mtime=0))
        (directory / "stderr.txt").write_bytes(result.stderr)
        save(directory / "identity.json", {"legacyCommit": legacy.FROZEN_COMMIT,
            "sourceArchiveSha256": hashlib.sha256(archive).hexdigest(), "cliSha256": sha(args.cli),
            "coreSha256": sha(core), "sdeSha256": lock["sha256"], "exitCode": result.returncode,
            "configSha256": sha(args.config), "requestSha256": sha(directory / "request.json"),
            "setupSha256": sha(directory / "setup.json"), "stdoutSha256": hashlib.sha256(result.stdout).hexdigest(),
            "adapterSha256": sha(executable), "collectorSha256": sha(Path(__file__))})
        print(config["id"], "native exit", result.returncode, "raw", directory, flush=True)
        if result.returncode == 0:
            captured = json.loads(result.stdout.decode("utf-8-sig"))
            print("burnouts", captured["burnouts"], "coverage", captured["coverageFailures"], flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--config", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--cli", type=Path, required=True)
    parser.add_argument("--data", type=Path, required=True)
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=legacy.LEGACY)
    parser.add_argument("--dotnet", type=Path, default=legacy.LEGACY / ".tools/dotnet/dotnet.exe")
    args = parser.parse_args()
    for key in ("config", "output", "cli", "data", "sde", "legacy_root", "dotnet"):
        setattr(args, key, getattr(args, key).resolve())
    collect(args)


if __name__ == "__main__":
    main()

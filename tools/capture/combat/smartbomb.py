"""Capture one native fitted effect-38 hull pulse using the unchanged frozen legacy engine."""
import argparse
import hashlib
import json
import os
from pathlib import Path

from capture import ROOT, legacy
from micro_jump import point

CASE = "combat-fitted-smartbomb"
ADAPTER = "tools/capture/legacy-combat/SmartbombCapture.cs"
POLICY = "native-smartbomb-point-radius-pulse-first-v1"


def capture(args, work):
    sdk = Path(os.environ["NENGINE_DOTNET_ROOT"])
    dotnet = sdk / "dotnet.exe"
    env = dict(os.environ, DOTNET_ROOT=str(sdk), DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    args.commit = legacy.FROZEN_COMMIT
    cli, commit = legacy.build(args, dotnet, env, work)
    core = cli.with_name("NEngine.Core.dll")
    out = work / "adapter"
    legacy.run([str(dotnet), "build", "tools/capture/legacy-combat/legacy-combat.csproj", "-c", "Release",
                "-m:1", f"-p:LegacyCore={core}", "--artifacts-path", str(out),
                "-p:UseSharedCompilation=false"], ROOT, env)
    source = legacy.read(ROOT / "data/source-lock.json")
    manifest = legacy.read(args.data / "manifest.json")
    if manifest["source"]["sha256"] != source["sha256"]:
        raise ValueError("Pinned SDE required")
    config = legacy.read(ROOT / f"cases/combat/commands/{CASE}.json")
    skills = legacy.tables(args.data)[0]
    participants = []
    for ship, x in config["positions"].items():
        pilot = ship == "pilot"
        items = [dict(id="pulse", typeId=config["moduleTypeId"], slotIndex=0)] if pilot else []
        fit = dict(id=ship, buildNumber=source["buildNumber"], shipTypeId=config["shipTypeId"],
                   omittedSkills="untrained", skills=skills, items=items)
        participant = dict(id=ship, team=ship, fit=fit, velocity=point(), position=point(x),
                           lockDurationSeconds=1, shieldFraction=1, armorFraction=1, hullFraction=1,
                           capacitorFraction=1, supplies={})
        if pilot:
            participant["smartbombPolicy"] = POLICY
        participants.append(participant)
    times = config["observeAtUs"]
    request = dict(id=CASE, seed=config["seed"], horizonSeconds=1 + times[-1] // 1_000_000,
                   participants=participants)
    setup = dict(smartbombProbe=True, observeAtUs=times, commands=[
        dict(ship="pilot", timeUs=config["activateAtUs"], kind="ActivateAbility", module="pulse")])
    request_path, setup_path = work / "request.json", work / "setup.json"
    legacy.save(request_path, request)
    legacy.save(setup_path, setup)
    adapter = out / "bin/legacy-combat/release/legacy-combat.dll"
    output = legacy.run([str(dotnet), str(adapter), str(args.data), str(request_path), str(setup_path)], ROOT, env)
    generator = dict(tool="legacy", version=commit, data=str(source["buildNumber"]), sourceSha256=source["sha256"],
                     adapter=ADAPTER, coreDllSha256=hashlib.sha256(core.read_bytes()).hexdigest())
    return dict(generator=generator, config=config, request=request, setup=setup, capture=json.loads(output))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--legacy-root", type=Path, default=legacy.LEGACY)
    parser.add_argument("--data", type=Path, required=True)
    parser.add_argument("--work", type=Path, required=True)
    parser.add_argument("--cli", type=Path, help="Reuse an unchanged frozen53ac CLI build")
    parser.add_argument("--validate", action="store_true")
    args = parser.parse_args()
    work = args.work.resolve()
    work.mkdir(parents=True)
    actual = capture(args, work)
    destination = ROOT / f"cases/ref/legacy/combat-raw/{CASE}.json"
    if args.validate:
        retained = legacy.read(destination)
        for value in (actual, retained):
            del value["generator"]["coreDllSha256"]
        if actual != retained:
            raise ValueError(f"CAPTURE_CHANGED: {destination}")
    else:
        destination.write_text(json.dumps(actual, separators=(",", ":"), allow_nan=False) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()

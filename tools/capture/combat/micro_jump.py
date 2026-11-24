"""Capture the applicable fitted-drive controls from the unchanged frozen legacy engine."""
import argparse
import hashlib
import json
import os
from pathlib import Path

from capture import legacy, ROOT

CASE = "combat-fitted-micro-jump"
ADAPTER = "tools/capture/legacy-combat/MicroJumpCapture.cs"
POLICY = "native-ship-mjd-completion-heading-termination-cooldown-experiment-v1"


def point(x=0):
    return dict(x=x, y=0, z=0)


def capture(args, work):
    dotnet = Path(os.environ.get("NENGINE_DOTNET_ROOT", args.legacy_root / ".tools/dotnet")) / "dotnet.exe"
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent), DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    args.commit = legacy.FROZEN_COMMIT
    cli, commit = legacy.build(args, dotnet, env, work)
    core = cli.with_name("NEngine.Core.dll")
    adapter_project = ROOT / "tools/capture/legacy-combat/legacy-combat.csproj"
    adapter_out = work / "adapter"
    legacy.run([str(dotnet), "build", str(adapter_project), "-c", "Release", "-m:1",
                f"-p:LegacyCore={core}", "--artifacts-path", str(adapter_out),
                "-p:UseSharedCompilation=false"], ROOT, env)
    adapter = adapter_out / "bin/legacy-combat/release/legacy-combat.dll"
    skills = legacy.tables(args.data)[0]
    config = legacy.read(ROOT / f"cases/combat/commands/{CASE}.json")
    manifest = legacy.read(args.data / "manifest.json")
    expected = legacy.read(ROOT / "data/source-lock.json")
    if manifest["source"]["buildNumber"] != expected["buildNumber"] \
            or manifest["source"]["sha256"] != expected["sha256"]:
        raise ValueError("Pinned SDE required")
    controls = {}
    for name, eft in config["tackleEft"].items():
        directory = work / name
        directory.mkdir()
        participants = []
        for ship, text in (("pilot", config["pilotEft"]), ("tackle", eft)):
            eft_path = directory / f"{ship}.eft"
            eft_path.write_text(text, encoding="utf-8")
            imported = json.loads(legacy.run([str(dotnet), str(cli), "sde-eft-import", "--data", str(args.data),
                                             "--id", ship, "--text", str(eft_path)], ROOT, env))
            if imported["state"] != "converted":
                raise ValueError(imported["issues"])
            fit = imported["fit"]
            fit["skills"] = skills
            module, = fit["items"]
            module.update(id="drive" if ship == "pilot" else "point", active=False)
            participant = dict(id=ship, team=ship, fit=fit, velocity=point(),
                               position=point(0 if ship == "pilot" else config["tackleX"]),
                               lockDurationSeconds=1, shieldFraction=1, armorFraction=1,
                               hullFraction=1, capacitorFraction=1, supplies={})
            if ship == "pilot":
                participant["shipMicroJumpExperiment"] = dict(policy=POLICY, facing=dict(direction=point(1)))
            participants.append(participant)
        times = config["observeAtUs"]
        request = dict(id=CASE, seed=config["seed"], horizonSeconds=times[-1] // 1000000, participants=participants)
        setup = dict(microJumpProbe=True, observeAtUs=times, commands=[
            dict(ship="tackle", timeUs=config["tackleAtUs"], kind="ActivateAbility", module="point", target="pilot"),
            dict(ship="pilot", timeUs=config["activateAtUs"], kind="ActivateAbility", module="drive")])
        request_path, setup_path = directory / "request.json", directory / "setup.json"
        legacy.save(request_path, request)
        legacy.save(setup_path, setup)
        raw = legacy.run([str(dotnet), str(adapter), str(args.data), str(request_path), str(setup_path)], ROOT, env)
        controls[name] = dict(request=request, setup=setup, capture=json.loads(raw))
    generator = dict(tool="legacy", version=commit, data="3503375", sourceSha256=expected["sha256"],
                     adapter=ADAPTER, coreDllSha256=hashlib.sha256(core.read_bytes()).hexdigest())
    return dict(generator=generator, config=config, controls=controls)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--legacy-root", type=Path, default=legacy.LEGACY)
    parser.add_argument("--data", type=Path)
    parser.add_argument("--work", type=Path, required=True)
    parser.add_argument("--cli", type=Path, help="Reuse an unchanged frozen53ac CLI build")
    parser.add_argument("--validate", action="store_true")
    args = parser.parse_args()
    args.data = args.data or args.legacy_root / "artifacts/sde-mutation-index-002"
    work = args.work.resolve()
    work.mkdir(parents=True)
    actual = capture(args, work)
    destination = ROOT / f"cases/ref/legacy/combat-raw/{CASE}.json"
    if args.validate:
        retained = legacy.read(destination)
        # Frozen builds embed their build path. Compare all input and capture values exactly.
        for value in (actual, retained):
            del value["generator"]["coreDllSha256"]
        if actual != retained:
            raise ValueError(f"CAPTURE_CHANGED: {destination}")
    else:
        destination.write_text(json.dumps(actual, separators=(",", ":"), allow_nan=False) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()

"""Capture combat fixtures from the unchanged frozen legacy assembler and simulation.

python tools/capture/combat/capture.py [--validate]
Builds the pinned legacy source via the existing capture utility; raw evidence is committed per scenario.
--warp-travel --validate checks retained provenance; add --native --work <fresh dir> to rebuild and recapture.
--retain-warp-evidence recovers intact original audits without changing existing observations.
No warpTo target/offset mapping or continuous trajectory is inferred from those observations.
Warp stages only read/write owned files; the finite task caller owns every SDK/native process.
"""
import argparse
import hashlib
import gzip
import importlib.util
import json
import os
from pathlib import Path
import tarfile
import tempfile

ROOT = Path(__file__).resolve().parents[3]
spec = importlib.util.spec_from_file_location("legacy_capture", Path(__file__).parents[1] / "legacy/capture.py")
legacy = importlib.util.module_from_spec(spec)
spec.loader.exec_module(legacy)
heat_spec = importlib.util.spec_from_file_location("heat_projection", Path(__file__).with_name("heat_projection.py"))
heat_projection = importlib.util.module_from_spec(heat_spec)
heat_spec.loader.exec_module(heat_projection)
warp_spec = importlib.util.spec_from_file_location("warp_provenance", Path(__file__).with_name("warp_provenance.py"))
warp_provenance = importlib.util.module_from_spec(warp_spec)
warp_spec.loader.exec_module(warp_provenance)


def digest(value):
    return hashlib.sha256(value).hexdigest()


def write(path, value, validate, compact=False):
    if validate:
        previous = json.loads(gzip.decompress(path.read_bytes())) if path.suffix == ".gz" else legacy.read(path)
        if "generator" in value:
            # Legacy embeds build-path information: fresh builds have different DLL bytes.
            # Keep the original binary fingerprint; require the same pinned source and captured answers.
            previous["generator"].pop("coreDllSha256")
            value["generator"].pop("coreDllSha256")
        if previous != value:
            raise ValueError(f"CAPTURE_CHANGED: {path}")
    elif compact:
        # New schema21 retains every raw value without millions of indentation-only diff lines.
        path.write_text(json.dumps(value, separators=(",", ":")) + "\n", encoding="utf-8")
    else:
        if path.suffix == ".gz":
            path.write_bytes(gzip.compress(json.dumps(value, ensure_ascii=False).encode(), mtime=0))
        else:
            legacy.save(path, value)


def offline_extract(work, configs):
    # The supervised caller produces both archives from pinned Git objects, never a fetch.
    for name in ("source", "helper"):
        destination = work / name
        destination.mkdir()
        with tarfile.open(work / f"{name}.tar") as stream:
            for member in stream.getmembers():
                if not (destination / member.name).resolve().is_relative_to(destination):
                    raise ValueError("SOURCE_ARCHIVE: unexpected path")
                if not (member.isfile() or member.isdir()):
                    raise ValueError("SOURCE_ARCHIVE: unexpected link")
            stream.extractall(destination)
    for config in configs:
        directory = work / config["id"]
        directory.mkdir()
        for pilot in config["pilots"]:
            (directory / f"{pilot['id']}.eft").write_text(pilot["eft"], encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--legacy-root", type=Path, default=legacy.LEGACY)
    parser.add_argument("--data", type=Path)
    parser.add_argument("--cli", type=Path, help="Reuse an unchanged frozen53ac CLI build")
    parser.add_argument("--output", type=Path, help="Collector export root (defaults to repo or offline work/export)")
    parser.add_argument("--validate", action="store_true")
    parser.add_argument("--native", action="store_true", help="Warp validation: rebuild and recapture in fresh --work")
    parser.add_argument("--case", action="append", help="Capture only these scenario ids; repeatable")
    parser.add_argument("--warp-travel", action="store_true", help="Raw-only native warp audit; no reference export")
    parser.add_argument("--retain-warp-evidence", type=Path, help="Retain existing native audit observations")
    parser.add_argument("--drone-commands", action="store_true",
                        help="Opt in to the schema-19 runtime drone evidence batch")
<<<<<<< HEAD
    parser.add_argument("--drone-orbit", action="store_true",
                        help="Capture the separate schema-21 native ReturnDrone evidence family")
=======
    parser.add_argument("--carrier-loss", action="store_true",
                        help="Opt in to schema-21 carrier destruction controls (unchanged runtime)")
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
    parser.add_argument("--heat-commands", action="store_true",
                        help="Opt in to schema-20 paid runtime heat command evidence")
    parser.add_argument("--source-heat", action="store_true", help="New non-turret/passive-neighbour inputs only")
    parser.add_argument("--source-burnout", action="store_true", help="New source-family lifecycle controls")
    parser.add_argument("--offline-stage", choices=("extract", "requests", "audit", "export"),
                        help="File-only stage; no child process or implicit restore")
    parser.add_argument("--work", type=Path, help="Fresh owned U containing archives, native receipts and outputs")
    args = parser.parse_args()
<<<<<<< HEAD
    args.source_heat |= args.source_burnout
    args.heat_commands |= args.source_heat
    if sum((args.warp_travel, args.drone_commands, args.drone_orbit, args.heat_commands)) > 1:
=======
    if sum((args.warp_travel, args.drone_commands, args.heat_commands, args.carrier_loss)) > 1:
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
        parser.error("Warp, drone and heat batches are separate opt-in entrypoints")
    if args.native and (not args.warp_travel or not args.validate or args.work is None or args.offline_stage):
        parser.error("Native warp validation requires --warp-travel --validate --work <fresh directory>")
    if args.validate and args.retain_warp_evidence:
        parser.error("Validation never retains or overwrites evidence")
    if args.retain_warp_evidence and args.offline_stage != "audit":
        parser.error("Retaining warp evidence requires the file-only audit stage")
    offline = args.offline_stage is not None
    retained_check = args.warp_travel and args.validate and not offline
<<<<<<< HEAD
    if not retained_check and ((args.warp_travel or args.heat_commands
                               or args.drone_orbit and args.offline_stage == "export") != offline
=======
    if not retained_check and ((args.warp_travel or args.heat_commands or args.carrier_loss and offline) != offline
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
                              or (offline and (args.work is None or not args.case))):
        parser.error("Offline capture requires --work and explicit --case inputs")
    if args.offline_stage == "audit" and not args.warp_travel:
        parser.error("Audit stage requires warp inputs")
<<<<<<< HEAD
    if args.offline_stage == "export" and not (args.heat_commands or args.drone_orbit):
        parser.error("Export stage requires heat or drone orbit inputs")
    config_name = "warp_travel_scenarios.json" if args.warp_travel else \
        "drone_orbit_scenarios.json" if args.drone_orbit else \
=======
    if args.offline_stage == "export" and not (args.heat_commands or args.carrier_loss):
        parser.error("Export stage requires heat or carrier-loss inputs")
    config_name = "warp_travel_scenarios.json" if args.warp_travel else \
        "carrier_loss_scenarios.json" if args.carrier_loss else \
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
        "drone_scenarios.json" if args.drone_commands else \
        "source_heat_scenarios.json" if args.source_heat else \
        "heat_scenarios.json" if args.heat_commands else "scenarios.json"
    configs = legacy.read(Path(__file__).with_name(config_name))
    if args.source_burnout:
        configs = [json.loads(json.dumps(c).replace('"source"', '"gun1"')
                              .replace('module.source/', 'module.gun1/')) for c in configs
                   if c["id"].startswith("combat-heat-source-") and not c["id"].endswith("injector")]
        for config in configs:
            config["id"] += "-burnout"
            # Fixed native ThermalDamageTests entropy identity, not a seed search or a forced roll.
            config["seed"] = 4065
            config["observeAtUs"] = [0, 1000000, 2000000, 4000000, 8000000, 16000000,
                                     32000000, 60000000, 61000000, 62000000, 64000000]
            first = config["heatCommands"][:2]
            activate = dict(first[1], timeUs=60000000)
            config["heatCommands"] = first + [activate,
                dict(first[0], timeUs=61000000), dict(first[0], timeUs=62000000, overheated=False)]
            config["requiredBurnouts"] = [{"ship": "owner", "module": "gun1"}]
            config["pilots"][0]["moduleThermalDamageExperiment"]["initialModuleHitpoints"] = {"gun1": 0.1}
            if config["id"] == "combat-heat-source-missile-burnout":
                config["pilots"][1]["x"] = 14000  # Paid packet remains in flight after source burnout.
    if args.warp_travel and args.validate:
        warp_provenance.require_configs(configs)
    if args.case and (set(args.case) - {c["id"] for c in configs}
                      or (offline and len(args.case) != len(set(args.case)))):
        raise ValueError("Unknown or repeated combat case")
    configs = [c for c in configs if not args.case or c["id"] in args.case]
    args.commit = legacy.FROZEN_COMMIT
    args.data = args.data or args.legacy_root / "artifacts/sde-mutation-index-002"
    if retained_check:
        for config in configs:
            warp_provenance.validate(ROOT, config, legacy.read)
            print(f"{config['id']}: retained provenance validated; no pass credit", flush=True)
        if args.native:
            warp_provenance.native(ROOT, args.work.resolve(), configs, args.data.resolve(),
                                   args.legacy_root.resolve(), legacy)
        return
    work = args.work.resolve() if args.work else Path(tempfile.mkdtemp(
        prefix="c1-combat-", dir=args.legacy_root / "artifacts"))
    if args.work and not offline:
        work.mkdir(parents=True, exist_ok=False)
    if args.offline_stage == "extract":
        offline_extract(work, configs)
        return
    print(f"Raw capture: {work}", flush=True)
    dotnet = args.legacy_root / ".tools/dotnet/dotnet.exe"
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent), DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    cli, commit = (args.cli or work / "build/bin/NEngine.Cli/release/NEngine.Cli.dll",
                   legacy.FROZEN_COMMIT) if offline \
        else legacy.build(args, dotnet, env, work)
    if offline and args.cli:
        cli = args.cli.resolve()
    core = cli.parent / "NEngine.Core.dll"
    adapter_project = Path(__file__).parents[1] / "legacy-combat/legacy-combat.csproj"
    adapter_out = work / "adapter"
    if not offline:
        legacy.run([str(dotnet), "build", str(adapter_project), "-c", "Release", "-m:1",
                    f"-p:LegacyCore={core}", "--artifacts-path", str(adapter_out),
                    "-p:UseSharedCompilation=false"], ROOT, env)
    adapter = adapter_out / "bin/legacy-combat/release/legacy-combat.dll"
    skills = legacy.tables(args.data)[0] if args.offline_stage not in ("audit", "export") else None
    manifest = legacy.read(args.data / "manifest.json")
    if manifest["source"]["buildNumber"] != 3503375:
        raise ValueError("Expected pinned SDE 3503375")
    for config in configs:
        case_id = config["id"]
        directory = work / case_id
        if args.offline_stage == "audit":
            if (args.retain_warp_evidence
                    and args.retain_warp_evidence.resolve() != ROOT / "cases/ref/legacy/warp-travel"):
                raise ValueError("Original warp evidence must bind the existing retained reference path")
            warp_provenance.audit(config, directory, core, manifest, ROOT, legacy,
                                  retain=args.retain_warp_evidence is not None, check=args.validate)
            continue  # Raw-only: never reaches combat case/reference construction below.
        if args.offline_stage == "export":
            output = args.output or (ROOT if args.drone_orbit else work / "export")
            export(config, legacy.read(directory / "request.json"), legacy.read(directory / "setup.json"),
                   directory, core, commit, manifest, args, output)
            continue
        if not offline:
            directory.mkdir()
        participants = []
        for pilot in config["pilots"]:
            text = directory / f"{pilot['id']}.eft"
            if offline:
                imported = legacy.read(directory / f"{pilot['id']}.import.json")
            else:
                text.write_text(pilot["eft"], encoding="utf-8")
                imported = json.loads(legacy.run([str(dotnet), str(cli), "sde-eft-import", "--data", str(args.data),
                                                 "--id", pilot["id"], "--text", str(text)], ROOT, env))
            if imported["state"] != "converted":
                raise ValueError(imported["issues"])
            fit = imported["fit"]
            fit["skills"] = skills
            for item in fit["items"]:
                item["id"] = pilot.get("moduleIds", {}).get(item["id"], item["id"])
                item["active"] = item["id"] not in pilot.get("onlineOnly", [])
            participants.append({"id": pilot["id"], "team": pilot.get("team", pilot["id"]), "fit": fit,
                                 "position": {"x": pilot["x"], "y": pilot.get("y", 0), "z": pilot.get("z", 0)},
                                 "velocity": pilot.get("velocity", {"x": 0, "y": 0, "z": 0}),
                                 "lockDurationSeconds": 1,
                                 "shieldFraction": pilot["shield"], "armorFraction": pilot["armor"],
                                 "hullFraction": pilot.get("hull", 1),
                                 "capacitorFraction": pilot.get("capacitor", 1),
                                 "supplies": {m["id"]: pilot.get("supply", {
                                     "loaded": 100, "reserve": 0, "automaticReload": False})
                                              for m in fit["items"] if m.get("chargeTypeId") is not None}})
            if config.get("schemaVersion") == 10 or "sourceHeat" in config:
                participants[-1]["lockDurationSeconds"] = None
                participants[-1]["targetingPolicy"] = "scan-signature-community-v1"
            if "capacitorInjectionPolicy" in pilot:
                participants[-1]["capacitorInjectionPolicy"] = pilot["capacitorInjectionPolicy"]
            if "droneExperiment" in pilot:
                participants[-1]["droneExperiment"] = pilot["droneExperiment"]
            if args.heat_commands:
                for key in ("moduleOverloadExperiment", "moduleThermalDamageExperiment"):
                    if key in pilot:
                        participants[-1][key] = pilot[key]
        times = config.get("observeAtUs", [0, 1000000, 4000000, 8000000, 12000000])
        horizon = max(1, (times[-1] + 999999) // 1000000)
        request = {"id": case_id, "seed": config.get("seed", 17),
                   "horizonSeconds": horizon, "participants": participants}
        if args.warp_travel:
            request["warpEntry"] = config["warpEntry"]
        request_path, setup_path = directory / "request.json", directory / "setup.json"
        legacy.save(request_path, request)
        setup = {"locks": config["locks"], "observeAtUs": times}
        if args.warp_travel:
            setup.update(warpTravelAudit=True, commands=config["commands"])
        version = config.get("schemaVersion", 1)
<<<<<<< HEAD
        if version == 19 or config.get("captureFamily") == "drone-return-orbit-v1":
=======
        if version in (19, 21):
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
            setup["schemaVersion"] = version
            if "captureFamily" in config:
                setup["captureFamily"] = config["captureFamily"]
            setup["droneFits"] = {p["id"]: p["eft"] for p in config["pilots"] if "droneExperiment" in p}
            setup["droneGroups"] = config["droneGroups"]
            setup["droneCommands"] = config["droneCommands"]
<<<<<<< HEAD
        if version == 20 or "sourceHeat" in config:
=======
        if version == 21:
            setup["commands"] = config["commands"]
            setup["inactiveAbilities"] = config["inactiveAbilities"]
        if version == 20:
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
            setup["schemaVersion"] = version
            setup["heatFits"] = {p["id"]: p["eft"] for p in config["pilots"]}
            setup["heatCommands"] = config["heatCommands"]
            setup["requiredBurnouts"] = config.get("requiredBurnouts", [])
            if version == 21:
                setup["sourceHeat"] = config["sourceHeat"]
        if version == 18:
            setup["schemaVersion"] = version
            setup["motionFits"] = {p["id"]: p["eft"] for p in config["pilots"]}
            setup["navigationCommands"] = config["navigationCommands"]
        if version == 17:
            setup["schemaVersion"] = version
            setup["reloadFits"] = {p["id"]: p["eft"] for p in config["pilots"]}
            setup["reloadCommands"] = config["reloadCommands"]
        if version == 16:
            setup["schemaVersion"] = version
            setup["remoteCapacitorFits"] = {p["id"]: p["eft"] for p in config["pilots"]}
            setup["energyTargets"] = config["energyTargets"]
        if version == 15:
            setup["schemaVersion"] = version
            setup["repairFits"] = {p["id"]: p["eft"] for p in config["pilots"]}
            setup["repairTargets"] = config["repairTargets"]
        if version == 14:
            setup["schemaVersion"] = version
            setup["painterFits"] = {p["id"]: p["eft"] for p in config["pilots"]}
            for key in ("stopAtUs", "stopShip", "stopModule"):
                setup[key] = config[key]
        if version == 13:
            setup["schemaVersion"] = version
            setup["webFits"] = {p["id"]: p["eft"] for p in config["pilots"]}
            for key in ("stopAtUs", "stopShip", "stopModule"):
                setup[key] = config[key]
        if version in (11, 12):
            setup["schemaVersion"] = version
            setup["warpFits" if version == 12 else "disruptionFits"] = {
                p["id"]: p["eft"] for p in config["pilots"]}
            setup["inactiveAbilities"] = config["inactiveAbilities"]
            for key in ("stopAtUs", "stopShip", "stopModule"):
                setup[key] = config[key]
        if version == 10:
            setup["schemaVersion"] = version
            setup["dampFits"] = {p["id"]: p["eft"] for p in config["pilots"]}
            setup["stopAtUs"] = config["stopAtUs"]
        if version == 9:
            setup["schemaVersion"] = version
            setup["ecmFits"] = {p["id"]: p["eft"] for p in config["pilots"]}
        if version == 8:
            setup["schemaVersion"] = version
            setup["injectionFits"] = {p["id"]: p["eft"] for p in config["pilots"]}
        if version == 7:
            setup["schemaVersion"] = version
            setup["nosFits"] = {p["id"]: p["eft"] for p in config["pilots"]}
        if version == 6:
            setup["schemaVersion"] = version
            setup["neutralizerFits"] = {p["id"]: p["eft"] for p in config["pilots"]}
        if version == 5:
            setup["schemaVersion"] = version
            setup["commands"] = config["commands"]
        if version == 4:
            setup["schemaVersion"] = version
            setup["recallAtUs"] = config["recallAtUs"]
            setup["droneFits"] = {p["id"]: p["eft"] for p in config["pilots"] if "droneExperiment" in p}
        if version == 2:
            setup["schemaVersion"] = version
            setup["motionFits"] = {p["id"]: p["eft"] for p in config["pilots"] if "velocity" in p}
        legacy.save(setup_path, setup)
        if offline:
            continue  # Requests stage consumes receipts only; native calls are directly supervised roots.
        raw = legacy.run([str(dotnet), str(adapter), str(args.data), str(request_path), str(setup_path)], ROOT, env)
        (directory / "raw.json").write_text(raw, encoding="utf-8")
        export(config, request, setup, directory, core, commit, manifest, args, args.output or ROOT)


def export(config, request, setup, directory, core, commit, manifest, args, output):
    case_id, version = config["id"], config.get("schemaVersion", 1)
    if "captureFamily" in config:
        # Routing metadata only; allows file-only export of the original unchanged native observations.
        setup["captureFamily"] = config["captureFamily"]
    captured = legacy.read(directory / "raw.json")
    heat = version == 20 or "sourceHeat" in config
    if heat and captured["coverageFailures"]:
        raise ValueError(f"HEAT_COVERAGE_MISSING: {captured['coverageFailures']}; "
                         f"retained {directory / 'raw.json'}")
    if heat:
        heat_projection.project(captured, setup)
    case = {"schemaVersion": version, "id": case_id, "group": config["group"],
            "ruleset": "eve-sde-3503375-combat-slice-v1", "partition": 0,
            "input": captured["input"], "observeAtUs": setup["observeAtUs"]}
    if "captureFamily" in config:
        case["captureFamily"] = config["captureFamily"]
    # Semantic JSON hash is stable across indentation and platform newline differences.
    case_hash = digest(json.dumps(case, sort_keys=True, separators=(",", ":")).encode())
    evidence = {"request": request, "setup": setup, "capture": captured}
<<<<<<< HEAD
    if "captureFamily" in config:
        evidence["config"] = config
=======
    if version == 21:
        evidence["sourceConfig"] = config
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
    evidence_hash = digest(json.dumps(evidence, sort_keys=True, separators=(",", ":")).encode())
    reference = {"case": case_id, "generator": {"tool": "legacy", "version": commit, "data": "3503375",
                 "coreDllSha256": digest(core.read_bytes()), "sourceSha256": manifest["source"]["sha256"],
                 "adapter": "tools/capture/legacy-combat/Program.cs",
                 "scenarioSha256": case_hash, "evidenceSha256": evidence_hash},
                 "items": {}, "stats": captured["stats"]}
    if not args.validate:
        (output / "cases/combat").mkdir(parents=True, exist_ok=True)
        (output / "cases/ref/legacy/combat-raw").mkdir(parents=True, exist_ok=True)
    target = ROOT if args.validate else output
    subdirectory = "commands/" if heat else ""
    if not args.validate:
        (output / f"cases/combat/{subdirectory}").mkdir(parents=True, exist_ok=True)
    write(target / f"cases/combat/{subdirectory}{case_id}.json", case, args.validate)
    write(target / f"cases/ref/legacy/{case_id}.json", reference, args.validate)
<<<<<<< HEAD
    write(target / f"cases/ref/legacy/combat-raw/{case_id}.json", evidence, args.validate,
          compact=version == 21 and heat)
=======
    suffix = ".json.gz" if version == 21 else ".json"
    write(target / f"cases/ref/legacy/combat-raw/{case_id}{suffix}", evidence, args.validate)
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
    print(f"{case_id}: {len(captured['stats'])} legacy observations; DLL {digest(core.read_bytes())}", flush=True)


if __name__ == "__main__":
    main()

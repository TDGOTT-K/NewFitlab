"""#158: pinned bearer/handler audit and real capture boundaries, never reference answers.

Run with the pinned Pyfa venv Python and --pyfa/--sde paths; --cli may reuse a frozen build.
Temporary route probes are not admitted controls. No cases/ref files or source engines are modified.
Decision6071721551 / current ARCHITECTURE12.1 step5 establishes no-static at medium confidence.
"""
import argparse
import ast
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[2]
COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
PYFA_SHA = "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944"
ORDINARY = (32993, 32994, 32995, 33571, 33572, 33573, 44110, 44260, 44261, 44262,
            44263, 44264, 44265, 44266, 44267, 44268, 44269, 44270, 44271, 44272,
            47264, 47302, 49991, 49992, 50138, 52219, 53343, 53461, 54564, 56745,
            56944, 57149, 57150, 60905, 60939, 63165, 71755, 73408, 74386, 76963)
FAMILIES = ((8, 500, True, ORDINARY), (8, 1976, True, (47300, 47301)),
            (8, 500, False, (24608, 74385)), (63, 976, True, (30221, 33569)))


def require(condition, message):
    if not condition:
        raise ValueError(message)


def sde_audit(path):
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    require(hashlib.sha256(path.read_bytes()).hexdigest() == lock["sha256"], "Pinned SDE identity")
    with zipfile.ZipFile(path) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, categories, dogma = (table(n) for n in
            ("dogmaEffects", "types", "groups", "categories", "typeDogma"))
    effect = effects[2413]
    require(not effect.get("modifierInfo") and not any("expression" in k.lower() for k in effect)
            and not any(k.endswith("AttributeID") for k in effect), "2413 gained static metadata")
    require((effect["name"], effect["effectCategoryID"], effect["isOffensive"], effect["guid"])
            == ("snowBallLaunching", 2, False, "effects.MissileDeployment"), "2413 identity")
    bearers = sorted(t for t, d in dogma.items() if any(e["effectID"] == 2413
                     for e in d.get("dogmaEffects", [])))
    require(bearers == sorted(t for _, _, _, family in FAMILIES for t in family), "Complete 46-bearer set")
    for category, group, published, family in FAMILIES:
        require(categories[category]["name"]["en"] in ("Charge", "Special Edition Assets"), "Category")
        for tid in family:
            require(types[tid]["published"] == published and types[tid]["groupID"] == group
                    and groups[group]["categoryID"] == category, f"{tid}: bearer category/publication")
            require({e["effectID"]: e["isDefault"] for e in dogma[tid]["dogmaEffects"]}
                    == {598: False, 2413: True}, f"{tid}: separate passive effect598")
            values = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
            require(values[204] == 1 and all(a not in values for a in (114, 116, 117)), "Explicit attributes")
        print("Complete bearer family:", category, group, published, family)
    require(effects[598]["modifierInfo"] == [{"domain": "otherID", "func": "ItemModifier",
            "modifiedAttributeID": 51, "modifyingAttributeID": 204, "operation": 4}], "Independent598")
    for tid, category, group, charge_group in ((19660, 7, 501, 500), (44109, 7, 501, 500),
                                              (47303, 66, 1974, 1976)):
        values = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        require(types[tid]["groupID"] == group and groups[group]["categoryID"] == category
                and values[604] == charge_group, "Actual launcher compatibility")
    print("Complete effect record:", json.dumps(effect, sort_keys=True))
    print("Independent598:", effects[598]["modifierInfo"])
    return types, bearers


def pyfa_audit(args, types, bearers):
    archive_path = args.pyfa.parent / "pyfa-v2.68.0.zip"
    require(hashlib.sha256(archive_path.read_bytes()).hexdigest() == PYFA_SHA, "Pinned Pyfa archive")
    with zipfile.ZipFile(archive_path) as archive:
        for entry in archive.infolist():
            if not entry.is_dir():
                relative = entry.filename.removeprefix("Pyfa-2.68.0/")
                require((args.pyfa / relative).read_bytes() == archive.read(entry), f"Modified Pyfa: {relative}")
    source = (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    require(not any(isinstance(n, ast.ClassDef) and n.name == "Effect2413" for n in ast.parse(source).body),
            "Pyfa now implements2413; reopen the static boundary")
    sys.path.insert(0, str(ROOT / "tools/capture/pyfa"))
    import capture
    capture.DB = args.pyfa.parent / "pyfa-venv/eve.db"
    capture.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.effects import BaseEffect
    from eos.saveddata.ship import Ship
    for tid in bearers:
        item = eos.db.getItem(tid)
        if item is None:
            require(not types[tid]["published"], f"{tid}: published bearer missing in Pyfa")
            print("Unpublished bearer omitted by Pyfa database:", tid)
            continue
        effect = item.effects["snowBallLaunching"]
        require(effect.handler is BaseEffect.handler and not effect.isImplemented, f"{tid}: actual dummy dispatch")
    for tid in ORDINARY:
        pair = []
        for state in ("online", "active"):
            case = {"eft": "[Rifter, festival audit]\nFestival Launcher," + types[tid]["name"]["en"],
                    "skills": "all5", "states": {"high:0": state}}
            _, paths, _ = capture.parse_fit(case)
            module = paths["high:0"]
            require(module.charge.ID == tid, "Retained actual festival charge")
            pair.append((dict(module.itemModifiedAttributes), dict(module.chargeModifiedAttributes)))
        require(pair[0] == pair[1], f"{tid}: Pyfa online/active values changed")
    try:
        capture.parse_fit({"eft": "[Astrahus, festival audit]\nStandup Large Festival Launcher,"
                           "Capsuleer Dawn Firework (Large)", "skills": "all5"})
    except ValueError as error:
        require("not under Ship category" in str(error), "Actual Upwell admission failure")
        print("Actual unchanged Pyfa structure rejection:", error)
    else:
        raise ValueError("Pyfa now admits Upwell; reopen capture scope")
    for tid in (16214, 35832):
        try:
            Ship(eos.db.getItem(tid))
        except ValueError as error:
            require("not under Ship category" in str(error), "Starbase/Upwell capture limitation")
            print("Actual Pyfa hull rejection:", tid, error)
        else:
            raise ValueError("Pyfa now admits structures; reopen capture scope")
    print("Unchanged Pyfa: available bearers use dummy; 40 admitted ordinary online/active pairs equal")


def legacy_audit(args):
    spec = importlib.util.spec_from_file_location("legacy_capture", ROOT / "tools/capture/legacy/capture.py")
    legacy = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(legacy)
    fitting = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                      f"{COMMIT}:src/NEngine.Core/Dogma/EveFitting.cs"]).decode("utf-8")
    require('ship.CategoryId != 6' in fitting and 'module.CategoryId != 7' in fitting
            and 'IMPERATIVE_EFFECT_ADAPTER_MISSING' in fitting, "Frozen admission/empty dispatch")
    matches = subprocess.run(["git", "-C", str(args.legacy_root), "grep", "-n", "-i", "-E",
                              "snowBallLaunching|Effect2413|eid==2413", COMMIT, "--", "src/NEngine.Core"],
                             capture_output=True)
    require(matches.returncode == 1, "Frozen static handler search changed")
    artifacts = ROOT / "artifacts"
    artifacts.mkdir(exist_ok=True)
    work = Path(tempfile.mkdtemp(prefix="snowball-audit-", dir=artifacts))
    dotnet = args.legacy_root / ".tools/dotnet/dotnet.exe"
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent), DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    args.commit = COMMIT
    cli, commit = legacy.build(args, dotnet, env, work)
    require(commit == COMMIT, "Frozen legacy commit")
    manifest = legacy.read(args.data / "manifest.json")
    lock = legacy.read(ROOT / "data/source-lock.json")
    require(manifest["source"]["sha256"] == lock["sha256"], "Legacy pinned SDE")
    print("Actual Core DLL SHA256:", hashlib.sha256((cli.parent / "NEngine.Core.dll").read_bytes()).hexdigest())
    args.reuse_capture, args.tactical_modes = None, {}
    args.warp_speed = args.cargo_capacity = args.lock_times = args.preserve_stats_from = False
    args.output = work / "references"
    args.output.mkdir()
    tables = legacy.tables(args.data)
    for name, hull, item, state, expected in (
            ("ordinary-online", "Rifter", "Festival Launcher,Sodium Firework", "online", "SDE_ATTRIBUTE_MISSING"),
            ("ordinary-active", "Rifter", "Festival Launcher,Sodium Firework", "active", "SDE_ATTRIBUTE_MISSING"),
            ("upwell-active", "Astrahus", "Standup Large Festival Launcher,Capsuleer Dawn Firework (Large)",
             "active", "EFT_REJECTED"),
            ("upwell-crimson", "Astrahus", "Standup Large Festival Launcher,Crimson Helix Firework (Large)",
             "active", "EFT_REJECTED"),
            ("starbase", "Amarr Control Tower", "", "online", "EFT_REJECTED")):
        path = work / (name + ".json")
        legacy.save(path, {"id": name, "eft": f"[{hull}, festival audit]\n{item}", "skills": "all5",
                           "states": {"high:0": state}})
        try:
            legacy.capture(path, args, cli, dotnet, env, work, {}, tables)
        except (ValueError, RuntimeError) as error:
            require(expected in str(error), f"{name}: unexpected capture failure: {error}")
            if expected == "SDE_ATTRIBUTE_MISSING":
                require("33571 has no explicit attribute 114" in str(error), "Ordinary boundary")
            print("Actual unchanged legacy rejection:", name, error)
        else:
            raise ValueError("Legacy now captures this subset; reopen capture scope")
    require(not list(args.output.iterdir()), "No fabricated/partial legacy references")
    print("Raw route probes:", work, "; zero usable legacy references; no game/flight values inferred")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sde", type=Path, default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--legacy-root", type=Path, default=Path("D:/AI/GPT6/N号引擎-维护-0.201-r45"))
    parser.add_argument("--data", type=Path)
    parser.add_argument("--cli", type=Path)
    args = parser.parse_args()
    args.data = args.data or args.legacy_root / "artifacts/sde-mutation-index-002"
    types, bearers = sde_audit(args.sde)
    pyfa_audit(args, types, bearers)
    legacy_audit(args)


if __name__ == "__main__":
    main()

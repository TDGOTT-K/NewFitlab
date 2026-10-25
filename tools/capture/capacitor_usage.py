"""Capture initial-cycle own usage through unchanged pinned Pyfa APIs, never a replacement formula.

Uses the existing Pyfa bootstrap/parser and a caller-owned database copy. No existing references
are rewritten. --validate recaptures and compares the retained fixture without writing it.
"""
import argparse
import hashlib
import importlib.util
import json
from pathlib import Path
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[2]
REVISION = "075d5c4585b48de6401cb52f74c679c6f994cf19"
ARCHIVE_SHA = "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944"
FIXTURE = ROOT / "tests/fixtures/capacitor-usage-v1/pyfa.json"


def cases():
    def sample(name, hull, lines, states, level=5):
        return {"id": name, "eft": f"[{hull}, {name}]\n" + "\n".join(lines),
                "skills": {"default": level, "levels": {}}, "states": states}
    laser = ["Gatling Pulse Laser II, Multifrequency S"]
    for state in ("offline", "online", "active", "overload"):
        yield sample("laser-" + state, "Rifter", laser, {"high:0": state})
    for level in (0, 5):
        yield sample(f"hull-laser-{level}", "Tormentor", laser, {"high:0": "active"}, level)
        for name, line, path in (("repair", "Small Armor Repairer II", "low:0"),
                                 ("propulsion", "1MN Afterburner II", "med:0")):
            yield sample(f"{name}-{level}", "Rifter", [line], {path: "active"}, level)
    yield sample("laser-charge", "Tormentor", ["Gatling Pulse Laser II, Standard S"], {"high:0": "active"})
    yield sample("laser-rig", "Tormentor", laser + ["Small Energy Discharge Elutriation I"],
                 {"high:0": "active"})
    for name, line, path in (("repair", "Small Armor Repairer II", "low:0"),
                             ("propulsion", "1MN Afterburner II", "med:0")):
        yield sample(name + "-overload", "Rifter", [line], {path: "overload"})
    for name, line, path in (("projectile", "200mm AutoCannon II, Hail S", "high:0"),
                             ("nos", "Small Energy Nosferatu II", "high:0"),
                             ("transmitter", "Small Remote Capacitor Transmitter II", "high:0"),
                             ("injector", "Small Capacitor Booster II, Cap Booster 100", "med:0")):
        yield sample(name, "Rifter", [line], {path: "active"})
    yield sample("mixed", "Rifter", laser + ["200mm AutoCannon II, Hail S", "Small Armor Repairer II",
                 "1MN Afterburner II"], dict.fromkeys(("high:0", "high:1", "low:0", "med:0"), "active"))
    yield sample("empty", "Rifter", [], {})


def capture(args):
    archive_path = args.pyfa.parent / "pyfa-v2.68.0.zip"
    if hashlib.sha256(archive_path.read_bytes()).hexdigest() != ARCHIVE_SHA:
        raise ValueError("Pinned Pyfa archive hash mismatch")
    source_hashes = {}
    with zipfile.ZipFile(archive_path) as archive:
        for path in ("eos/saveddata/module.py", "eos/saveddata/fit.py", "eos/effects.py"):
            source = (args.pyfa / path).read_bytes()
            if source != archive.read("Pyfa-2.68.0/" + path):
                raise ValueError("Modified upstream source: " + path)
            source_hashes[path] = hashlib.sha256(source).hexdigest()
    sys.path.insert(0, str(Path(__file__).parent / "pyfa"))
    spec = importlib.util.spec_from_file_location("pyfa_capture", Path(__file__).parent / "pyfa/capture.py")
    native = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(native)
    native.DB = args.db
    native.bootstrap(args.pyfa, False, args.sde)
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    with zipfile.ZipFile(args.sde) as archive:
        dogma = {r["_key"]: r for r in map(json.loads, archive.open("typeDogma.jsonl"))}
        effects = {r["_key"]: r for r in map(json.loads, archive.open("dogmaEffects.jsonl"))}
    output = {"generator": "unchanged-pyfa-native-capUse", "revision": REVISION,
              "sourceArchiveSha256": ARCHIVE_SHA, "sources": source_hashes,
              "dataBuild": lock["buildNumber"], "dataSourceSha256": lock["sha256"], "samples": []}
    for case in cases():
        fit, paths, _, _ = native._parse_fit(case, args.sde)
        fit.calculateModifiedAttributes()
        request = {"schemaVersion": "fit-eval-v1", "hullTypeId": fit.ship.item.ID, "modules": [],
                   "drones": [], "implants": [], "boosters": [],
                   "skills": {"defaultLevel": case["skills"]["default"], "levels": {}}}
        modules = []
        for path, module in paths.items():
            if path == "ship":
                continue
            module.forceReload = False
            rack, index = path.split(":")
            state = case["states"].get(path, "online")
            row = {"rack": rack, "index": int(index), "typeId": module.item.ID, "state": state,
                   "chargeTypeId": module.charge.ID if module.charge is not None else None}
            request["modules"].append(row)
            defaults = [e["effectID"] for e in dogma[module.item.ID]["dogmaEffects"] if e["isDefault"]]
            effect = effects[defaults[0]] if len(defaults) == 1 else None
            cost_id = effect.get("dischargeAttributeID") if effect else None
            time_id = effect.get("durationAttributeID") if effect else None
            cost = module.getModifiedItemAttr("capacitorNeed")
            modules.append({"path": path, "effectId": defaults[0] if effect else None,
                            "dischargeAttributeId": cost_id, "durationAttributeId": time_id,
                            "nativeCapUse": module.capUse, "finalCapacitorNeed": cost,
                            "nativeRawCycleMilliseconds": module.rawCycleTime,
                            "nativeReactivationDelay": module.reactivationDelay})
        output["samples"].append({"id": case["id"], "request": request, "modules": modules})
    return output


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--validate", action="store_true")
    args = parser.parse_args()
    result = capture(args)
    if args.validate:
        if json.loads(FIXTURE.read_text(encoding="utf-8")) != result:
            raise ValueError("Retained native fixture differs from recapture")
    else:
        if FIXTURE.exists():
            raise ValueError("Use --validate; existing captures are never overwritten")
        FIXTURE.parent.mkdir(parents=True, exist_ok=True)
        FIXTURE.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"{len(result['samples'])} genuine Pyfa initial-cycle samples")


if __name__ == "__main__":
    main()

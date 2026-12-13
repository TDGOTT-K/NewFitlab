"""#923: new fitted drone-control-range controls read from unchanged pinned Pyfa extraAttributes.

Only deletion-free bootstrap/parser APIs run, with read-only gamedata and in-memory saveddata.
No reference formula, guessed range, missing-as-zero, old recapture or earlier answer rewrite.
"""
import argparse
import hashlib
import importlib.util
import json
from pathlib import Path
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[2]
FIXTURE = ROOT / "tests/fixtures/drone-control-range/pyfa.json"
REVISION = "075d5c4585b48de6401cb52f74c679c6f994cf19"


def load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def cases():
    for name, hull, lines, level, states, levels in (
            ("baseline", "Rifter", [], 0, {}, {}),
            ("skills", "Vexor", [], 5, {}, {}),
            ("explicit-skills", "Vexor", [], 0, {}, {"3437": 3, "23566": 2}),
            ("online", "Vexor", ["Drone Link Augmentor II"], 5, {"high:0": "online"}, {}),
            ("offline", "Vexor", ["Drone Link Augmentor II"], 5, {"high:0": "offline"}, {}),
            ("rig", "Vexor", ["Medium Drone Control Range Augmentor II"], 5, {}, {}),
            ("hull-skill", "Ishtar", [], 5, {}, {}),
            ("hull-role", "Griffin Navy Issue", ["Drone Link Augmentor II",
                "Small Drone Control Range Augmentor II"], 5, {}, {}),
            ("drone", "Astero", ["Hobgoblin II x1"], 5, {}, {}),
            ("structure", "Astrahus", [], 5, {}, {})):
        identifier = "drone-range-" + name
        yield {"id": identifier, "eft": f"[{hull}, {identifier}]\n" + "\n".join(lines),
               "skills": {"default": level, "levels": levels}, "states": states,
               "droneActive": {"drone:0": 1} if name == "drone" else {}}


def capture(args):
    audit = load("pyfa_source_audit", Path(__file__).with_name("pyfa_source_audit.py"))
    audit.verify(args.pyfa)
    sys.path.insert(0, str(Path(__file__).parent / "pyfa"))
    parser_path = Path(__file__).parent / "pyfa/capture.py"
    native = load("drone_range_native", parser_path)
    native.DB = args.db
    version = native.bootstrap(args.pyfa, False, args.sde, readonly=True)
    import eos.db
    from eos.gamedata import AttributeInfo
    definitions = eos.db.get_gamedata_session().query(AttributeInfo).all()
    ids = {a.name: a.ID for a in definitions}
    defaults = {a.ID: a.defaultValue for a in definitions}
    sde_attrs, known = native.load_sde(args.sde)
    with zipfile.ZipFile(args.sde) as archive:
        attributes = {r["_key"]: r for r in map(json.loads, archive.open("dogmaAttributes.jsonl"))}
        effects = {r["_key"]: r for r in map(json.loads, archive.open("dogmaEffects.jsonl"))
                   if r["_key"] in (504, 1084, 2000, 8102)}
    assert attributes[458]["name"] == "droneControlDistance" and attributes[458]["unitID"] == 1
    assert sde_attrs[1373][458] == attributes[458]["defaultValue"]
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    sources = ("eos/saveddata/ship.py", "eos/saveddata/citadel.py", "eos/saveddata/fit.py",
               "eos/effects.py", "graphs/calc.py", "graphs/data/fitDamageStats/calc/application.py")
    result = {"generator": {"tool": "pyfa", "version": version, "revision": REVISION,
                            "sourceArchiveSha256": audit.PYFA_SHA, "dataBuild": lock["buildNumber"],
                            "dataSourceSha256": lock["sha256"], "collectorSha256": digest(Path(__file__)),
                            "parserSha256": digest(parser_path),
                            "sources": {p: digest(args.pyfa / p) for p in sources}},
              "nativeExtraAttribute": "droneControlRange", "sourceAttributeId": 458, "unitId": 1,
              "declarations": {"attribute": attributes[458], "effects": effects}, "samples": []}
    for case in cases():
        fit, paths, input_types = native.parse_fit(case, args.sde)
        assert not native.mismatch(input_types, sde_attrs, known,
                                   (defaults, {a: d.get("defaultValue") for a, d in attributes.items()}))
        request = {"schemaVersion": "fit-eval-v1", "hullTypeId": fit.ship.item.ID, "modules": [],
                   "drones": [], "implants": [], "boosters": [],
                   "skills": {"defaultLevel": case["skills"]["default"], "levels": case["skills"]["levels"]}}
        source_values = {}
        for path, entity in paths.items():
            values = native.export_attrs(entity.itemModifiedAttributes, ids)
            source_values[path] = {a: v for a, v in values.items() if int(a) in (458, 459, 692, 2298)}
            if path == "ship":
                continue
            rack, index = path.split(":")
            if rack == "drone":
                request["drones"].append({"index": int(index), "typeId": entity.item.ID,
                                          "count": entity.amount, "active": entity.amountActive})
            else:
                request["modules"].append({"rack": rack, "index": int(index), "typeId": entity.item.ID,
                                           "state": case["states"].get(path, "online"), "chargeTypeId": None})
        value = fit.extraAttributes["droneControlRange"]
        if value is None:
            raise ValueError("Pinned native droneControlRange is genuinely unavailable")
        result["samples"].append({"id": case["id"], "input": case,
                                  "inputSha256": hashlib.sha256(case["eft"].encode("utf-8")).hexdigest(),
                                  "fit": request, "sourceValues": source_values,
                                  "stats": {"drone.control_range_m": float(value)}})
        print(f"Captured {case['id']}: {value} m from native extraAttributes")
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    args = parser.parse_args()
    if FIXTURE.exists():
        raise ValueError("Existing drone-range controls are preserved; no receipt-only recapture")
    result = capture(args)
    FIXTURE.parent.mkdir(parents=True, exist_ok=True)
    with FIXTURE.open("x", encoding="utf-8", newline="\n") as stream:
        stream.write(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n")


if __name__ == "__main__":
    main()

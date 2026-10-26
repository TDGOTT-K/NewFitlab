"""#912: fitted rocket controls from unchanged pinned Pyfa APIs and its native explosion scalar.

Only the existing collector's deletion-free bootstrap/parser functions run, never capture.main/build.
Gamedata is read-only, saveddata in memory; new-only output preserves every existing reference.
No range/flight, resistance, reload, whole-fit DPS or manually authored application answers.
--validate compares all inputs, upstream identities and outputs; collector hashes remain historical.
"""
import argparse
import ast
from functools import lru_cache
import hashlib
import importlib.util
import json
from pathlib import Path
import sys
import zipfile

spec = importlib.util.spec_from_file_location("pyfa_source_audit", Path(__file__).with_name("pyfa_source_audit.py"))
pyfa_source_audit = importlib.util.module_from_spec(spec)
spec.loader.exec_module(pyfa_source_audit)

ROOT = Path(__file__).resolve().parents[2]
REVISION = "075d5c4585b48de6401cb52f74c679c6f994cf19"
FIXTURE = ROOT / "tests/fixtures/missile-application-v2/pyfa.json"
APPLICATION = "graphs/data/fitDamageStats/calc/application.py"
TARGETS = ((10, 0), (400, 0), (10, 2000), (400, 2000), (40, 100))


def digest(value):
    return hashlib.sha256(value).hexdigest()


def cases():
    modifiers = ["Ballistic Control System II", "Missile Guidance Enhancer II",
                 "Missile Guidance Computer II, Missile Precision Script",
                 "Small Warhead Rigor Catalyst I", "Small Warhead Flare Catalyst I"]
    for name, charge, level, boosted, state in (
            ("basic", "Scourge Rocket", 0, False, "active"),
            ("skills", "Scourge Rocket", 5, True, "active"),
            ("faction", "Caldari Navy Mjolnir Rocket", 5, True, "active"),
            ("rage", "Inferno Rage Rocket", 5, True, "active"),
            ("javelin", "Nova Javelin Rocket", 5, True, "active"),
            ("overload", "Scourge Rocket", 5, True, "overload")):
        launcher = "Rocket Launcher II" if boosted else "Rocket Launcher I"
        lines = [f"{launcher}, {charge}", *(modifiers if boosted else [])]
        yield {"id": "rocket-" + name, "eft": f"[Kestrel, rocket-{name}]\n" + "\n".join(lines),
               "skills": {"default": level, "levels": {}},
               "states": {"high:0": state, **({"med:0": "active"} if boosted else {})}}


def support(sde, launcher=507, ordinary=387, advanced=648, counts=(16, 16, 8), mapped_launcher=None,
            non_missile_launchers=()):
    with zipfile.ZipFile(sde) as archive:
        tables = {name: {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
                  for name in ("types", "groups", "typeDogma", "dogmaEffects")}
    types, dogma, effects = (tables[n] for n in ("types", "typeDogma", "dogmaEffects"))
    launcher_effect, charge_effect = effects[101], effects[9]
    metadata = lambda e: {k: v for k, v in e.items() if k.endswith("AttributeID")}
    assert launcher_effect["effectCategoryID"] == 1
    assert metadata(launcher_effect) == {"dischargeAttributeID": 6, "durationAttributeID": 51}
    assert charge_effect["effectCategoryID"] == 2 and metadata(charge_effect) == {}
    declared = {}
    for group, category, effect in ((launcher, 7, 101), (ordinary, 8, 9), (advanced, 8, 9)):
        assert tables["groups"][group]["categoryID"] == category
        rows = []
        for tid, t in types.items():
            if not t.get("published") or t["groupID"] != group:
                continue
            row = dogma[tid]
            assert [e["effectID"] for e in row["dogmaEffects"] if e["isDefault"]] == [effect]
            attrs = {a["attributeID"]: a["value"] for a in row["dogmaAttributes"]}
            if group == launcher:
                # Civilian light32461 has no launcher marker and cannot compile Missile output.
                assert any(e["effectID"] == 40 for e in row["dogmaEffects"]) == (tid not in non_missile_launchers)
                assert any(attrs.get(a) == ordinary for a in (604, 605, 606, 609, 610))
            else:
                expected = launcher if mapped_launcher is None else mapped_launcher
                assert attrs[137] == expected and all(attrs[a] > 0 for a in (653, 654, 1353))
            rows.append({"typeId": tid, "name": t["name"]["en"], "defaultEffect": effect,
                         "compatibility": {str(a): attrs[a] for a in (128, 137, 604, 605, 606, 609, 610)
                                           if a in attrs}})
        assert len(rows) == dict(zip((launcher, ordinary, advanced), counts))[group]
        declared[str(group)] = rows
    return {"families": declared, "launcherEffect": launcher_effect, "chargeEffect": charge_effect}


def native_scalar(source):
    # Execute the actual verified upstream function unchanged, without importing unrelated GUI services.
    path = source / APPLICATION
    text = path.read_text(encoding="utf-8-sig")
    function = next(n for n in ast.parse(text).body
                    if isinstance(n, ast.FunctionDef) and n.name == "_calcMissileFactor")
    namespace = {"lru_cache": lru_cache}
    exec(compile(ast.Module(body=[function], type_ignores=[]), str(path), "exec"), namespace)
    return namespace[function.name]


def capture(args, configurations=None, declarations=None, collector=None):
    pyfa_source_audit.verify(args.pyfa)
    sys.path.insert(0, str(Path(__file__).parent / "pyfa"))
    path = Path(__file__).parent / "pyfa/capture.py"
    spec = importlib.util.spec_from_file_location("rocket_pyfa", path)
    native = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(native)
    native.DB = args.db
    version = native.bootstrap(args.pyfa, False, args.sde, readonly=True)
    scalar = native_scalar(args.pyfa)
    from eos.gamedata import AttributeInfo
    import eos.db
    ids = {a.name: a.ID for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    source_files = (APPLICATION, "eos/saveddata/module.py", "eos/saveddata/fit.py", "eos/effects.py")
    output = {"generator": {"tool": "pyfa", "version": version, "revision": REVISION,
                            "sourceArchiveSha256": pyfa_source_audit.PYFA_SHA,
                            "dataBuild": lock["buildNumber"], "dataSourceSha256": lock["sha256"],
                            "sources": {p: digest((args.pyfa / p).read_bytes()) for p in source_files},
                            "collectorSha256": digest((collector or Path(__file__)).read_bytes()),
                            "parserSha256": digest(path.read_bytes())},
              "scope": "selectedConventionalMissileSource", "assumption": "successfulImpactBeforeResistances",
              "cyclePolicy": "initialCycleIgnoreReload",
              "support": (declarations or support)(args.sde), "samples": []}
    sde_attrs, known = native.load_sde(args.sde)
    with zipfile.ZipFile(args.sde) as archive:
        sde_defaults = {r["_key"]: r.get("defaultValue")
                        for r in map(json.loads, archive.open("dogmaAttributes.jsonl"))}
    pyfa_defaults = {a.ID: a.defaultValue for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    for case in (cases() if configurations is None else configurations):
        fit, paths, input_types = native.parse_fit(case, args.sde)
        differences = native.mismatch(input_types, sde_attrs, known, (pyfa_defaults, sde_defaults))
        assert not differences, (case["id"], differences)
        request = {"schemaVersion": "fit-eval-v1", "hullTypeId": fit.ship.item.ID, "modules": [],
                   "drones": [], "implants": [], "boosters": [],
                   "skills": {"defaultLevel": case["skills"]["default"], "levels": {}}}
        for p, module in paths.items():
            if p == "ship":
                continue
            rack, index = p.split(":")
            request["modules"].append({"rack": rack, "index": int(index), "typeId": module.item.ID,
                                       "state": case["states"].get(p, "online"),
                                       "chargeTypeId": module.charge.ID if module.charge else None})
        launcher = paths["high:0"]
        assert launcher.isValidCharge(launcher.charge) and launcher.isDealingDamage()
        launcher.forceReload = False
        volley, dps = launcher.getVolley(), launcher.getDps()
        channels = {k: float(getattr(volley, k)) for k in ("em", "explosive", "kinetic", "thermal")}
        channels["total"] = float(volley.total)
        targets = []
        for signature, speed in TARGETS:
            factor = scalar(launcher.getModifiedChargeAttr("aoeCloudSize"),
                            launcher.getModifiedChargeAttr("aoeVelocity"),
                            launcher.getModifiedChargeAttr("aoeDamageReductionFactor"), speed, signature)
            targets.append({"target": {"signatureRadiusMeters": signature, "speedMetersPerSecond": speed},
                            "applicationFactor": factor,
                            "appliedVolley": {k: v * factor for k, v in channels.items()},
                            "appliedDamagePerSecond": float(dps.total) * factor})
        output["samples"].append({"id": case["id"], "input": case,
                                  "inputSha256": digest(case["eft"].encode("utf-8")), "fit": request,
                                  "source": {"modulePath": "high:0", "moduleTypeId": launcher.item.ID,
                                             "state": case["states"]["high:0"],
                                             "chargePath": "high:0/charge", "chargeTypeId": launcher.charge.ID},
                                  "finalCharge": native.export_attrs(launcher.chargeModifiedAttributes, ids),
                                  "cycleSeconds": launcher.rawCycleTime / 1000, "baseVolley": channels,
                                  "targets": targets})
        print(f"Captured {case['id']}: type{launcher.charge.ID}, {len(targets)} native application controls")
    return output


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--validate", action="store_true")
    args = parser.parse_args()
    if FIXTURE.exists() and not args.validate:
        raise ValueError("Existing captures are preserved; use --validate only for a relevant investigation")
    result = capture(args)
    if args.validate:
        retained = json.loads(FIXTURE.read_text(encoding="utf-8"))
        # Collector fingerprints describe the historical capture, not future helper revisions.
        # Still compare every pinned upstream/data identity, input, declaration and native output.
        for value in (retained, result):
            for key in ("collectorSha256", "parserSha256"):
                value["generator"].pop(key)
        assert retained == result
    else:
        FIXTURE.parent.mkdir(parents=True, exist_ok=True)
        with FIXTURE.open("x", encoding="utf-8", newline="\n") as stream:
            stream.write(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n")


if __name__ == "__main__":
    main()

"""#184 pinned whole-bearer audit and genuine paired fitted-source controls for effect6422.

--capture writes only this batch via existing collectors; otherwise verifies retained receipts.
Starbase rejection is a route limitation, not a fitted value or no-write measurement.
"""
import argparse
import ast
import contextlib
import hashlib
import io
import json
import math
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

from warp_disrupt_actions import COMMIT, LEGACY, PYFA_SHA, ROOT, collector, read, save
from pyfa_source_audit import verify

MODULES = (1968, 1969, 5299, 5301, 5302, 22945)
BATTERIES = (17180, 27778, 27779)
UNPUBLISHED = (5300, 22943, 32413)
PARAMS = (6, 73, 54, 2044, 309, 566, 2138)
FAMILIES = tuple((str(t), "Rifter", t, "") for t in MODULES) + (
    ("maulus-range", "Maulus", 1969, ", Targeting Range Dampening Script"),
    ("celestis-scan", "Celestis", 1969, ", Scan Resolution Dampening Script"),
    ("lachesis", "Lachesis", 1969, ""),
)


def name(family, state):
    return f"inventory-sensor-damp-{family}-{state}"


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(n):
            return {r["_key"]: r for r in map(json.loads, archive.open(n + ".jsonl"))}
        tables = {n: table(n) for n in
                  ("types", "groups", "typeDogma", "dogmaEffects", "dogmaAttributes", "dynamicItemAttributes")}
    # Verify the actual legacy indexed tables against the entire official tables, before selecting bearers.
    for n, rows in tables.items():
        with (args.legacy_root / f"artifacts/sde-mutation-index-002/{n}.jsonl").open(encoding="utf-8") as stream:
            assert rows == {r["_key"]: r for r in map(json.loads, stream)}, n
    types, groups, dogma, effects, attrs, dynamic = tables.values()
    uses = {t: d for t, d in dogma.items()
            if any(e["effectID"] == 6422 for e in d.get("dogmaEffects", []))}
    assert sorted(uses) == sorted((*MODULES, *BATTERIES, *UNPUBLISHED))
    assert effects[6422] == {"_key": 6422, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "distribution": 1, "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "falloffAttributeID": 2044, "guid": "effects.SensorDampening", "isAssistance": False,
        "isOffensive": True, "isWarpSafe": False, "name": "remoteSensorDampFalloff",
        "propulsionChance": False, "published": False, "rangeAttributeID": 54, "rangeChance": False}
    for t, d in uses.items():
        a = {r["attributeID"]: r["value"] for r in d["dogmaAttributes"]}
        assert types[t]["published"] == (t not in UNPUBLISHED)
        assert {309, 566, 54, 2044, 2138} <= a.keys() and a[2138] == 2112
        assert [e for e in d["dogmaEffects"] if e["effectID"] == 6422] == [
            {"effectID": 6422, "isDefault": True}]
        if t in BATTERIES:
            assert types[t]["groupID"] == 440 and groups[440]["categoryID"] == 23
            assert a[182] == 11584 and 6 not in a and 604 not in a and 128 not in a
            assert a[54] == a[2044] == 150000 and a[309] == a[566] == {17180: -50, 27778: -55, 27779: -65}[t]
        else:
            assert types[t]["groupID"] == 208 and groups[208]["categoryID"] == 7
            assert a[182] == 3433 and a[604] == 911 and a[128] == 1 and set(PARAMS) <= a.keys()
    mappings = [r for r in dynamic.values() if any(m["resultingType"] in uses or set(m["applicableTypes"]) & uses.keys()
                for m in r["inputOutputMapping"])]
    assert not mappings
    source = {k: e for k, e in effects.items() if any(m.get("modifiedAttributeID") in PARAMS
              and (m.get("groupID") == 208 or m.get("skillTypeID") == 3433) for m in e.get("modifierInfo", []))}
    verify(args.pyfa)
    code = (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    handlers = {n.name: ast.get_source_segment(code, n) for n in ast.parse(code).body
                if isinstance(n, ast.ClassDef) and n.name in {f"Effect{k}" for k in (*source, 6422, 5757)}}
    legacy = {}
    for file in ("EveDisruption.cs", "EveSensorDampeningInteraction.cs", "EveFitting.cs"):
        code = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                       f"{COMMIT}:src/NEngine.Core/Dogma/{file}"])
        legacy[file] = {"sha256": hashlib.sha256(code).hexdigest(), "source": code.decode("utf-8-sig")}
    evidence = {"sdeSha256": lock["sha256"], "effect": effects[6422],
                "bearers": [{"type": types[t], "dogma": d} for t, d in uses.items()],
                "parameters": [attrs[a] for a in (*PARAMS, 2112)], "officialMutationMappings": mappings,
                "sourceEffects": source, "overload": effects[5757], "pyfaArchiveSha256": PYFA_SHA,
                "pyfaHandlers": handlers, "legacyCommit": COMMIT, "legacySources": legacy,
                "decision": "#184 / 6072302729: no-static fitted-source only; battery captures unsupported"}
    print("Pinned all-bearer audit:", sorted(uses), "independent source effects:", sorted(source))
    return types, evidence


def pyfa_receipts(pyfa, record):
    import eos.db
    from eos.saveddata.module import Module
    from eos.effects import Effect6422
    for t in (*MODULES, *BATTERIES):
        effect = eos.db.getItem(t).effects["remoteSensorDampFalloff"]
        assert effect.handler is Effect6422.handler and effect.activeByDefault
        assert effect.isType("active") and effect.isType("projected")
    for t in UNPUBLISHED:
        assert eos.db.getItem(t) is None
    for t in BATTERIES:
        try:
            Module(eos.db.getItem(t))
        except ValueError as error:
            assert str(error) == "Passed item is not a Module"
        else:
            raise AssertionError("Battery route changed; reassess capture availability")
    for family, _, t, _ in FAMILIES:
        for state in ("online", "active"):
            case = read(ROOT / f"cases/fits/{name(family, state)}.json")
            calls = []
            def trace(frame, event, _):
                if event == "call" and frame.f_code is Effect6422.handler.__code__:
                    calls.append({"handler": "Effect6422.handler", "context": list(frame.f_locals["context"]),
                                  "typeId": frame.f_locals["module"].item.ID})
            sys.setprofile(trace)
            try:
                fit, entities, _ = pyfa.parse_fit(case)
            finally:
                sys.setprofile(None)
            assert entities["med:0"].item.ID == t and len(fit.modules) == 1
            assert entities["med:0"].isValidState(entities["med:0"].state)
            assert calls == ([{"handler": "Effect6422.handler", "context": ["module"], "typeId": t}]
                             if state == "active" else [])
            receipt = {"input": case, "dispatch": calls, "sourceArchiveSha256": PYFA_SHA}
            path = ROOT / f"cases/ref/pyfa/sensor-damp-source/{case['id']}.json"
            if record:
                save(path, receipt)
            else:
                assert read(path) == receipt


def proof(original):
    selected = {k for k in original["attributes"] if k.startswith("module.eft-2/")}
    pending = list(selected)
    while pending:
        for k in original["attributes"][pending.pop()]["dependencies"]:
            if k not in selected:
                selected.add(k)
                pending.append(k)
    return {"staticCoverageComplete": original["staticCoverageComplete"],
            "coverage": [c for c in original["coverage"] if c["effectId"] == 6422],
            "errors": original["errors"], "warnings": original["warnings"], "disruption": original["disruption"],
            "attributes": {k: v for k, v in original["attributes"].items() if k in selected}}


def capture(args, types, evidence):
    for family, hull, t, extra in FAMILIES:
        for state in ("online", "active"):
            case = {"id": name(family, state), "source": "issue #184 fitted dampener source; no recipient",
                    "eft": f"[{hull}, Dampener source control]\n{types[t]['name']['en']}{extra}", "skills": "all5"}
            if state == "active":
                case["states"] = {"med:0": state}
            save(ROOT / f"cases/fits/{case['id']}.json", case)
    cases = [a for f, *_ in FAMILIES for s in ("online", "active") for a in ("--case", name(f, s))]
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *cases]
    assert pyfa.main() == 0
    pyfa_receipts(pyfa, True)
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="sensor-damp-") as tmp:
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--output", tmp,
                    "--workers", "2", *cases]
        log = io.StringIO()
        with contextlib.redirect_stdout(log):
            legacy.main()
        print(log.getvalue())
        raw = Path(next(line.removeprefix("Raw capture: ") for line in log.getvalue().splitlines()
                        if line.startswith("Raw capture: ")))
        assert not read(raw / "failures.json"), f"missing genuine route: {raw}"
        for f, *_ in FAMILIES:
            for s in ("online", "active"):
                case_id = name(f, s)
                ref = read(Path(tmp) / f"{case_id}.json")
                save(ROOT / f"cases/ref/legacy/{case_id}.json", ref)
                save(ROOT / f"cases/ref/legacy/sensor-damp-source/{case_id}.json",
                     {"generator": ref["generator"], "input": read(raw / case_id / "fit-all5.json"),
                      "analysis": proof(read(raw / case_id / "sde-fit.json"))})
    save(ROOT / "cases/ref/legacy/sensor-damp-source/audit.json", evidence)
    print("Raw unchanged CLI receipts:", raw)


def validate(evidence):
    assert read(ROOT / "cases/ref/legacy/sensor-damp-source/audit.json") == json.loads(json.dumps(evidence))
    for family, _, t, extra in FAMILIES:
        refs = []
        online = read(ROOT / f"cases/fits/{name(family, 'online')}.json")
        assert "states" not in online and online["skills"] == "all5"
        for state in ("online", "active"):
            case_id = name(family, state)
            p = read(ROOT / f"cases/ref/pyfa/{case_id}.json")
            l = read(ROOT / f"cases/ref/legacy/{case_id}.json")
            receipt = read(ROOT / f"cases/ref/legacy/sensor-damp-source/{case_id}.json")
            if state == "active":
                assert read(ROOT / f"cases/fits/{case_id}.json") == dict(online, id=case_id, states={"med:0": state})
            assert not p.get("dataMismatch") and not p.get("comparisonExclusions")
            assert p["generator"]["version"] == "v2.68.0" and p["generator"]["data"] == "3503375"
            assert l["generator"] == receipt["generator"] and l["generator"]["version"] == COMMIT
            assert l["generator"]["sourceSha256"] == evidence["sdeSha256"]
            a, native = receipt["analysis"], receipt["input"]["items"][0]
            assert a["staticCoverageComplete"] and not a["errors"] and not a["warnings"]
            assert native["typeId"] == t and native["online"] and native["active"] == (state == "active")
            assert not native["overheated"] and native["mutation"] is None
            assert native["chargeTypeId"] == (29015 if "Range" in extra else 29013 if extra else None)
            assert len(a["coverage"]) == 1 and a["coverage"][0]["status"] == "outside_static_projection"
            steps = {s["effectId"] for v in a["attributes"].values() for s in v["steps"]}
            assert 6422 not in steps and {1360, 1445, 1449, 3586, 3591} <= steps
            assert {"maulus-range": {3366, 3588, 3589, 3597, 3598},
                    "celestis-scan": {3587, 3590, 3597, 3598, 5128, 5187},
                    "lachesis": {3587, 3590}}.get(family, set()) <= steps
            for aid in PARAMS:
                x, y = p["items"]["med:0"][str(aid)], l["items"]["med:0"][str(aid)]
                assert math.isclose(x, y, rel_tol=1e-9, abs_tol=1e-12), (case_id, aid, x, y)
                assert a["attributes"][f"module.eft-2/{aid}"]["value"] == y
            projection = a["disruption"]["eft-2"]
            assert projection["effectId"] == 6422 and projection["active"] == (state == "active")
            assert projection["typeId"] == t and projection["scriptTypeId"] == native["chargeTypeId"]
            assert projection["targetResistanceAttributeId"] == 2112 and not projection["fullCombatSupported"]
            assert projection["scope"] == "fitted_source_and_fixed_script_parameters_no_target_or_runtime_policy"
            for key, aid, divisor in (("capacitorPerCycle", 6, 1), ("cycleSeconds", 73, 1000),
                                      ("optimalMeters", 54, 1), ("falloffMeters", 2044, 1)):
                assert projection[key] == l["items"]["med:0"][str(aid)] / divisor
            assert projection["strengths"] == {"LockRange": l["items"]["med:0"]["309"],
                                              "ScanResolution": l["items"]["med:0"]["566"]}
            refs.append((p, l))
        for source in (0, 1):
            for item, values in refs[0][source]["items"].items():
                later = refs[1][source]["items"][item]
                assert values.keys() <= later.keys() and all(later[k] == v for k, v in values.items())
            assert refs[0][source]["stats"] == refs[1][source]["stats"]
        print(family, "genuine paired source parameters verified; common online/active fitted values unchanged")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    types, evidence = audit(args)
    if args.capture:
        capture(args, types, evidence)
    else:
        pyfa = collector("pyfa")
        pyfa.DB = args.db
        pyfa.bootstrap(args.pyfa, False, args.sde)
        pyfa_receipts(pyfa, False)
    validate(evidence)


if __name__ == "__main__":
    main()

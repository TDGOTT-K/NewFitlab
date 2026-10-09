"""#186 pinned all-bearer/source audit and genuine fitted target painter controls.

Answers and receipts come from unchanged Pyfa/legacy APIs. No recipient or C7 execution.
Use the Pyfa venv; --capture creates only this batch, otherwise verify its retained evidence.
"""
import argparse
import ast
import contextlib
import hashlib
import io
import math
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile
import json

from warp_disrupt_actions import COMMIT, LEGACY, PYFA_SHA, ROOT, collector, read, save
from pyfa_source_audit import verify

PUBLISHED = (12709, 19806, 19810, 19812, 19814, 21540, 31944, 32414, 84742)
PARAMS = (6, 30, 50, 54, 73, 554, 2044, 2138)
BONUSES = (1370, 1446, 1450, 1550, 1551, 2143, 3439, 3651, 5019, 5066, 5129,
           5921, 6567, 6581, 7047, 7052, 11382)
HULLS = ("Vigil", "Hyena", "Huginn", "Golem", "Reaper", "Bellicose", "Rapier", "Monitor",
         "Phoenix Navy Issue")
HULL_BONUSES = {"vigil": {1551, 5066}, "hyena": {1551, 5066}, "huginn": {2143}, "golem": {3439},
                "reaper": {5019}, "bellicose": {5129}, "rapier": {5129}, "monitor": {7047, 7052},
                "phoenix-navy-issue": {11382}, "modified": {3651}}
FAMILIES = tuple((str(t), "Rifter", t, "") for t in PUBLISHED) + tuple(
    (h.lower().replace(" ", "-"), h, 19806, "") for h in HULLS) + (
    ("modified", "Rifter", 19806, "\nSmall Particle Dispersion Projector I"
     "\nZainou 'Gypsy' Target Painting TG-906\nMid-grade Centurion Alpha"),)


def name(family, state):
    return f"inventory-target-painter-{family}-{state}"


def states(family):
    return ("online", "active", "overload") if family == "19806" else ("online", "active")


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(n):
            return {r["_key"]: r for r in map(json.loads, archive.open(n + ".jsonl"))}
        types, groups, dogma, effects, attributes, dynamic = (table(n) for n in
            ("types", "groups", "typeDogma", "dogmaEffects", "dogmaAttributes", "dynamicItemAttributes"))
    uses = {t: d for t, d in dogma.items()
            if any(e["effectID"] == 6425 for e in d.get("dogmaEffects", []))}
    assert sorted(uses) == sorted((*PUBLISHED, 19808))
    assert effects[6425] == {"_key": 6425, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "distribution": 1, "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "falloffAttributeID": 2044, "guid": "effects.TargetPaint", "isAssistance": False,
        "isOffensive": True, "isWarpSafe": False, "name": "remoteTargetPaintFalloff",
        "propulsionChance": False, "published": False, "rangeAttributeID": 54, "rangeChance": False}
    for t, d in uses.items():
        a = {r["attributeID"]: r["value"] for r in d["dogmaAttributes"]}
        assert types[t]["published"] == (t in PUBLISHED)
        assert types[t]["groupID"] == 379 and groups[379]["categoryID"] == 7
        assert a[183] == 19921 and a[2138] == 2114 and set(PARAMS) <= a.keys()
        assert not types[t].get("isDynamicType")
        assert d["dogmaEffects"] == [{"effectID": e, "isDefault": e == 6425} for e in (13, 16, 5758, 6425)]
    mappings = [r for r in dynamic.values() if any(m["resultingType"] in uses or set(m["applicableTypes"]) & uses.keys()
                for m in r["inputOutputMapping"])]
    assert not mappings
    source = {}
    for k, e in effects.items():
        modifiers = [m for m in e.get("modifierInfo", []) if m.get("modifiedAttributeID") in PARAMS
                     and (m.get("groupID") == 379 or m.get("skillTypeID") == 19921)]
        if modifiers:
            bearers = [t for t, d in dogma.items() if any(x["effectID"] == k for x in d.get("dogmaEffects", []))]
            source[k] = {"effect": e, "bearers": [{"type": types[t], "dogma": dogma[t]} for t in bearers]}
    assert set(source) == set(BONUSES)
    verify(args.pyfa)
    code = (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    handlers = {n.name: ast.get_source_segment(code, n) for n in ast.parse(code).body
                if isinstance(n, ast.ClassDef) and n.name in {f"Effect{k}" for k in (*BONUSES, 5758, 6425)}}
    legacy = {}
    for file in ("Dogma/EveEwar.cs", "Dogma/EveFitting.cs", "Dogma/EveMetricReadouts.cs"):
        text = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                       f"{COMMIT}:src/NEngine.Core/{file}"])
        legacy[file] = hashlib.sha256(text).hexdigest()
    evidence = {"sdeSha256": lock["sha256"], "effect": effects[6425],
                "bearers": [{"type": types[t], "dogma": d} for t, d in uses.items()],
                "parameters": [attributes[a] for a in (*PARAMS, 552, 2114, 1937)],
                "officialMutationMappings": mappings, "sourceEffects": source,
                "overload": effects[5758], "pyfaArchiveSha256": PYFA_SHA, "pyfaHandlers": handlers,
                "legacyCommit": COMMIT, "legacySourceSha256": legacy}
    print("Pinned all-bearer/source audit:", sorted(uses), "independent source effects", sorted(source))
    return types, evidence


def observed(calculate):
    from eos.effects import Effect6425
    calls = []
    def trace(frame, event, _):
        if event == "call" and frame.f_code is Effect6425.handler.__code__:
            values = frame.f_locals
            calls.append({"handler": "Effect6425.handler", "context": list(values["context"]),
                          "typeId": values["container"].item.ID, "state": int(values["container"].state)})
    sys.setprofile(trace)
    try:
        result = calculate()
    finally:
        sys.setprofile(None)
    return result, calls


def pyfa_receipts(pyfa, capture_receipts=False):
    import eos.db
    # Unchanged Pyfa db_update excludes this unpublished type; the complete SDE record is audited above.
    assert eos.db.getItem(19808) is None
    for t in PUBLISHED:
        effect = eos.db.getItem(t).effects["remoteTargetPaintFalloff"]
        assert effect.ID == 6425 and effect.handler.__qualname__ == "Effect6425.handler"
        assert effect.activeByDefault and effect.isType("active") and effect.isType("projected")
    for family, _, t, _ in FAMILIES:
        for state in states(family):
            case_id = name(family, state)
            case = read(ROOT / f"cases/fits/{case_id}.json")
            (fit, entities, _), calls = observed(lambda: pyfa.parse_fit(case))
            assert len(fit.modules) >= 1 and entities["med:0"].item.ID == t
            assert entities["med:0"].isValidState(entities["med:0"].state)
            path = ROOT / f"cases/ref/pyfa/target-painter-source/{case_id}.json"
            receipt = {"generator": {"tool": "pyfa", "version": "v2.68.0", "data": "3503375",
                                     "sourceArchiveSha256": PYFA_SHA}, "input": case, "dispatch": calls}
            if capture_receipts:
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
            "coverage": [c for c in original["coverage"] if c["effectId"] == 6425],
            "errors": original["errors"], "warnings": original["warnings"], "ewar": original["ewar"],
            "attributes": {k: v for k, v in original["attributes"].items() if k in selected},
            "fittedValues": {k: v["value"] for k, v in original["attributes"].items()
                             if k.startswith(("ship/", "module."))}}


def capture(args, types, evidence):
    for family, hull, t, extra in FAMILIES:
        for state in states(family):
            case = {"id": name(family, state), "source": "issue #186 fitted painter source; no recipient",
                    "eft": f"[{hull}, Painter source control]\n{types[t]['name']['en']}{extra}", "skills": "all5"}
            if state != "online":
                case["states"] = {"med:0": state}
            save(ROOT / f"cases/fits/{case['id']}.json", case)
    cases = [a for f, *_ in FAMILIES for s in states(f) for a in ("--case", name(f, s))]
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *cases]
    assert pyfa.main() == 0
    pyfa_receipts(pyfa, True)
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="target-painter-") as tmp:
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
            for s in states(f):
                case_id = name(f, s)
                ref = read(Path(tmp) / f"{case_id}.json")
                save(ROOT / f"cases/ref/legacy/{case_id}.json", ref)
                save(ROOT / f"cases/ref/legacy/target-painter-source/{case_id}.json",
                     {"generator": ref["generator"], "input": read(raw / case_id / "fit-all5.json"),
                      "analysis": proof(read(raw / case_id / "sde-fit.json"))})
    save(ROOT / "cases/ref/legacy/target-painter-source/audit.json", evidence)
    print("Raw unchanged CLI receipts:", raw)


def validate(evidence):
    assert read(ROOT / "cases/ref/legacy/target-painter-source/audit.json") == json.loads(json.dumps(evidence))
    for family, _, t, _ in FAMILIES:
        refs, proofs = [], []
        online = read(ROOT / f"cases/fits/{name(family, 'online')}.json")
        assert "states" not in online and online["skills"] == "all5"
        for state in states(family):
            case_id = name(family, state)
            p = read(ROOT / f"cases/ref/pyfa/{case_id}.json")
            l = read(ROOT / f"cases/ref/legacy/{case_id}.json")
            dispatch = read(ROOT / f"cases/ref/pyfa/target-painter-source/{case_id}.json")
            receipt = read(ROOT / f"cases/ref/legacy/target-painter-source/{case_id}.json")
            case = read(ROOT / f"cases/fits/{case_id}.json")
            assert dispatch["input"] == case
            if state != "online":
                assert case == dict(online, id=case_id, states={"med:0": state})
            a, native = receipt["analysis"], receipt["input"]["items"][0]
            assert not p.get("dataMismatch") and not p.get("comparisonExclusions")
            assert p["generator"]["version"] == "v2.68.0" and p["generator"]["data"] == "3503375"
            assert l["generator"] == receipt["generator"] and l["generator"]["version"] == COMMIT
            assert l["generator"]["sourceSha256"] == evidence["sdeSha256"]
            assert a["staticCoverageComplete"] and not a["errors"] and not a["warnings"]
            assert native["typeId"] == t and native["online"] and native["active"] == (state != "online")
            assert native["overheated"] == (state == "overload") and native["mutation"] is None
            assert len(dispatch["dispatch"]) == int(state != "online")
            assert all(c["handler"] == "Effect6425.handler" and c["context"] == ["module"]
                       and c["typeId"] == t for c in dispatch["dispatch"])
            assert len(a["coverage"]) == 1 and a["coverage"][0]["status"] == "outside_static_projection"
            steps = {s["effectId"] for v in a["attributes"].values() for s in v["steps"]}
            assert 6425 not in steps and {1370, 1446, 1450, 1550} <= steps
            assert HULL_BONUSES.get(family, set()) <= steps
            assert (5758 in steps) == (state == "overload")
            assert {str(aid) for aid in PARAMS} <= p["items"]["med:0"].keys() & l["items"]["med:0"].keys()
            for aid in p["items"]["med:0"].keys() & l["items"]["med:0"].keys():
                x, y = p["items"]["med:0"][aid], l["items"]["med:0"][aid]
                if family == "monitor" and aid in ("30", "50"):
                    # Auto-decision #186: hull7047 precision, not a6425 transformation. Keep raw answers.
                    assert (x, y) == {"30": (0, 0.0009999999999998899),
                                      "50": (0.02, 0.023999999999997357)}[aid]
                    trace = a["attributes"][f"module.eft-2/{aid}"]
                    assert trace["value"] == y and trace["dependencies"] == ["ship/2757"]
                    assert len(trace["steps"]) == 1 and trace["steps"][0]["effectId"] == 7047
                else:
                    assert math.isclose(x, y, rel_tol=1e-9, abs_tol=1e-12), (case_id, aid, x, y)
            projection = a["ewar"]["eft-2"]
            assert projection["effectId"] == 6425 and projection["kind"] == "targetPainter"
            assert projection["scope"] == "fitted_source_parameters_no_target_application_or_server_timing"
            assert not projection["runtimePolicySupported"] and not projection["fullCombatSupported"]
            assert projection["active"] == (state != "online")
            for key, aid, factor in (("strengthPercent", 554, 1), ("cycleSeconds", 73, 1000),
                                     ("capacitorPerCycle", 6, 1), ("optimalMeters", 54, 1),
                                     ("falloffMeters", 2044, 1)):
                assert projection[key] == l["items"]["med:0"][str(aid)] / factor
            refs.append((p, l))
            proofs.append(a)
        for source in (0, 1):
            for item, values in refs[0][source]["items"].items():
                later = refs[1][source]["items"][item]
                assert values.keys() <= later.keys() and all(later[k] == v for k, v in values.items())
                assert later.keys() - values.keys() == ({"763"} if source == 1 and item == "med:0" else set())
                if source == 1 and item == "med:0":
                    assert later["763"] == 0
            assert refs[0][source]["stats"] == refs[1][source]["stats"]
        before, after = proofs[0]["fittedValues"], proofs[1]["fittedValues"]
        assert before.keys() <= after.keys() and all(after[k] == v for k, v in before.items())
        # Legacy's active-limit query materializes the declared default; it has no modifier or dependency.
        assert after.keys() - before.keys() == {"module.eft-2/763"}
        limit = proofs[1]["attributes"]["module.eft-2/763"]
        assert limit["value"] == 0 and not limit["steps"] and not limit["dependencies"]
        if family == "19806":
            for source in (0, 1):
                assert refs[2][source]["items"]["med:0"]["554"] != refs[1][source]["items"]["med:0"]["554"]
                assert refs[2][source]["items"]["ship"] == refs[1][source]["items"]["ship"]
        print(family, "genuine paired source parameters verified; online/active fitted values unchanged")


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
        pyfa_receipts(pyfa)
    validate(evidence)


if __name__ == "__main__":
    main()

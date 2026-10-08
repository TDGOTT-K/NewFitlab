"""#182 pinned all-bearer audit and genuine miningClouds fitted-source controls.

Native bound captures use unchanged source APIs, not a new case schema or extraction simulation.
No mining-rate answer is computed by this adapter; getMiningYPS is an upstream source readout.
"""
import argparse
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

BEARERS = (25266, 25540, 25542, 25812, 28788, 60313, 60314, 60315, 90529, 90593)
FIXED = tuple((str(t), "Venture" if t < 60000 else "Covetor", t) for t in BEARERS[:8]) + (
    ("prospect", "Prospect", 25812), ("hulk", "Hulk", 60314),
    ("pioneer", "Pioneer", 25812), ("odysseus", "Odysseus", 25812))
# Authored absolute inputs, all eight official mutable attributes; no generated answer or random roll.
BOUND = (
    ("abyssal-scoop", "Venture", 90529, 25812, 90526,
     {6: 14, 30: 5.5, 50: 72, 54: 1600, 73: 40500, 77: 21, 3153: 1.05, 3154: 33}, "25812"),
    ("abyssal-harvester", "Covetor", 90593, 60314, 90590,
     {6: 9, 30: 11, 50: 68, 54: 1600, 73: 81000, 77: 105, 3153: 1.05, 3154: 33}, "60314"))
PARAMS = (6, 30, 50, 54, 73, 77, 763, 3153, 3154)


def name(family, state):
    return f"inventory-mining-cloud-{family}-{state}"


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(n):
            return {r["_key"]: r for r in map(json.loads, archive.open(n + ".jsonl"))}
        types, groups, dogma, effects, dynamic = (table(n) for n in
            ("types", "groups", "typeDogma", "dogmaEffects", "dynamicItemAttributes"))
    uses = [t for t, d in dogma.items() if any(e["effectID"] == 2726 for e in d.get("dogmaEffects", []))]
    assert tuple(sorted(uses)) == BEARERS
    assert effects[2726] == {"_key": 2726, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "distribution": 2, "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "guid": "effects.CloudMining", "isAssistance": False, "isOffensive": False, "isWarpSafe": False,
        "name": "miningClouds", "propulsionChance": False, "published": False,
        "rangeAttributeID": 54, "rangeChance": False}
    print("Complete pinned effect:", effects[2726])
    for tid in uses:
        t, d = types[tid], dogma[tid]
        attrs = {a["attributeID"]: a["value"] for a in d["dogmaAttributes"]}
        assert t["published"] and t["groupID"] in (737, 4138) and groups[t["groupID"]]["categoryID"] == 7
        assert attrs[182] == 25544 and attrs[763] == 0
        assert [e for e in d["dogmaEffects"] if e["effectID"] == 2726] == [
            {"effectID": 2726, "isDefault": True}]
        assert {e["effectID"] for e in d["dogmaEffects"]} == (
            {12, 16, 42, 2726} if t["groupID"] == 737 else {12, 16, 2726})
        if t["groupID"] == 4138:
            assert attrs[1298] == 543 and attrs[1299] == 463
        print(tid, t["name"]["en"], t["groupID"], "dynamic", t.get("isDynamicType", False), d)
    rules = {k: r for k, r in dynamic.items() if any(m["resultingType"] in (90529, 90593)
             for m in r["inputOutputMapping"])}
    assert set(rules) == {90526, 90527, 90528, 90590, 90591, 90592}
    for k, r in rules.items():
        bases = list(BEARERS[:5] if k < 90590 else BEARERS[5:8])
        result = 90529 if k < 90590 else 90593
        assert r["inputOutputMapping"] == [{"applicableTypes": bases, "resultingType": result}]
        assert {a["_key"] for a in r["attributeIDs"]} == set(PARAMS) - {763}
        print("Complete official mutation mapping/ranges:", r)
    for k, e in effects.items():
        if any(m.get("skillTypeID") == 25544 or m.get("groupID") in (737, 4138)
               for m in e.get("modifierInfo", [])):
            print("Independent source bonus:", k, e["name"], e["modifierInfo"])
    archive_path = args.pyfa.parent / "pyfa-v2.68.0.zip"
    assert hashlib.sha256(archive_path.read_bytes()).hexdigest() == PYFA_SHA
    with zipfile.ZipFile(archive_path) as archive:
        for e in archive.infolist():
            if not e.is_dir():
                assert (args.pyfa / e.filename.removeprefix("Pyfa-2.68.0/")).read_bytes() == archive.read(e)
    for file in ("Dogma/EveFitting.cs", "Dogma/EveStaticUtilityActivation.cs", "MiningModules.cs",
                 "Dogma/EveMiningModules.cs", "Dogma/EveMutations.cs"):
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/{file}"])
        print("Frozen unchanged source", file, hashlib.sha256(source).hexdigest())
    return types, dogma, rules


def proof(original):
    selected = {k for k in original["attributes"] if k.startswith("module.eft-2/")}
    pending = list(selected)
    while pending:
        for key in original["attributes"][pending.pop()]["dependencies"]:
            if key not in selected:
                selected.add(key)
                pending.append(key)
    return {"staticCoverageComplete": original["staticCoverageComplete"],
            "coverage": [e for e in original["coverage"] if e["effectId"] == 2726],
            "errors": original["errors"], "warnings": original["warnings"],
            "mutations": original["mutations"], "capacitorContributions": original["capacitorContributions"],
            "attributes": {k: v for k, v in original["attributes"].items() if k in selected},
            "fittedValues": {k: v["value"] for k, v in original["attributes"].items()
                             if k.startswith(("ship/", "module.eft-2/"))},
            "sourceReadouts": {k: v for k, v in original["metricReadouts"]["readings"].items()
                               if k.startswith("capacitorContributions/")}}


def observed(calculate):
    calls = []
    def trace(frame, event, _):
        if event != "call" or frame.f_code.co_name != "handler":
            return
        values = frame.f_locals
        effect = values.get("kwargs", {}).get("effect")
        if getattr(effect, "ID", None) == 2726:
            calls.append({"effectId": effect.ID, "handler": effect.handler.__qualname__,
                          "context": values["context"], "typeId": values["module"].item.ID,
                          "state": int(values["module"].state)})
    sys.setprofile(trace)
    try:
        result = calculate()
    finally:
        sys.setprofile(None)
    return result, calls


def pyfa_receipts(pyfa):
    for f, _, _ in FIXED:
        for s in ("online", "active"):
            case_id = name(f, s)
            case = read(ROOT / f"cases/fits/{case_id}.json")
            (fit, entities, _), calls = observed(lambda: pyfa.parse_fit(case))
            pyfa.stats(fit)
            save(ROOT / f"cases/ref/pyfa/mining-cloud-source/{case_id}.json",
                 {"generator": {"tool": "pyfa", "version": "v2.68.0", "data": "3503375",
                                "sourceArchiveSha256": PYFA_SHA}, "input": case,
                  "dispatch": calls, "sourceMiningYPS": entities["high:0"].getMiningYPS()})


def fixed_capture(args, types):
    for f, hull, tid in FIXED:
        for state in ("online", "active"):
            case = {"id": name(f, state), "source": "issue #182 fitted gas source; no cloud or extraction",
                    "eft": f"[{hull}, Gas source control]\n{types[tid]['name']['en']}", "skills": "all5"}
            if state == "active":
                case["states"] = {"high:0": "active"}
            save(ROOT / f"cases/fits/{case['id']}.json", case)
    cases = [a for f, _, _ in FIXED for s in ("online", "active") for a in ("--case", name(f, s))]
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *cases]
    assert pyfa.main() == 0
    pyfa_receipts(pyfa)
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="mining-cloud-") as tmp:
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--output", tmp,
                    "--workers", "2", *cases]
        log = io.StringIO()
        with contextlib.redirect_stdout(log):
            legacy.main()
        print(log.getvalue())
        raw = Path(next(line.removeprefix("Raw capture: ") for line in log.getvalue().splitlines()
                        if line.startswith("Raw capture: ")))
        assert not read(raw / "failures.json"), f"missing genuine route: {raw}"
        for f, _, _ in FIXED:
            for s in ("online", "active"):
                case_id = name(f, s)
                ref = read(Path(tmp) / f"{case_id}.json")
                save(ROOT / f"cases/ref/legacy/{case_id}.json", ref)
                original = read(raw / case_id / "sde-fit.json")
                save(ROOT / f"cases/ref/legacy/mining-cloud-source/{case_id}.json",
                     {"generator": ref["generator"], "input": read(raw / case_id / "fit-all5.json"),
                      "analysis": proof(original)})
    print("Raw unchanged CLI receipts:", raw)
    return raw, pyfa


def native_module(result, base, muta, rolls, types, dogma, rules):
    import eos.db
    from eos.saveddata.module import Module
    rule = rules[muta]
    assert rule["inputOutputMapping"][0]["resultingType"] == result
    assert base in rule["inputOutputMapping"][0]["applicableTypes"]
    assert types[base]["groupID"] == types[result]["groupID"]
    assert dogma[base]["dogmaEffects"] == dogma[result]["dogmaEffects"]
    m = eos.db.getMutaplasmid(muta)
    assert m.resultingTypeID == result
    assert {i.ID for i in m.applicableItems} == set(rule["inputOutputMapping"][0]["applicableTypes"])
    official = {a["_key"]: a for a in rule["attributeIDs"]}
    basis = {a["attributeID"]: a["value"] for a in dogma[base]["dogmaAttributes"]}
    assert set(rolls) == set(official) == {a.attributeID for a in m.attributes}
    module = Module(eos.db.getItem(result), baseItem=eos.db.getItem(base), mutaplasmid=m)
    assert set(module.mutators) == set(rolls)
    receipt = []
    for aid, val in rolls.items():
        native, source = module.mutators[aid], official[aid]
        assert native.baseValue == basis[aid]
        assert (native.dynamicAttribute.min, native.dynamicAttribute.max) == (source["min"], source["max"])
        assert (native.minMod, native.maxMod) == (source["min"], source["max"])
        assert native.minValue <= val <= native.maxValue
        native.value = val
        assert native.value == val and not native.isInvalid
        receipt.append({"attributeId": aid, "baseValue": native.baseValue, "value": native.value,
                        "sdeMinMultiplier": native.minMod, "sdeMaxMultiplier": native.maxMod,
                        "minimumValue": native.minValue, "maximumValue": native.maxValue})
    assert module.isMutated and not module.isInvalid
    return module, receipt


def bound_capture(args, raw, pyfa, tables):
    import eos.db
    from eos.const import FittingModuleState
    from eos.gamedata import AttributeInfo
    from eos.saveddata.character import Character
    from eos.saveddata.fit import Fit
    from eos.saveddata.ship import Ship
    ids = {a.name: a.ID for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    for f, hull, result, base, muta, rolls, control in BOUND:
        for s in ("online", "active"):
            case_id = name(f, s)
            fit = Fit(Ship(eos.db.getItem(hull)), case_id)
            fit.character = Character.getAll5()
            module, receipt = native_module(result, base, muta, rolls, *tables)
            module.state = FittingModuleState.ACTIVE if s == "active" else FittingModuleState.ONLINE
            assert module.isValidState(module.state)
            fit.modules.append(module)
            assert module in fit.modules
            _, calls = observed(fit.calculateModifiedAttributes)
            stats = pyfa.stats(fit)  # Existing collector sets forceReload=False before cycle readouts.
            p = {"generator": {"tool": "pyfa", "version": "v2.68.0", "data": "3503375",
                               "sourceArchiveSha256": PYFA_SHA},
                 "input": {"hull": hull, "result": result, "base": base, "mutaplasmid": muta,
                           "rolls": rolls, "state": s, "skills": "all5"}, "mutationReceipt": receipt,
                 "items": {"ship": pyfa.export_attrs(fit.ship.itemModifiedAttributes, ids),
                           "high:0": pyfa.export_attrs(module.itemModifiedAttributes, ids)},
                 "stats": stats, "dispatch": calls, "sourceMiningYPS": module.getMiningYPS()}
            save(ROOT / f"cases/ref/pyfa/mining-cloud-source/{case_id}.json", p)
            native = read(raw / name(control, s) / "fit-all5.json")
            native["id"] = case_id
            native["items"][0].update(typeId=result, mutation={"baseTypeId": base, "mutaplasmidTypeId": muta,
                "attributes": rolls, "ruleVersion": "native-mutated-instance-v2"})
            request, output = raw / f"{case_id}-request.json", raw / f"{case_id}-output.json"
            save(request, native)
            subprocess.run([str(args.legacy_root / ".tools/dotnet/dotnet.exe"),
                str(raw / "build/bin/NEngine.Cli/release/NEngine.Cli.dll"), "sde-fit", "--data",
                str(args.legacy_root / "artifacts/sde-mutation-index-002"), "--fit", str(request),
                "--metrics", str(raw / name(control, s) / "metrics.json"), "--out", str(output)], check=True)
            save(ROOT / f"cases/ref/legacy/mining-cloud-source/{case_id}.json",
                 {"generator": read(raw / "capture.json")["generator"], "input": native,
                  "analysis": proof(read(output))})


def validate(tables):
    import eos.db
    differences = []
    types, dogma, rules = tables
    for muta, rule in rules.items():
        m = eos.db.getMutaplasmid(muta)
        assert m.resultingTypeID == rule["inputOutputMapping"][0]["resultingType"]
        assert {i.ID for i in m.applicableItems} == set(rule["inputOutputMapping"][0]["applicableTypes"])
        assert {a.attributeID: (a.min, a.max) for a in m.attributes} == {
            a["_key"]: (a["min"], a["max"]) for a in rule["attributeIDs"]}
    for tid in BEARERS:
        effect = eos.db.getItem(tid).effects["miningClouds"]
        assert effect.ID == 2726 and effect.activeByDefault and effect.isType("active")
        print(tid, "actual source handler", effect.handler.__qualname__)
    for family in [f for f, _, _ in FIXED] + [f for f, *_ in BOUND]:
        bound = family.startswith("abyssal")
        if not bound:
            online = read(ROOT / f"cases/fits/{name(family, 'online')}.json")
            active = read(ROOT / f"cases/fits/{name(family, 'active')}.json")
            assert "states" not in online
            assert active == dict(online, id=name(family, "active"), states={"high:0": "active"})
        refs, proofs = [], []
        for state in ("online", "active"):
            case_id = name(family, state)
            p = read(ROOT / f"cases/ref/pyfa/{'mining-cloud-source/' if bound else ''}{case_id}.json")
            dispatch = p if bound else read(ROOT / f"cases/ref/pyfa/mining-cloud-source/{case_id}.json")
            assert dispatch["generator"]["sourceArchiveSha256"] == PYFA_SHA
            assert bool(dispatch["dispatch"]) == (state == "active")
            assert all(c["effectId"] == 2726 and c["handler"] == "BaseEffect.handler"
                       and c["context"] == ["module"] for c in dispatch["dispatch"])
            l = read(ROOT / f"cases/ref/legacy/mining-cloud-source/{case_id}.json")
            a = l["analysis"]
            assert a["staticCoverageComplete"] and not a["errors"] and not a["warnings"]
            assert l["generator"]["version"] == COMMIT and not p.get("dataMismatch")
            assert p["generator"]["version"] == "v2.68.0" and p["generator"]["data"] == "3503375"
            assert l["generator"]["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
            assert l["input"]["items"][0]["online"] and l["input"]["items"][0]["active"] == (state == "active")
            assert len(a["coverage"]) == 1
            assert a["coverage"][0]["status"] == ("outside_static_projection" if state == "active"
                                                  else "inactive_state")
            assert not any(s["effectId"] == 2726 for v in a["attributes"].values() for s in v["steps"])
            expected_bonus = {"hulk": {8229, 8300, 8301}, "prospect": {2727, 8313, 8315},
                              "pioneer": {2727, 12331, 12557}, "odysseus": {2727, 12538, 12541}}
            if family in expected_bonus:
                assert expected_bonus[family] <= {s["effectId"] for v in a["attributes"].values()
                                                 for s in v["steps"]}
            values = {k.rsplit("/", 1)[1]: v["value"] for k, v in a["attributes"].items()
                      if k.startswith("module.eft-2/")}
            assert {str(aid) for aid in PARAMS} <= p["items"]["high:0"].keys() & values.keys()
            # Compare the final module sources directly. Raw ship dictionaries have existing carrier,
            # load and missing-handler representation differences; ordinary cases use ne check unchanged.
            # Every source's complete ship values must still be identical between its paired states below.
            for aid in p["items"]["high:0"].keys() & values.keys():
                x, y = p["items"]["high:0"][aid], values[aid]
                if not math.isclose(x, y, rel_tol=1e-9, abs_tol=1e-12):
                    differences.append((case_id, aid, x, y))
            assert dispatch["sourceMiningYPS"] == 0 if state == "online" else dispatch["sourceMiningYPS"] > 0
            if state == "active":
                consumer = a["capacitorContributions"][0]
                assert consumer["effectId"] == 2726 and consumer["state"] == "available"
                assert consumer["consumer"]["capacitorPerCycle"] == values["6"]
                assert all(r["excludedSources"] == ["RUNTIME_ACTIVATION_AND_DISCRETE_PAYMENT_NOT_INCLUDED"]
                           for r in a["sourceReadouts"].values())
            if bound:
                recipe = next(b for b in BOUND if b[0] == family)
                _, hull, result, base, muta, rolls, _ = recipe
                assert p["input"] == {"hull": hull, "result": result, "base": base, "mutaplasmid": muta,
                    "rolls": {str(k): v for k, v in rolls.items()}, "state": state, "skills": "all5"}
                _, actual_receipt = native_module(result, base, muta, rolls, types, dogma, rules)
                assert p["mutationReceipt"] == actual_receipt
                receipt = a["mutations"]["eft-2"]
                assert receipt["resultTypeId"] == p["input"]["result"]
                assert (receipt["baseTypeId"], receipt["mutaplasmidTypeId"]) == (
                    p["input"]["base"], p["input"]["mutaplasmid"])
                assert receipt["source"]["id"] == muta and receipt["source"]["table"] == "dynamicItemAttributes"
                assert receipt["source"]["sourceSha256"] == l["generator"]["sourceSha256"]
                assert {str(r["attributeId"]): r["value"] for r in receipt["attributes"]} == p["input"]["rolls"]
                assert len(receipt["attributes"]) == len(p["mutationReceipt"]) == 8
                for r, n in zip(receipt["attributes"], p["mutationReceipt"]):
                    for k, v in n.items():
                        if k in ("minimumValue", "maximumValue"):
                            # Legacy uses decimal source products; Pyfa uses binary products.
                            assert math.isclose(r[k], v, rel_tol=1e-9, abs_tol=1e-12)
                        else:
                            assert r[k] == v
            refs.append(p)
            proofs.append(a)
        assert refs[0]["items"] == refs[1]["items"] and refs[0]["stats"] == refs[1]["stats"]
        assert {k: v["value"] for k, v in proofs[0]["attributes"].items()} == {
            k: v["value"] for k, v in proofs[1]["attributes"].items()}
        assert proofs[0]["fittedValues"] == proofs[1]["fittedValues"]
        print(family, "genuine online/active fitted values unchanged")
    if differences:
        raise ValueError(f"Source disagreement; no effect2726 classification: {differences}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    tables = audit(args)
    if args.capture:
        raw, pyfa = fixed_capture(args, tables[0])
        bound_capture(args, raw, pyfa, tables)
    else:
        pyfa = collector("pyfa")
        pyfa.DB = args.db
        pyfa.bootstrap(args.pyfa, False, args.sde)
    validate(tables)


if __name__ == "__main__":
    main()

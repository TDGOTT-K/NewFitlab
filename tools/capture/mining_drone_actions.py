"""#176 pinned mining17 audit and genuine source captures; no extraction or schema extension.

Bound drones use unchanged native mutation APIs and retain complete eligibility/range receipts.
Fixed cases keep both actual references, including the auto-decided rookie hull disagreement.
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

import pyfa_source_audit
from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

SOURCE = "mining-drone-source"
PUBLISHED = (1202, 3218, 10246, 10250, 41030, 43681, 43694, 43699, 43700, 43701,
             90614, 90618, 90621, 90622, 93143, 93145)
DYNAMIC = (90614, 90618, 90621, 90622)
ICE = (43681, 43699, 43700, 43701, 93145)
EXCAVATOR = (41030, 43681, 93143, 93145)
CORES = {"Rorqual": "Capital Industrial Core II", "Orca": "Large Industrial Core II"}
BOUND = (
    (90614, 10250, 90609, "Velator", {37: 525, 54: 5250, 73: 63000, 77: 35, 3153: 1.05, 3154: 35}),
    (90618, 43700, 90611, "Orca", {37: 262.5, 54: 5250, 73: 315000, 77: 1050, 3153: 1.05, 3154: 35}),
    (90621, 41030, 90619, "Rorqual", {37: 262.5, 54: 5250, 73: 63000, 77: 84, 3153: 1.05, 3154: 63}),
    (90622, 43681, 90620, "Rorqual", {37: 94.5, 54: 5250, 73: 325500, 77: 1050, 3153: 1.05, 3154: 63}),
)


def name(family, state):
    return f"inventory-mining-drone-{family}-{state}"


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(n):
            return {r["_key"]: r for r in map(json.loads, archive.open(n + ".jsonl"))}
        types, groups, dogma, effects, attrs, dynamic = (table(n) for n in
            ("types", "groups", "typeDogma", "dogmaEffects", "dogmaAttributes", "dynamicItemAttributes"))
    bearers = sorted(t for t, d in dogma.items() if any(e["effectID"] == 17 for e in d.get("dogmaEffects", [])))
    assert bearers == sorted((*PUBLISHED, 10248, 10252))
    assert tuple(t for t in bearers if types[t].get("published")) == PUBLISHED
    assert tuple(t for t in PUBLISHED if types[t].get("isDynamicType")) == DYNAMIC
    assert effects[17] == {"_key": 17, "disallowAutoRepeat": False, "distribution": 2,
        "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "guid": "effects.Mining", "isAssistance": False, "isOffensive": False, "isWarpSafe": False,
        "name": "mining", "propulsionChance": False, "published": False,
        "rangeAttributeID": 54, "rangeChance": False}
    for tid in bearers:
        assert types[tid]["groupID"] == 101 and groups[101]["categoryID"] == 18
        assert dogma[tid]["dogmaEffects"] == [{"effectID": 17, "isDefault": True}]
        assert 428 not in {a["attributeID"] for a in dogma[tid]["dogmaAttributes"]}
    rules = {k: v for k, v in dynamic.items() if any(m["resultingType"] in DYNAMIC
             for m in v["inputOutputMapping"])}
    assert set(rules) == {90609, 90611, 90619, 90620}
    expected = {90609: ([10246, 10250, 43694], 90614), 90611: ([43699, 43700, 43701], 90618),
                90619: ([41030, 93143], 90621), 90620: ([43681, 93145], 90622)}
    ranges = {37: (0.7, 1.15), 54: (0.75, 1.3), 73: (0.9, 1.1),
              77: (0.85, 1.3), 3153: (0.8, 1.15), 3154: (0.7, 1.3)}
    for k, rule in rules.items():
        bases, result = expected[k]
        assert rule["inputOutputMapping"] == [{"applicableTypes": bases, "resultingType": result}]
        assert {a["_key"]: (a["min"], a["max"]) for a in rule["attributeIDs"]} == ranges
    pyfa_source_audit.verify(args.pyfa)
    text = (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    handlers = {n.name: ast.get_source_segment(text, n) for n in ast.parse(text).body
                if isinstance(n, ast.ClassDef) and n.name in ("Effect17", "Effect5030", "Effect6663")}
    identities = {}
    for file in ("EveFitting.cs", "EveUtilityDrones.cs", "EveCollectionDroneInputs.cs", "EveMutations.cs"):
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/Dogma/{file}"])
        identities[file] = hashlib.sha256(source).hexdigest()
    skills = {a["value"] for t in bearers for a in dogma[t]["dogmaAttributes"]
              if a["attributeID"] in (182, 183, 184, 1285, 1289, 1290)}
    contributions = {str(k): e for k, e in effects.items() if any(
        m.get("modifiedAttributeID") in (77, 428, 73, 37, 3153, 3154)
        and (m.get("skillTypeID") in skills or m.get("modifiedAttributeID") == 428)
        for m in e.get("modifierInfo", []))}
    receipt = {"sdeSha256": lock["sha256"], "pyfaArchiveSha256": pyfa_source_audit.PYFA_SHA,
        "legacyCommit": COMMIT, "legacySources": identities, "pyfaHandlers": handlers,
        "pyfaSources": {f: hashlib.sha256((args.pyfa / f).read_bytes()).hexdigest()
                        for f in ("eos/effects.py", "eos/saveddata/drone.py", "eos/saveddata/mutatedMixin.py")},
        "effect": effects[17], "bearers": {str(t): {"type": types[t], "dogma": dogma[t]} for t in bearers},
        "parameters": {str(a): attrs[a] for a in (37, 54, 73, 77, 428, 3153, 3154)},
        "independentContributions": contributions, "officialDynamicRules": rules,
        "unpublishedCaptureScope": "SDE10248/10252 audited; Pyfa gamedata excludes these unpublished drones",
        "chargeScope": "All bearers are drones; no charge binding or charge contribution to effect17"}
    path = ROOT / f"cases/ref/legacy/{SOURCE}/audit.json"
    if args.capture:
        save(path, receipt)
    else:
        assert read(path) == json.loads(json.dumps(receipt))
    print("Complete 18-bearer / four dynamic-family pinned audit passed", flush=True)
    return types, dogma, rules


def controls(types):
    rows = [(str(t), "Rorqual" if t in EXCAVATOR else "Orca" if t in ICE else "Vexor", t)
            for t in PUBLISHED if t not in DYNAMIC]
    rows.extend((f"{h.lower()}-{t}", h, t) for h, t in
                (("Velator", 10250), ("Velator", 1202), ("Gnosis", 10250), ("Praxis", 10250),
                 ("Praxis", 43700), ("Porpoise", 10250), ("Orca", 10250)))
    rows.extend((f"{h.lower()}-{t}-core-{mode}", h, t) for h, t in
                (("Rorqual", 41030), ("Rorqual", 43681), ("Orca", 10250), ("Orca", 43700))
                for mode in ("online", "active"))
    return rows


def observed(calculate):
    calls = []
    def trace(frame, event, _):
        if event == "call" and frame.f_code.co_name == "handler":
            values = frame.f_locals
            effect = values.get("kwargs", {}).get("effect")
            if getattr(effect, "ID", None) == 17:
                calls.append({"effectId": 17, "handler": effect.handler.__qualname__,
                              "context": values["context"], "typeId": values["container"].item.ID})
    sys.setprofile(trace)
    try:
        result = calculate()
    finally:
        sys.setprofile(None)
    assert calls and all(c["handler"] == "Effect17.handler" and "drone" in c["context"] for c in calls), calls
    return result, calls


def proof(original):
    selected = {k for k in original["attributes"] if k.startswith("drone.") or k == "pilot/428"}
    pending = list(selected)
    while pending:
        for key in original["attributes"][pending.pop()]["dependencies"]:
            if key not in selected:
                selected.add(key)
                pending.append(key)
    return {"staticCoverageComplete": original["staticCoverageComplete"],
            "coverage": [e for e in original["coverage"] if e["effectId"] == 17],
            "errors": original["errors"], "warnings": original["warnings"],
            "mutations": original["mutations"],
            "utilityDrones": original["utilityDrones"],
            "attributes": {k: original["attributes"][k] for k in sorted(selected)}}


def fixed_capture(args, types, pyfa):
    rows = controls(types)
    for family, hull, tid in rows:
        for state in ("stowed", "deployed"):
            case = {"id": name(family, state), "source": "issue #176 fitted drone source; no extraction",
                    "eft": f"[{hull}, Mining source control]\n{types[tid]['name']['en']} x1", "skills": "all5"}
            if "-core-" in family:
                case["eft"] = f"[{hull}, Mining source control]\n{CORES[hull]}\n{types[tid]['name']['en']} x1"
                if family.endswith("-active"):
                    case["states"] = {"high:0": "active"}
            if state == "deployed":
                case["droneActive"] = {"drone:0": 1}
            save(ROOT / f"cases/fits/{case['id']}.json", case)
    cases = [a for f, _, _ in rows for s in ("stowed", "deployed") for a in ("--case", name(f, s))]
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *cases]
    assert pyfa.main() == 0
    for f, _, _ in rows:
        for s in ("stowed", "deployed"):
            case = read(ROOT / f"cases/fits/{name(f, s)}.json")
            _, calls = observed(lambda: pyfa.parse_fit(case))
            save(ROOT / f"cases/ref/pyfa/{SOURCE}/{name(f, s)}.json", {"input": case, "dispatch": calls})
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="mining-drone-") as tmp:
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--output", tmp,
                    "--workers", "2", *cases]
        if args.reuse_capture:
            sys.argv.extend(("--reuse-capture", str(args.reuse_capture)))
        if args.legacy_cli:
            sys.argv.extend(("--cli", str(args.legacy_cli), "--commit", COMMIT))
        log = io.StringIO()
        with contextlib.redirect_stdout(log):
            legacy.main()
        print(log.getvalue(), flush=True)
        raw = Path(next(line.removeprefix("Raw capture: ") for line in log.getvalue().splitlines()
                        if line.startswith("Raw capture: ")))
        assert not read(raw / "failures.json"), f"Missing genuine source capture: {raw}"
        for f, _, _ in rows:
            for s in ("stowed", "deployed"):
                cid = name(f, s)
                ref = read(Path(tmp) / f"{cid}.json")
                save(ROOT / f"cases/ref/legacy/{cid}.json", ref)
                save(ROOT / f"cases/ref/legacy/{SOURCE}/{cid}.json",
                     {"generator": ref["generator"], "input": read(raw / cid / "fit-all5.json"),
                      "analysis": proof(read(raw / cid / "sde-fit.json"))})
    print("Raw unchanged CLI receipts:", raw, flush=True)
    return raw


def native_drone(result, base, muta, rolls, tables):
    import eos.db
    from eos.saveddata.drone import Drone
    types, dogma, rules = tables
    rule = rules[muta]
    m = eos.db.getMutaplasmid(muta)
    assert m.resultingTypeID == result == rule["inputOutputMapping"][0]["resultingType"]
    assert base in rule["inputOutputMapping"][0]["applicableTypes"]
    assert {i.ID for i in m.applicableItems} == set(rule["inputOutputMapping"][0]["applicableTypes"])
    assert types[base]["groupID"] == types[result]["groupID"] == 101
    assert dogma[base]["dogmaEffects"] == dogma[result]["dogmaEffects"]
    official = {a["_key"]: a for a in rule["attributeIDs"]}
    assert {a.attributeID: (a.min, a.max) for a in m.attributes} == {
        aid: (a["min"], a["max"]) for aid, a in official.items()}
    basis = {a["attributeID"]: a["value"] for a in dogma[base]["dogmaAttributes"]}
    drone = Drone(eos.db.getItem(result), baseItem=eos.db.getItem(base), mutaplasmid=m)
    assert set(drone.mutators) == set(rolls) == set(official)
    receipt = []
    for aid, value in rolls.items():
        native, source = drone.mutators[aid], official[aid]
        assert native.baseValue == basis[aid]
        assert (native.minMod, native.maxMod) == (source["min"], source["max"])
        assert native.minValue <= value <= native.maxValue
        native.value = value
        assert native.value == value and not native.isInvalid
        receipt.append({"attributeId": aid, "baseValue": native.baseValue, "value": native.value,
                        "sdeMinMultiplier": native.minMod, "sdeMaxMultiplier": native.maxMod,
                        "minimumValue": native.minValue, "maximumValue": native.maxValue})
    assert drone.isMutated and not drone.isInvalid
    return drone, receipt


def bound_capture(args, raw, pyfa, tables):
    import eos.db
    from eos.gamedata import AttributeInfo
    ids = {a.name: a.ID for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    cli = args.legacy_cli or (args.reuse_capture or raw) / "build/bin/NEngine.Cli/release/NEngine.Cli.dll"
    assert hashlib.sha256((cli.parent / "NEngine.Core.dll").read_bytes()).hexdigest() == (
        read(raw / "capture.json")["generator"]["coreDllSha256"])
    for result, base, muta, hull, rolls in BOUND:
        for state in ("stowed", "deployed"):
            cid = name(str(result), state)
            control = name(f"velator-{base}" if hull == "Velator" else str(base), state)
            case = read(ROOT / f"cases/fits/{control}.json")
            fit, _, _ = pyfa.parse_fit(case)
            fit.drones.clear()
            drone, receipt = native_drone(result, base, muta, rolls, tables)
            drone.amount, drone.amountActive = 1, int(state == "deployed")
            fit.drones.append(drone)
            assert drone in fit.drones
            _, calls = observed(fit.calculateModifiedAttributes)
            assert fit.ship.getModifiedItemAttr("droneCapacity") >= drone.getModifiedItemAttr("volume")
            assert fit.ship.getModifiedItemAttr("droneBandwidth") >= drone.getModifiedItemAttr("droneBandwidthUsed")
            save(ROOT / f"cases/ref/pyfa/{SOURCE}/{cid}.json",
                 {"generator": {"tool": "pyfa", "version": "v2.68.0", "data": "3503375",
                                "sourceArchiveSha256": pyfa_source_audit.PYFA_SHA},
                  "input": {"hull": hull, "result": result, "base": base, "mutaplasmid": muta,
                            "rolls": rolls, "state": state, "skills": "all5"}, "mutationReceipt": receipt,
                  "items": {"ship": pyfa.export_attrs(fit.ship.itemModifiedAttributes, ids),
                            "drone:0": pyfa.export_attrs(drone.itemModifiedAttributes, ids)},
                  "stats": pyfa.stats(fit), "dispatch": calls})
            native = read(raw / control / "fit-all5.json")
            native["id"] = cid
            native["drones"][0].update(typeId=result, mutation={"baseTypeId": base, "mutaplasmidTypeId": muta,
                "attributes": rolls, "ruleVersion": "native-mutated-instance-v2"})
            request, output = raw / f"{cid}-request.json", raw / f"{cid}-output.json"
            save(request, native)
            subprocess.run([str(args.legacy_root / ".tools/dotnet/dotnet.exe"),
                str(cli), "sde-fit", "--data",
                str(args.legacy_root / "artifacts/sde-mutation-index-002"), "--fit", str(request),
                "--metrics", str(raw / control / "metrics.json"), "--out", str(output)], check=True)
            save(ROOT / f"cases/ref/legacy/{SOURCE}/{cid}.json",
                 {"generator": read(raw / "capture.json")["generator"], "input": native,
                  "analysis": proof(read(output))})


def validate(tables, capture=False):
    import eos.db
    for tid in PUBLISHED:
        effect = eos.db.getItem(tid).effects["mining"]
        assert effect.ID == 17 and effect.handler.__qualname__ == "Effect17.handler" and effect.isType("passive")
    assert all(eos.db.getItem(tid) is None for tid in (10248, 10252))
    for muta, rule in tables[2].items():
        m = eos.db.getMutaplasmid(muta)
        assert {i.ID for i in m.applicableItems} == set(rule["inputOutputMapping"][0]["applicableTypes"])
        assert {a.attributeID: (a.min, a.max) for a in m.attributes} == {
            a["_key"]: (a["min"], a["max"]) for a in rule["attributeIDs"]}
    families = [f for f, _, _ in controls(tables[0])] + [str(b[0]) for b in BOUND]
    independent = []
    for family in families:
        refs, proofs = [], []
        bound = family in {str(t) for t in DYNAMIC}
        for state in ("stowed", "deployed"):
            cid = name(family, state)
            p = read(ROOT / f"cases/ref/pyfa/{SOURCE + '/' if bound else ''}{cid}.json")
            l = read(ROOT / f"cases/ref/legacy/{SOURCE}/{cid}.json")
            a = l["analysis"]
            assert a["staticCoverageComplete"] and not a["errors"] and not a["warnings"]
            assert not p.get("dataMismatch") and l["generator"]["version"] == COMMIT
            assert l["generator"]["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
            assert l["input"]["drones"][0]["deployed"] == (state == "deployed")
            assert len(a["coverage"]) == 1 and a["coverage"][0]["status"] == "outside_static_projection"
            assert not any(s["effectId"] == 17 for v in a["attributes"].values() for s in v["steps"])
            assert next(iter(a["utilityDrones"].values()))["role"] == "mining"
            values = {k.rsplit("/", 1)[1]: v["value"] for k, v in a["attributes"].items()
                      if k.startswith("drone.")}
            rookie = family in ("velator-10250", "velator-1202", "gnosis-10250", "praxis-10250", "90614")
            for aid in p["items"]["drone:0"].keys() & values.keys():
                if bound and aid == "64":
                    # Independent1730: frozen legacy admits only group100 targets; retain the real S5 gap.
                    independent.append({"case": cid, "attribute": 64, "independentEffect": 1730,
                                        "pyfa": p["items"]["drone:0"][aid], "legacy": values[aid]})
                    assert not math.isclose(p["items"]["drone:0"][aid], values[aid], rel_tol=1e-9)
                    continue
                if rookie and aid == "77":
                    assert not math.isclose(p["items"]["drone:0"][aid], values[aid], rel_tol=1e-9)
                else:
                    assert math.isclose(p["items"]["drone:0"][aid], values[aid], rel_tol=1e-9, abs_tol=1e-12), (
                        cid, aid, p["items"]["drone:0"][aid], values[aid])
            if bound:
                recipe = next(b for b in BOUND if str(b[0]) == family)
                result, base, muta, _, rolls = recipe
                _, receipt = native_drone(result, base, muta, rolls, tables)
                assert p["mutationReceipt"] == receipt
                native_receipt = next(iter(a["mutations"].values()))
                assert (native_receipt["resultTypeId"], native_receipt["baseTypeId"],
                        native_receipt["mutaplasmidTypeId"]) == (result, base, muta)
                assert {r["attributeId"]: r["value"] for r in native_receipt["attributes"]} == rolls
                assert native_receipt["source"]["table"] == "dynamicItemAttributes"
                assert native_receipt["source"]["id"] == muta
                assert native_receipt["source"]["sourceSha256"] == l["generator"]["sourceSha256"]
                for r, n in zip(native_receipt["attributes"], receipt):
                    for k, v in n.items():
                        assert math.isclose(r[k], v, rel_tol=1e-9, abs_tol=1e-12)
            refs.append(p)
            proofs.append(values)
        assert refs[0]["items"] == refs[1]["items"] and refs[0]["stats"] == refs[1]["stats"]
        assert proofs[0] == proofs[1]
        print(family, "genuine deployment-independent source yields retained", flush=True)
    assert len(independent) == 8
    path = ROOT / f"cases/ref/legacy/{SOURCE}/independent-1730-gap.json"
    if capture:
        save(path, independent)
    else:
        assert read(path) == independent
    print("Retained independent1730 damageMultiplier gaps:", independent, flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--db", type=Path, default=ROOT / ".tools/pyfa-venv/eve.db")
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    parser.add_argument("--reuse-capture", type=Path)
    parser.add_argument("--legacy-cli", type=Path)
    args = parser.parse_args()
    tables = audit(args)
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    if args.capture:
        raw = fixed_capture(args, tables[0], pyfa)
        bound_capture(args, raw, pyfa, tables)
    else:
        pyfa.bootstrap(args.pyfa, False, args.sde)
    validate(tables, args.capture)


if __name__ == "__main__":
    main()
